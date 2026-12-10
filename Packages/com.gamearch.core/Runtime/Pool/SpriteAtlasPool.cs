#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace GameArch.Pool
{
    /// <summary>
    /// ResourcePool 기반 Addressables SpriteAtlas 비동기 프리로드·캐시 및
    /// SpriteAtlas.GetSprite() 클론 인스턴스를 캐싱/정리하는 아틀라스 풀.
    /// </summary>
    public sealed class SpriteAtlasPool : IDisposable
    {
        private readonly ResourcePool _resourcePool;
        private readonly Dictionary<string, SpriteAtlas> _atlases = new(StringComparer.Ordinal);
        private readonly Dictionary<(string atlasKey, string spriteName), Sprite> _spriteCache = new();
        private readonly Dictionary<string, List<(string atlasKey, string spriteName)>> _atlasSpriteKeys = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> _standaloneSpriteCache = new(StringComparer.Ordinal);
        private bool _disposed;

        public int LoadedAtlasCount => _atlases.Count;
        public int CachedSpriteCount => _spriteCache.Count;
        public int StandaloneSpriteCount => _standaloneSpriteCache.Count;

        public SpriteAtlasPool(ResourcePool resourcePool)
        {
            _resourcePool = resourcePool ?? throw new ArgumentNullException(nameof(resourcePool));
            SpriteAtlasLateBinding.AttachPool(this);
        }

        public async UniTask<SpriteAtlas> PreloadAtlasAsync(string atlasKey, CancellationToken ct = default)
        {
            if (_disposed || string.IsNullOrEmpty(atlasKey))
                return null;

            ct.ThrowIfCancellationRequested();

            if (_atlases.TryGetValue(atlasKey, out var cached) && cached != null)
                return cached;

            var atlas = await _resourcePool.LoadAsync<SpriteAtlas>(atlasKey, suppressErrorLog: true);
            if (atlas == null)
            {
                ct.ThrowIfCancellationRequested();
                Debug.LogWarning($"[SpriteAtlasPool] Failed to preload SpriteAtlas: {atlasKey}");
                return null;
            }

            if (_disposed || ct.IsCancellationRequested)
            {
                _resourcePool.Unload(new ResourcePool.Key(atlasKey, typeof(SpriteAtlas)), suppressErrorLog: true);
                ct.ThrowIfCancellationRequested();
                return null;
            }

            if (_atlases.TryGetValue(atlasKey, out var existing) && existing != null)
            {
                _resourcePool.Unload(new ResourcePool.Key(atlasKey, typeof(SpriteAtlas)), suppressErrorLog: true);
                return existing;
            }

            _atlases[atlasKey] = atlas;
            return atlas;
        }

        public async UniTask PreloadAtlasesAsync(IReadOnlyList<string> atlasKeys, CancellationToken ct = default)
        {
            if (_disposed || atlasKeys == null || atlasKeys.Count == 0)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < atlasKeys.Count; i++)
            {
                string key = atlasKeys[i];
                if (string.IsNullOrEmpty(key) || !seen.Add(key))
                    continue;

                ct.ThrowIfCancellationRequested();
                await PreloadAtlasAsync(key, ct);
            }
        }

        public bool TryGetAtlas(string atlasKey, out SpriteAtlas atlas)
        {
            if (_disposed || string.IsNullOrEmpty(atlasKey))
            {
                atlas = null;
                return false;
            }

            return _atlases.TryGetValue(atlasKey, out atlas) && atlas != null;
        }

        public bool TryGetSprite(string atlasKey, string spriteName, out Sprite sprite)
        {
            if (_disposed || string.IsNullOrEmpty(atlasKey) || string.IsNullOrEmpty(spriteName))
            {
                sprite = null;
                return false;
            }

            var cacheKey = (atlasKey, spriteName);
            if (_spriteCache.TryGetValue(cacheKey, out sprite) && sprite != null)
                return true;

            if (!_atlases.TryGetValue(atlasKey, out var atlas) || atlas == null)
            {
                sprite = null;
                return false;
            }

            sprite = atlas.GetSprite(spriteName);
            if (sprite == null)
                return false;

            _spriteCache[cacheKey] = sprite;
            if (!_atlasSpriteKeys.TryGetValue(atlasKey, out var keys))
            {
                keys = new List<(string atlasKey, string spriteName)>();
                _atlasSpriteKeys[atlasKey] = keys;
            }
            keys.Add(cacheKey);
            return true;
        }

        public Sprite GetSprite(string atlasKey, string spriteName)
        {
            return TryGetSprite(atlasKey, spriteName, out var sprite) ? sprite : null;
        }

        public bool TryGetSpriteByAddress(string assetAddress, out Sprite sprite)
        {
            if (_disposed || string.IsNullOrEmpty(assetAddress) || _atlases.Count == 0)
            {
                sprite = null;
                return false;
            }

            string spriteName = Path.GetFileNameWithoutExtension(assetAddress);
            if (string.IsNullOrEmpty(spriteName))
            {
                sprite = null;
                return false;
            }

            foreach (var atlasKey in _atlases.Keys)
            {
                if (TryGetSprite(atlasKey, spriteName, out sprite))
                    return true;
            }

            sprite = null;
            return false;
        }

        public bool TryGetSpriteByAddress(string atlasKey, string assetAddress, out Sprite sprite)
        {
            if (_disposed || string.IsNullOrEmpty(atlasKey) || string.IsNullOrEmpty(assetAddress))
            {
                sprite = null;
                return false;
            }

            string spriteName = Path.GetFileNameWithoutExtension(assetAddress);
            return TryGetSprite(atlasKey, spriteName, out sprite);
        }

        public async UniTask<bool> PreloadSpriteAsync(string address, CancellationToken ct = default)
        {
            if (_disposed || string.IsNullOrEmpty(address))
                return false;

            ct.ThrowIfCancellationRequested();

            if (TryGetSpriteByAddress(address, out _))
            {
                return true;
            }

            if (_standaloneSpriteCache.TryGetValue(address, out var cached) && cached != null)
                return true;

            var sprite = await _resourcePool.LoadAsync<Sprite>(address, suppressErrorLog: true);
            if (sprite == null)
            {
                ct.ThrowIfCancellationRequested();
                Debug.LogWarning($"[SpriteAtlasPool] Failed to preload sprite for address: {address}");
                return false;
            }

            if (_disposed || ct.IsCancellationRequested)
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
                ct.ThrowIfCancellationRequested();
                return false;
            }

            if (_standaloneSpriteCache.TryGetValue(address, out var existing) && existing != null)
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
                return true;
            }

            _standaloneSpriteCache[address] = sprite;
            return true;
        }

        public async UniTask PreloadSpritesAsync(IReadOnlyList<string> addresses, CancellationToken ct = default)
        {
            if (_disposed || addresses == null || addresses.Count == 0)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < addresses.Count; i++)
            {
                string addr = addresses[i];
                if (string.IsNullOrEmpty(addr) || !seen.Add(addr))
                    continue;

                ct.ThrowIfCancellationRequested();
                await PreloadSpriteAsync(addr, ct);
            }
        }

        public Sprite LoadSprite(string address)
        {
            if (_disposed || string.IsNullOrEmpty(address))
                return null;

            if (TryGetSpriteByAddress(address, out var atlasSprite))
            {
                return atlasSprite;
            }

            if (_standaloneSpriteCache.TryGetValue(address, out var cached) && cached != null)
                return cached;

            var sprite = _resourcePool.Load<Sprite>(address, suppressErrorLog: true);
            if (sprite == null)
            {
                Debug.LogWarning($"[SpriteAtlasPool] Failed to load sprite for address: {address}");
                return null;
            }

            _standaloneSpriteCache[address] = sprite;
            return sprite;
        }

        public void ReleaseSprite(string address)
        {
            if (string.IsNullOrEmpty(address))
                return;

            if (_standaloneSpriteCache.Remove(address))
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
        }

        public void ClearStandaloneSprites()
        {
            foreach (var address in _standaloneSpriteCache.Keys)
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
            _standaloneSpriteCache.Clear();
        }

        public void ReleaseAtlas(string atlasKey)
        {
            if (string.IsNullOrEmpty(atlasKey))
                return;

            if (_atlasSpriteKeys.TryGetValue(atlasKey, out var keys))
            {
                for (int i = 0; i < keys.Count; i++)
                {
                    if (_spriteCache.TryGetValue(keys[i], out var clonedSprite))
                    {
                        _spriteCache.Remove(keys[i]);
                        if (clonedSprite != null)
                            Object.Destroy(clonedSprite);
                    }
                }
                _atlasSpriteKeys.Remove(atlasKey);
            }

            if (_atlases.Remove(atlasKey))
                _resourcePool.Unload(new ResourcePool.Key(atlasKey, typeof(SpriteAtlas)), suppressErrorLog: true);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            SpriteAtlasLateBinding.DetachPool(this);

            foreach (var sprite in _spriteCache.Values)
            {
                if (sprite != null)
                    Object.Destroy(sprite);
            }
            _spriteCache.Clear();
            _atlasSpriteKeys.Clear();

            foreach (var address in _standaloneSpriteCache.Keys)
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
            _standaloneSpriteCache.Clear();

            foreach (var atlasKey in _atlases.Keys)
                _resourcePool.Unload(new ResourcePool.Key(atlasKey, typeof(SpriteAtlas)), suppressErrorLog: true);

            _atlases.Clear();
        }
    }
}
#endif
