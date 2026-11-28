using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpartaGame.Pool
{
    /// <summary>
    /// ResourcePool 기반 Addressables AudioClip 캐시 및 효과음용 AudioSource 풀.
    /// </summary>
    public sealed class AudioSourcePool : IDisposable
    {
        private readonly ResourcePool _resourcePool;
        private readonly Transform _poolRoot;
        private readonly Stack<AudioSource> _inactiveSources = new();
        private readonly HashSet<AudioSource> _activeSources = new();
        private readonly Dictionary<string, AudioClip> _loadedClips = new(StringComparer.Ordinal);
        private bool _disposed;

        public AudioSourcePool(ResourcePool resourcePool, int initialCapacity = 8, Transform poolRoot = null)
        {
            _resourcePool = resourcePool ?? throw new ArgumentNullException(nameof(resourcePool));
            if (poolRoot != null)
            {
                _poolRoot = poolRoot;
            }
            else
            {
                var rootGo = new GameObject("[AudioSourcePool]");
                _poolRoot = rootGo.transform;
            }

            for (int i = 0; i < initialCapacity; i++)
                _inactiveSources.Push(CreateAudioSource());
        }

        public void PlaySfx(string clipAddress, float volume = 1f, float pitch = 1f)
        {
            if (_disposed || string.IsNullOrEmpty(clipAddress)) return;

            var clip = GetOrLoadClip(clipAddress);
            if (clip == null) return;

            PlayClipInternal(clip, volume, pitch);
        }

        public void PlaySfx(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (_disposed || clip == null) return;
            PlayClipInternal(clip, volume, pitch);
        }

        private void PlayClipInternal(AudioClip clip, float volume, float pitch)
        {
            AudioSource source = _inactiveSources.Count > 0 ? _inactiveSources.Pop() : CreateAudioSource();
            if (source == null) return;

            source.gameObject.SetActive(true);
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            source.Play();

            _activeSources.Add(source);
            float duration = clip.length / Mathf.Abs(source.pitch);
            ReturnAfterPlayAsync(source, duration).Forget();
        }

        private async UniTaskVoid ReturnAfterPlayAsync(AudioSource source, float durationSeconds)
        {
            int delayMs = Mathf.Max(50, Mathf.CeilToInt(durationSeconds * 1000f) + 50);
            await UniTask.Delay(delayMs);

            if (_disposed || source == null) return;
            if (!_activeSources.Remove(source)) return;

            source.Stop();
            source.clip = null;
            source.gameObject.SetActive(false);
            _inactiveSources.Push(source);
        }

        private AudioClip GetOrLoadClip(string clipAddress)
        {
            if (_loadedClips.TryGetValue(clipAddress, out var cached) && cached != null)
                return cached;

            var clip = _resourcePool.Load<AudioClip>(clipAddress, suppressErrorLog: true);
            if (clip != null)
                _loadedClips[clipAddress] = clip;
            return clip;
        }

        private AudioSource CreateAudioSource()
        {
            var go = new GameObject("PooledAudioSource");
            go.transform.SetParent(_poolRoot, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            go.SetActive(false);
            return source;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            foreach (var clipAddress in _loadedClips.Keys)
                _resourcePool.Unload(new ResourcePool.Key(clipAddress, typeof(AudioClip)), suppressErrorLog: true);

            _loadedClips.Clear();
            _activeSources.Clear();
            _inactiveSources.Clear();

            if (_poolRoot != null)
                Object.Destroy(_poolRoot.gameObject);
        }
    }
}
