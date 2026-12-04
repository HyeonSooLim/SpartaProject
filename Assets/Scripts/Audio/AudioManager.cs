using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.Data;
using SpartaGame.Data;
using SpartaGame.Pool;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpartaGame.Audio
{
    /// <summary>
    /// AudioSettingsService·BgmPlayer·SfxPlayer를 조합해
    /// 사운드 재생, 음량 제어, Addressables 프리로드를 제공하는 오디오 매니저.
    /// </summary>
    public sealed class AudioManager : IDisposable
    {
        private const string UiClickKey = "UI_Click";
        private const string UiOpenKey = "UI_Open";
        private const string UiCloseKey = "UI_Close";
        private const string UiConfirmKey = "UI_Confirm";
        private const string UiErrorKey = "UI_Error";

        private static readonly string[] s_AllUiKeys =
        {
            UiClickKey,
            UiOpenKey,
            UiCloseKey,
            UiConfirmKey,
            UiErrorKey
        };

        private readonly AudioSourcePool _audioPool;
        private readonly GroupedData<string, SoundData> _soundTable;
        private readonly AudioSettingsService _settings;
        private readonly BgmPlayer _bgmPlayer;
        private readonly SfxPlayer _sfxPlayer;
        private readonly Transform _root;
        private readonly bool _ownsRoot;
        private bool _disposed;

        public static IReadOnlyList<string> AllUiSoundKeys => s_AllUiKeys;
        public AudioSettingsService Settings => _settings;
        public bool IsBgmPlaying => _bgmPlayer.IsPlaying;
        public string CurrentBgmSoundKey => _bgmPlayer.CurrentSoundKey;

        public AudioManager(
            AudioSourcePool audioPool,
            GroupedData<string, SoundData> soundTable,
            AudioSettingsConfigSO config,
            Transform root = null)
        {
            _audioPool = audioPool ?? throw new ArgumentNullException(nameof(audioPool));
            _soundTable = soundTable ?? throw new ArgumentNullException(nameof(soundTable));

            if (root != null)
            {
                _root = root;
                _ownsRoot = false;
            }
            else
            {
                var rootGo = new GameObject("[AudioManager]");
                _root = rootGo.transform;
                _ownsRoot = true;
            }

            _settings = new AudioSettingsService(config);
            _bgmPlayer = new BgmPlayer(_audioPool, _soundTable, _settings, _root);
            _sfxPlayer = new SfxPlayer(_audioPool, _soundTable, _settings);
        }

        public float GetVolume(AudioChannel channel) => _settings.GetVolume(channel);
        public void SetVolume(AudioChannel channel, float normalizedVolume) => _settings.SetVolume(channel, normalizedVolume);
        public bool IsMuted(AudioChannel channel) => _settings.IsMuted(channel);
        public void SetMuted(AudioChannel channel, bool muted) => _settings.SetMuted(channel, muted);
        public void SaveSettings() => _settings.SaveSettings();

        public void PlayByKey(string soundKey)
        {
            if (_disposed || string.IsNullOrEmpty(soundKey)) return;
            _sfxPlayer.PlayByKey(soundKey);
        }

        public void PlayUi(UiSfxType type)
        {
            if (_disposed) return;
            _sfxPlayer.PlayByKey(ResolveUiSoundKey(type));
        }

        public void PlayDefaultBgm()
        {
            if (_disposed) return;
            PlayBgmByKey(_settings.DefaultBgmSoundKey);
        }

        public void PlayBgmByKey(string soundKey, float fadeDuration = -1f)
        {
            if (_disposed || string.IsNullOrEmpty(soundKey)) return;
            _bgmPlayer.PlayByKey(soundKey, fadeDuration);
        }

        public void StopBgm(float fadeDuration = 0.3f)
        {
            if (_disposed) return;
            _bgmPlayer.Stop(fadeDuration);
        }

        /// <summary>
        /// 지정한 사운드 키 목록에 매핑된 모든 Addressables AudioClip을 중복 없이 비동기 프리로드함.
        /// </summary>
        public UniTask PreloadSoundKeysAsync(IReadOnlyList<string> soundKeys, CancellationToken ct = default)
        {
            if (_disposed || soundKeys == null || soundKeys.Count == 0)
                return UniTask.CompletedTask;

            var addresses = new List<string>(soundKeys.Count * 2);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < soundKeys.Count; i++)
            {
                string key = soundKeys[i];
                if (string.IsNullOrEmpty(key) ||
                    !_soundTable.TryGet(key, out var variations) ||
                    variations == null)
                {
                    continue;
                }

                for (int j = 0; j < variations.Count; j++)
                {
                    var item = variations[j];
                    if (item != null && !string.IsNullOrEmpty(item.ClipAddress) && seen.Add(item.ClipAddress))
                        addresses.Add(item.ClipAddress);
                }
            }

            return _audioPool.PreloadClipsAsync(addresses, ct);
        }

        private static string ResolveUiSoundKey(UiSfxType type)
        {
            return type switch
            {
                UiSfxType.Click => UiClickKey,
                UiSfxType.Open => UiOpenKey,
                UiSfxType.Close => UiCloseKey,
                UiSfxType.Confirm => UiConfirmKey,
                UiSfxType.Error => UiErrorKey,
                _ => UiClickKey
            };
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _sfxPlayer.Dispose();
            _bgmPlayer.Dispose();

            if (_ownsRoot && _root != null)
                Object.Destroy(_root.gameObject);
        }
    }
}
