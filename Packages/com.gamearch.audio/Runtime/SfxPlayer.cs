#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameArch.Audio
{
    /// <summary>
    /// 사운드 키 기반의 무작위 베리에이션 선택, 직전 클립 반복 방지, 쿨타임 스로틀링,
    /// 그리고 채널별 실시간 게인 반영을 담당하는 효과음(SFX/UI) 전용 플레이어.
    /// </summary>
    public sealed class SfxPlayer : IDisposable
    {
        private readonly AudioSourcePool _audioPool;
        private readonly Func<string, IReadOnlyList<ISoundData>> _soundLookup;
        private readonly AudioSettingsService _settings;
        private readonly Dictionary<string, float> _lastPlayTimes = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _lastVariationIndices = new(StringComparer.Ordinal);
        private bool _disposed;

        public SfxPlayer(
            AudioSourcePool audioPool,
            Func<string, IReadOnlyList<ISoundData>> soundLookup,
            AudioSettingsService settings)
        {
            _audioPool = audioPool ?? throw new ArgumentNullException(nameof(audioPool));
            _soundLookup = soundLookup ?? throw new ArgumentNullException(nameof(soundLookup));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

            _settings.OnChannelGainChanged += HandleChannelGainChanged;
        }

        public void PlayByKey(string soundKey)
        {
            if (_disposed || string.IsNullOrEmpty(soundKey)) return;
            var variations = _soundLookup(soundKey);
            if (variations == null || variations.Count == 0)
                return;

            int chosenIndex = PickVariationIndex(soundKey, variations);
            if (chosenIndex < 0) return;

            var entry = variations[chosenIndex];
            if (entry == null || string.IsNullOrEmpty(entry.ClipAddress)) return;

            float now = Time.unscaledTime;
            if (entry.MinInterval > 0f &&
                _lastPlayTimes.TryGetValue(soundKey, out float lastTime) &&
                now - lastTime < entry.MinInterval)
            {
                return;
            }

            _lastPlayTimes[soundKey] = now;
            _lastVariationIndices[soundKey] = chosenIndex;

            float minPitch = Mathf.Clamp(entry.MinPitch > 0f ? entry.MinPitch : 1f, 0.1f, 3f);
            float maxPitch = Mathf.Clamp(entry.MaxPitch > 0f ? entry.MaxPitch : minPitch, 0.1f, 3f);
            if (maxPitch < minPitch)
                (minPitch, maxPitch) = (maxPitch, minPitch);

            float pitch = Mathf.Approximately(minPitch, maxPitch)
                ? minPitch
                : UnityEngine.Random.Range(minPitch, maxPitch);

            _audioPool.PlaySfx(
                entry.ClipAddress,
                entry.Channel,
                entry.Volume > 0f ? entry.Volume : 1f,
                pitch,
                _settings.GetSoftwareGain(entry.Channel),
                _settings.GetMixerGroup(entry.Channel));
        }

        private int PickVariationIndex(string soundKey, IReadOnlyList<ISoundData> variations)
        {
            int count = variations.Count;
            if (count == 0) return -1;

            int validCount = 0;
            int singleValidIndex = -1;
            for (int i = 0; i < count; i++)
            {
                if (variations[i] != null && !string.IsNullOrEmpty(variations[i].ClipAddress))
                {
                    validCount++;
                    singleValidIndex = i;
                }
            }

            if (validCount == 0) return -1;
            if (validCount == 1) return singleValidIndex;

            int lastIndex = _lastVariationIndices.TryGetValue(soundKey, out int prev) ? prev : -1;
            int offset = UnityEngine.Random.Range(0, validCount);
            int seen = 0;
            int chosenIndex = singleValidIndex;

            for (int i = 0; i < count; i++)
            {
                var item = variations[i];
                if (item == null || string.IsNullOrEmpty(item.ClipAddress)) continue;
                if (seen == offset)
                {
                    chosenIndex = i;
                    break;
                }
                seen++;
            }

            if (chosenIndex == lastIndex)
            {
                for (int step = 1; step < count; step++)
                {
                    int next = (chosenIndex + step) % count;
                    var item = variations[next];
                    if (item != null && !string.IsNullOrEmpty(item.ClipAddress))
                    {
                        chosenIndex = next;
                        break;
                    }
                }
            }

            return chosenIndex;
        }

        private void HandleChannelGainChanged(AudioChannel channel)
        {
            if (_disposed) return;
            if (channel != AudioChannel.Sfx && channel != AudioChannel.Ui) return;

            _audioPool.UpdateChannelGain(
                channel,
                _settings.GetSoftwareGain(channel),
                _settings.GetMixerGroup(channel));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _settings.OnChannelGainChanged -= HandleChannelGainChanged;
            _lastPlayTimes.Clear();
            _lastVariationIndices.Clear();
        }
    }
}
#endif
