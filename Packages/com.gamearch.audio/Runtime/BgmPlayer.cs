#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameArch.Audio
{
    /// <summary>
    /// Addressables 스트리밍 BGM 로드·페이드 인/아웃·실시간 음량 반영을 담당하는 BGM 전용 플레이어.
    /// </summary>
    public sealed class BgmPlayer : IDisposable
    {
        private readonly AudioSourcePool _audioPool;
        private readonly Func<string, IReadOnlyList<ISoundData>> _soundLookup;
        private readonly AudioSettingsService _settings;
        private readonly AudioSource _bgmSource;

        private string _currentSoundKey;
        private string _currentClipAddress;
        private float _currentClipVolume = 1f;
        private float _currentFadeFactor = 1f;
        private CancellationTokenSource _playCts;
        private bool _disposed;

        public bool IsPlaying => _bgmSource != null && _bgmSource.isPlaying;
        public string CurrentSoundKey => _currentSoundKey;

        public BgmPlayer(
            AudioSourcePool audioPool,
            Func<string, IReadOnlyList<ISoundData>> soundLookup,
            AudioSettingsService settings,
            Transform parentRoot)
        {
            _audioPool = audioPool ?? throw new ArgumentNullException(nameof(audioPool));
            _soundLookup = soundLookup ?? throw new ArgumentNullException(nameof(soundLookup));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            var bgmGo = new GameObject("BgmAudioSource");
            if (parentRoot != null)
                bgmGo.transform.SetParent(parentRoot, false);

            _bgmSource = bgmGo.AddComponent<AudioSource>();
            _bgmSource.playOnAwake = false;
            _bgmSource.loop = true;
            _bgmSource.spatialBlend = 0f;

            _settings.OnChannelGainChanged += HandleChannelGainChanged;
        }

        public void PlayByKey(string soundKey, float fadeDuration = -1f)
        {
            if (_disposed || string.IsNullOrEmpty(soundKey)) return;
            var variations = _soundLookup(soundKey);
            if (variations == null || variations.Count == 0)
                return;

            ISoundData selected = null;
            for (int i = 0; i < variations.Count; i++)
            {
                if (variations[i] != null && !string.IsNullOrEmpty(variations[i].ClipAddress))
                {
                    selected = variations[i];
                    break;
                }
            }
            if (selected == null) return;

            float effectiveFade = fadeDuration >= 0f ? fadeDuration : _settings.DefaultBgmFadeDuration;
            float clipVol = selected.Volume > 0f ? Mathf.Clamp01(selected.Volume) : 1f;

            if (string.Equals(_currentSoundKey, soundKey, StringComparison.Ordinal) &&
                string.Equals(_currentClipAddress, selected.ClipAddress, StringComparison.Ordinal) &&
                _bgmSource != null && _bgmSource.isPlaying)
            {
                _currentClipVolume = clipVol;
                _currentFadeFactor = 1f;
                UpdateSourceVolume();
                return;
            }

            CancelPendingPlay();
            _playCts = new CancellationTokenSource();
            PlayInternalAsync(soundKey, selected, clipVol, effectiveFade, _playCts.Token).Forget();
        }

        public void Stop(float fadeDuration = 0.3f)
        {
            if (_disposed || _bgmSource == null) return;

            CancelPendingPlay();
            _currentSoundKey = null;

            if (!_bgmSource.isPlaying)
                return;

            if (fadeDuration <= 0f)
            {
                _bgmSource.Stop();
                _currentFadeFactor = 0f;
                return;
            }

            _playCts = new CancellationTokenSource();
            FadeVolumeAsync(_currentFadeFactor, 0f, fadeDuration, stopOnComplete: true, _playCts.Token).Forget();
        }

        private async UniTaskVoid PlayInternalAsync(
            string soundKey,
            ISoundData entry,
            float clipVolume,
            float fadeDuration,
            CancellationToken ct)
        {
            try
            {
                string previousAddress = _currentClipAddress;
                var clip = await _audioPool.LoadClipAsync(entry.ClipAddress, ct);
                if (_disposed || ct.IsCancellationRequested || clip == null || _bgmSource == null)
                    return;

                _currentSoundKey = soundKey;
                _currentClipAddress = entry.ClipAddress;
                _currentClipVolume = clipVolume;

                _bgmSource.outputAudioMixerGroup = _settings.GetMixerGroup(AudioChannel.Bgm);
                _bgmSource.clip = clip;
                _bgmSource.loop = true;

                if (!string.IsNullOrEmpty(previousAddress) &&
                    !string.Equals(previousAddress, entry.ClipAddress, StringComparison.Ordinal))
                {
                    _audioPool.ReleaseClip(previousAddress);
                }

                if (fadeDuration <= 0f)
                {
                    _currentFadeFactor = 1f;
                    UpdateSourceVolume();
                    _bgmSource.Play();
                    return;
                }

                _currentFadeFactor = 0f;
                UpdateSourceVolume();
                _bgmSource.Play();

                await FadeVolumeAsync(0f, 1f, fadeDuration, stopOnComplete: false, ct);
            }
            catch (OperationCanceledException)
            {
                // 다른 BGM 전환 또는 종료 시 정상 취소
            }
        }

        private async UniTask FadeVolumeAsync(
            float from,
            float to,
            float duration,
            bool stopOnComplete,
            CancellationToken ct)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                ct.ThrowIfCancellationRequested();
                elapsed += Time.unscaledDeltaTime;
                float t = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
                _currentFadeFactor = Mathf.Lerp(from, to, t);
                UpdateSourceVolume();
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            _currentFadeFactor = to;
            UpdateSourceVolume();

            if (stopOnComplete && _bgmSource != null)
                _bgmSource.Stop();
        }

        private void HandleChannelGainChanged(AudioChannel channel)
        {
            if (_disposed || _bgmSource == null) return;
            if (channel != AudioChannel.Bgm && channel != AudioChannel.Master) return;

            _bgmSource.outputAudioMixerGroup = _settings.GetMixerGroup(AudioChannel.Bgm);
            UpdateSourceVolume();
        }

        private void UpdateSourceVolume()
        {
            if (_bgmSource == null) return;
            float gain = _settings.GetSoftwareGain(AudioChannel.Bgm);
            _bgmSource.volume = Mathf.Clamp01(_currentClipVolume * _currentFadeFactor * gain);
        }

        private void CancelPendingPlay()
        {
            if (_playCts == null) return;
            _playCts.Cancel();
            _playCts.Dispose();
            _playCts = null;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _settings.OnChannelGainChanged -= HandleChannelGainChanged;
            CancelPendingPlay();

            if (_bgmSource != null)
            {
                _bgmSource.Stop();
                _bgmSource.clip = null;
                Object.Destroy(_bgmSource.gameObject);
            }
        }
    }
}
#endif
