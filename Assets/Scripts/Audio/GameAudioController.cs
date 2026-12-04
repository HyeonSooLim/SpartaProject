using System;
using Cysharp.Threading.Tasks;
using GameArch.EventBus;
using SpartaGame.Core;

namespace SpartaGame.Audio
{
    /// <summary>
    /// EventBus의 UI·전투·스테이지·동료 영입 이벤트를 구독해 AudioManager로 사운드 재생 및 동적 프리로드를 중개하는 컨트롤러.
    /// </summary>
    public sealed class GameAudioController : IDisposable
    {
        private readonly AudioManager _audioManager;
        private readonly string _defaultAttackSoundKey;
        private readonly Func<int, string> _getCompanionAttackSoundKey;
        private readonly string[] _singleKeyBuffer = new string[1];
        private bool _disposed;

        public GameAudioController(
            AudioManager audioManager,
            string defaultAttackSoundKey = "SFX_Attack_Default",
            Func<int, string> getCompanionAttackSoundKey = null)
        {
            _audioManager = audioManager ?? throw new ArgumentNullException(nameof(audioManager));
            _defaultAttackSoundKey = string.IsNullOrEmpty(defaultAttackSoundKey)
                ? "SFX_Attack_Default"
                : defaultAttackSoundKey;
            _getCompanionAttackSoundKey = getCompanionAttackSoundKey;

            EventManager.AddListener<UiSfxEvent>(OnUiSfx);
            EventManager.AddListener<CompanionAttackedEvent>(OnCompanionAttacked);
            EventManager.AddListener<StageChangedEvent>(OnStageChanged);
            EventManager.AddListener<CompanionRecruitedEvent>(OnCompanionRecruited);
        }

        private void OnUiSfx(UiSfxEvent evt)
        {
            if (_disposed || evt == null) return;
            _audioManager.PlayUi(evt.SfxType);
        }

        private void OnCompanionAttacked(CompanionAttackedEvent evt)
        {
            if (_disposed || evt == null) return;
            string soundKey = string.IsNullOrEmpty(evt.AttackSoundKey)
                ? _defaultAttackSoundKey
                : evt.AttackSoundKey;
            _audioManager.PlayByKey(soundKey);
        }

        private void OnStageChanged(StageChangedEvent evt)
        {
            if (_disposed || evt == null || string.IsNullOrEmpty(evt.BgmSoundKey))
                return;

            if (!string.Equals(_audioManager.CurrentBgmSoundKey, evt.BgmSoundKey, StringComparison.Ordinal))
                _audioManager.PlayBgmByKey(evt.BgmSoundKey);
        }

        private void OnCompanionRecruited(CompanionRecruitedEvent evt)
        {
            if (_disposed || evt == null || _getCompanionAttackSoundKey == null)
                return;

            string attackKey = _getCompanionAttackSoundKey(evt.CompanionId);
            if (string.IsNullOrEmpty(attackKey))
                return;

            _singleKeyBuffer[0] = attackKey;
            _audioManager.PreloadSoundKeysAsync(_singleKeyBuffer).Forget();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            EventManager.RemoveListener<UiSfxEvent>(OnUiSfx);
            EventManager.RemoveListener<CompanionAttackedEvent>(OnCompanionAttacked);
            EventManager.RemoveListener<StageChangedEvent>(OnStageChanged);
            EventManager.RemoveListener<CompanionRecruitedEvent>(OnCompanionRecruited);
        }
    }
}
