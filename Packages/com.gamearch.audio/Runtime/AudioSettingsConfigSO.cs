using UnityEngine;
using UnityEngine.Audio;

namespace GameArch.Audio
{
    /// <summary>
    /// AudioMixer 라우팅, 노출 파라미터명, 채널별 기본 음량, 기본 BGM 설정을 보관하는 ScriptableObject.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioSettingsConfigSO", menuName = "GameArch/Audio/Audio Settings Config")]
    public sealed class AudioSettingsConfigSO : ScriptableObject
    {
        [Header("Optional Audio Mixer Routing")]
        [Tooltip("선택 사항: AudioMixer 연결 시 해당 채널 그룹과 노출 파라미터로 음량을 제어함.")]
        public AudioMixer audioMixer;
        public AudioMixerGroup bgmMixerGroup;
        public AudioMixerGroup sfxMixerGroup;
        public AudioMixerGroup uiMixerGroup;

        [Header("Exposed Mixer Volume Parameters")]
        public string masterVolumeParam = "MasterVolume";
        public string bgmVolumeParam = "BgmVolume";
        public string sfxVolumeParam = "SfxVolume";
        public string uiVolumeParam = "UiVolume";

        [Header("Default Channel Volumes")]
        [Range(0f, 1f)] public float defaultMasterVolume = 1f;
        [Range(0f, 1f)] public float defaultBgmVolume = 0.55f;
        [Range(0f, 1f)] public float defaultSfxVolume = 0.8f;
        [Range(0f, 1f)] public float defaultUiVolume = 0.85f;

        [Header("Playback & Default BGM")]
        [Min(0f)] public float bgmFadeDuration = 0.6f;
        public string defaultBgmSoundKey = "BGM_World1";

        public AudioMixerGroup GetMixerGroup(AudioChannel channel)
        {
            return channel switch
            {
                AudioChannel.Bgm => bgmMixerGroup,
                AudioChannel.Sfx => sfxMixerGroup,
                AudioChannel.Ui => uiMixerGroup,
                _ => null
            };
        }

        public float GetDefaultVolume(AudioChannel channel)
        {
            return channel switch
            {
                AudioChannel.Master => Mathf.Clamp01(defaultMasterVolume),
                AudioChannel.Bgm => Mathf.Clamp01(defaultBgmVolume),
                AudioChannel.Sfx => Mathf.Clamp01(defaultSfxVolume),
                AudioChannel.Ui => Mathf.Clamp01(defaultUiVolume),
                _ => 1f
            };
        }

        public string GetMixerParamName(AudioChannel channel)
        {
            return channel switch
            {
                AudioChannel.Master => masterVolumeParam,
                AudioChannel.Bgm => bgmVolumeParam,
                AudioChannel.Sfx => sfxVolumeParam,
                AudioChannel.Ui => uiVolumeParam,
                _ => null
            };
        }
    }
}
