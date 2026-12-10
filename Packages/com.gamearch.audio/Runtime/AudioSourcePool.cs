#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace GameArch.Audio
{
    /// <summary>
    /// ResourcePool 기반 Addressables AudioClip 비동기 프리로드·캐시 및 채널별 효과음용 AudioSource 풀.
    /// </summary>
    public sealed class AudioSourcePool : IDisposable
    {
        private struct ActivePlayback
        {
            public AudioChannel Channel;
            public float BaseVolume;
        }

        private readonly ResourcePool _resourcePool;
        private readonly Transform _poolRoot;
        private readonly int _maxPoolSize;
        private readonly Stack<AudioSource> _inactiveSources = new();
        private readonly HashSet<AudioSource> _activeSources = new();
        private readonly Dictionary<AudioSource, ActivePlayback> _activePlaybacks = new();
        private readonly Dictionary<string, AudioClip> _loadedClips = new(StringComparer.Ordinal);
        private readonly List<AudioSource> _channelUpdateBuffer = new();
        private bool _disposed;

        public AudioSourcePool(
            ResourcePool resourcePool,
            int initialCapacity = 8,
            Transform poolRoot = null,
            int maxPoolSize = 24)
        {
            _resourcePool = resourcePool ?? throw new ArgumentNullException(nameof(resourcePool));
            _maxPoolSize = Math.Max(1, maxPoolSize);

            if (poolRoot != null)
            {
                _poolRoot = poolRoot;
            }
            else
            {
                var rootGo = new GameObject("[AudioSourcePool]");
                _poolRoot = rootGo.transform;
            }

            int prewarmCount = Math.Min(Math.Max(0, initialCapacity), _maxPoolSize);
            for (int i = 0; i < prewarmCount; i++)
                _inactiveSources.Push(CreateAudioSource());
        }

        public bool TryGetCachedClip(string clipAddress, out AudioClip clip)
        {
            if (string.IsNullOrEmpty(clipAddress))
            {
                clip = null;
                return false;
            }

            return _loadedClips.TryGetValue(clipAddress, out clip) && clip != null;
        }

        /// <summary>
        /// Addressables AudioClip을 비동기로 로드해 캐싱함(이미 캐싱된 경우 즉시 반환).
        /// </summary>
        public async UniTask<AudioClip> LoadClipAsync(string clipAddress, CancellationToken ct = default)
        {
            if (_disposed || string.IsNullOrEmpty(clipAddress))
                return null;

            ct.ThrowIfCancellationRequested();

            if (TryGetCachedClip(clipAddress, out var cached))
                return cached;

            var clip = await _resourcePool.LoadAsync<AudioClip>(clipAddress, suppressErrorLog: true);
            if (clip == null)
            {
                ct.ThrowIfCancellationRequested();
                return null;
            }

            if (_disposed || ct.IsCancellationRequested)
            {
                _resourcePool.Unload(new ResourcePool.Key(clipAddress, typeof(AudioClip)), suppressErrorLog: true);
                ct.ThrowIfCancellationRequested();
                return null;
            }

            if (_loadedClips.TryGetValue(clipAddress, out var existing) && existing != null)
            {
                _resourcePool.Unload(new ResourcePool.Key(clipAddress, typeof(AudioClip)), suppressErrorLog: true);
                return existing;
            }

            _loadedClips[clipAddress] = clip;
            return clip;
        }

        /// <summary>
        /// 여러 Addressables AudioClip을 중복 없이 순차 비동기 프리로드함.
        /// </summary>
        public async UniTask PreloadClipsAsync(IReadOnlyList<string> clipAddresses, CancellationToken ct = default)
        {
            if (_disposed || clipAddresses == null || clipAddresses.Count == 0)
                return;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < clipAddresses.Count; i++)
            {
                string addr = clipAddresses[i];
                if (string.IsNullOrEmpty(addr) || !seen.Add(addr))
                    continue;

                ct.ThrowIfCancellationRequested();
                await LoadClipAsync(addr, ct);
            }
        }

        /// <summary>
        /// 지정 주소의 AudioClip 캐시를 해제하고 ResourcePool 참조 카운트를 반환함.
        /// </summary>
        public void ReleaseClip(string clipAddress)
        {
            if (string.IsNullOrEmpty(clipAddress)) return;
            if (_loadedClips.Remove(clipAddress))
                _resourcePool.Unload(new ResourcePool.Key(clipAddress, typeof(AudioClip)), suppressErrorLog: true);
        }

        public void PlaySfx(string clipAddress, float volume = 1f, float pitch = 1f)
            => PlaySfx(clipAddress, AudioChannel.Sfx, volume, pitch, 1f, null);

        public void PlaySfx(AudioClip clip, float volume = 1f, float pitch = 1f)
            => PlaySfx(clip, AudioChannel.Sfx, volume, pitch, 1f, null);

        public void PlaySfx(
            string clipAddress,
            AudioChannel channel,
            float baseVolume,
            float pitch,
            float channelScale,
            AudioMixerGroup mixerGroup = null)
        {
            if (_disposed || string.IsNullOrEmpty(clipAddress)) return;

            if (TryGetCachedClip(clipAddress, out var cached))
            {
                PlayClipInternal(cached, channel, baseVolume, pitch, channelScale, mixerGroup);
                return;
            }

            LoadAndPlayAsync(clipAddress, channel, baseVolume, pitch, channelScale, mixerGroup).Forget();
        }

        public void PlaySfx(
            AudioClip clip,
            AudioChannel channel,
            float baseVolume,
            float pitch,
            float channelScale,
            AudioMixerGroup mixerGroup = null)
        {
            if (_disposed || clip == null) return;
            PlayClipInternal(clip, channel, baseVolume, pitch, channelScale, mixerGroup);
        }

        /// <summary>
        /// 현재 재생 중인 지정 채널의 AudioSource 음량 및 믹서 그룹을 즉시 갱신함.
        /// </summary>
        public void UpdateChannelGain(AudioChannel channel, float channelScale, AudioMixerGroup mixerGroup = null)
        {
            if (_disposed || _activePlaybacks.Count == 0) return;

            float clampedScale = Mathf.Clamp01(channelScale);
            _channelUpdateBuffer.Clear();
            foreach (var kvp in _activePlaybacks)
            {
                if (kvp.Value.Channel == channel)
                    _channelUpdateBuffer.Add(kvp.Key);
            }

            for (int i = 0; i < _channelUpdateBuffer.Count; i++)
            {
                var source = _channelUpdateBuffer[i];
                if (source == null || !_activePlaybacks.TryGetValue(source, out var playback))
                    continue;

                source.outputAudioMixerGroup = mixerGroup;
                source.volume = Mathf.Clamp01(playback.BaseVolume * clampedScale);
            }

            _channelUpdateBuffer.Clear();
        }

        private async UniTaskVoid LoadAndPlayAsync(
            string clipAddress,
            AudioChannel channel,
            float baseVolume,
            float pitch,
            float channelScale,
            AudioMixerGroup mixerGroup)
        {
            var clip = await LoadClipAsync(clipAddress);
            if (_disposed || clip == null) return;

            PlayClipInternal(clip, channel, baseVolume, pitch, channelScale, mixerGroup);
        }

        private void PlayClipInternal(
            AudioClip clip,
            AudioChannel channel,
            float baseVolume,
            float pitch,
            float channelScale,
            AudioMixerGroup mixerGroup)
        {
            AudioSource source = null;
            while (_inactiveSources.Count > 0 && source == null)
                source = _inactiveSources.Pop();

            if (source == null)
            {
                if (_activeSources.Count >= _maxPoolSize)
                    return;

                source = CreateAudioSource();
                if (source == null) return;
            }

            float clampedBaseVolume = Mathf.Clamp01(baseVolume);
            float clampedScale = Mathf.Clamp01(channelScale);

            source.gameObject.SetActive(true);
            source.outputAudioMixerGroup = mixerGroup;
            source.clip = clip;
            source.volume = Mathf.Clamp01(clampedBaseVolume * clampedScale);
            source.pitch = Mathf.Clamp(pitch, 0.1f, 3f);
            source.Play();

            _activeSources.Add(source);
            _activePlaybacks[source] = new ActivePlayback
            {
                Channel = channel,
                BaseVolume = clampedBaseVolume
            };

            float duration = clip.length / Mathf.Abs(source.pitch);
            ReturnAfterPlayAsync(source, duration).Forget();
        }

        private async UniTaskVoid ReturnAfterPlayAsync(AudioSource source, float durationSeconds)
        {
            int delayMs = Mathf.Max(50, Mathf.CeilToInt(durationSeconds * 1000f) + 50);
            await UniTask.Delay(delayMs, DelayType.UnscaledDeltaTime);

            if (_disposed || source == null) return;
            if (!_activeSources.Remove(source)) return;

            _activePlaybacks.Remove(source);
            source.Stop();
            source.clip = null;
            source.outputAudioMixerGroup = null;
            source.gameObject.SetActive(false);
            _inactiveSources.Push(source);
        }

        private AudioSource CreateAudioSource()
        {
            var go = new GameObject("PooledAudioSource");
            go.transform.SetParent(_poolRoot, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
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
            _activePlaybacks.Clear();
            _inactiveSources.Clear();
            _channelUpdateBuffer.Clear();

            if (_poolRoot != null)
                Object.Destroy(_poolRoot.gameObject);
        }
    }
}
#endif
