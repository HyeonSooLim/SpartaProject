using System;
using SpartaGame.Core;
using SpartaGame.Data;
using UnityEngine;
using UnityEngine.Audio;

namespace SpartaGame.Audio
{
    /// <summary>
    /// 채널별 음량·음소거 상태 관리, AudioMixer 파라미터 동기화, PlayerPrefs 저장을 담당하는 서비스.
    /// </summary>
    public sealed class AudioSettingsService
    {
        private const int ChannelCount = 4;
        private const string VolumePrefPrefix = "SpartaGame.Audio.Vol.";
        private const string MutePrefPrefix = "SpartaGame.Audio.Mute.";

        private readonly AudioSettingsConfigSO _config;
        private readonly float[] _volumes = new float[ChannelCount];
        private readonly bool[] _muted = new bool[ChannelCount];

        public float DefaultBgmFadeDuration => _config != null ? _config.bgmFadeDuration : 0.6f;
        public string DefaultBgmSoundKey => _config != null ? _config.defaultBgmSoundKey : "BGM_World1";
        public string DefaultAttackSoundKey => _config != null ? _config.defaultAttackSoundKey : "SFX_Attack_Default";

        public event Action<AudioChannel> OnChannelGainChanged;

        public AudioSettingsService(AudioSettingsConfigSO config)
        {
            _config = config;

            LoadAll();
            ApplyAllMixers();
        }

        public float GetVolume(AudioChannel channel)
        {
            int idx = (int)channel;
            return idx >= 0 && idx < ChannelCount ? _volumes[idx] : 1f;
        }

        public bool IsMuted(AudioChannel channel)
        {
            int idx = (int)channel;
            return idx >= 0 && idx < ChannelCount && _muted[idx];
        }

        public void SetVolume(AudioChannel channel, float normalizedVolume)
        {
            int idx = (int)channel;
            if (idx < 0 || idx >= ChannelCount) return;

            float clamped = Mathf.Clamp01(normalizedVolume);
            _volumes[idx] = clamped;

            ApplyMixerParameter(channel);
            SaveChannelSettings(channel);

            NotifyChannelGainChanged(channel);
            PublishVolumeChanged(channel);
        }

        public void SetMuted(AudioChannel channel, bool muted)
        {
            int idx = (int)channel;
            if (idx < 0 || idx >= ChannelCount) return;

            _muted[idx] = muted;

            ApplyMixerParameter(channel);
            SaveChannelSettings(channel);

            NotifyChannelGainChanged(channel);
            PublishVolumeChanged(channel);
        }

        public void SaveSettings()
        {
            for (int i = 0; i < ChannelCount; i++)
                SaveChannelSettings((AudioChannel)i);
            PlayerPrefs.Save();
        }

        public AudioMixerGroup GetMixerGroup(AudioChannel channel)
            => _config != null ? _config.GetMixerGroup(channel) : null;

        public float GetSoftwareGain(AudioChannel channel)
        {
            if (HasMixerRouting(channel))
                return 1f;

            if (IsMuted(AudioChannel.Master) || IsMuted(channel))
                return 0f;

            return GetVolume(AudioChannel.Master) * GetVolume(channel);
        }

        private bool HasMixerRouting(AudioChannel channel)
        {
            return _config != null &&
                   _config.audioMixer != null &&
                   _config.GetMixerGroup(channel) != null;
        }

        private void LoadAll()
        {
            for (int i = 0; i < ChannelCount; i++)
            {
                var ch = (AudioChannel)i;
                float defaultVol = _config != null ? _config.GetDefaultVolume(ch) : 1f;
                string volKey = VolumePrefPrefix + ch;

                _volumes[i] = PlayerPrefs.HasKey(volKey)
                    ? Mathf.Clamp01(PlayerPrefs.GetFloat(volKey, defaultVol))
                    : defaultVol;
                _muted[i] = PlayerPrefs.GetInt(MutePrefPrefix + ch, 0) != 0;
            }
        }

        private void SaveChannelSettings(AudioChannel channel)
        {
            int idx = (int)channel;
            if (idx < 0 || idx >= ChannelCount) return;

            PlayerPrefs.SetFloat(VolumePrefPrefix + channel, _volumes[idx]);
            PlayerPrefs.SetInt(MutePrefPrefix + channel, _muted[idx] ? 1 : 0);
        }

        private void ApplyAllMixers()
        {
            for (int i = 0; i < ChannelCount; i++)
                ApplyMixerParameter((AudioChannel)i);
        }

        private void ApplyMixerParameter(AudioChannel channel)
        {
            if (_config == null || _config.audioMixer == null) return;

            string paramName = _config.GetMixerParamName(channel);
            if (string.IsNullOrEmpty(paramName)) return;

            float effectiveLinear = IsMuted(channel) ? 0f : GetVolume(channel);
            float db = effectiveLinear <= 0.0001f ? -80f : Mathf.Log10(effectiveLinear) * 20f;
            _config.audioMixer.SetFloat(paramName, db);
        }

        private void NotifyChannelGainChanged(AudioChannel changedChannel)
        {
            if (changedChannel == AudioChannel.Master)
            {
                OnChannelGainChanged?.Invoke(AudioChannel.Bgm);
                OnChannelGainChanged?.Invoke(AudioChannel.Sfx);
                OnChannelGainChanged?.Invoke(AudioChannel.Ui);
                return;
            }

            OnChannelGainChanged?.Invoke(changedChannel);
        }

        private void PublishVolumeChanged(AudioChannel channel)
        {
            float vol = GetVolume(channel);
            bool muted = IsMuted(channel);
            GameEventDispatcher.Publish<AudioVolumeChangedEvent>(evt =>
            {
                evt.Channel = channel;
                evt.Volume = vol;
                evt.IsMuted = muted;
            });
        }
    }
}
