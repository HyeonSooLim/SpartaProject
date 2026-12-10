using System;
using GameArch.Audio;
using GameArch.EventBus;
using GameArch.UI;
using SpartaGame.Core;
using SpartaGame.Data;

namespace SpartaGame.UI
{
    /// <summary>
    /// 도메인 매니저 참조 없이 EventBus(CurrencyChangedEvent, StageChangedEvent) Push 수신만으로
    /// HUDModel을 갱신하고 HUDView에 반영하며 UIManager를 통해 팝업을 여는 MVC 컨트롤러.
    /// </summary>
    public sealed class HUDController : IDisposable
    {
        private readonly HUDModel _model = new();
        private readonly HUDView _view;
        private readonly UIManager _uiManager;
        private readonly Action _returnToTitleAction;
        private readonly EventScope _events = new();
        private bool _disposed;

        public HUDController(
            HUDView view,
            UIManager uiManager,
            Action returnToTitleAction = null)
        {
            _view = view;
            _uiManager = uiManager;
            _returnToTitleAction = returnToTitleAction;

            if (_view != null)
            {
                _view.OnFormationButtonClicked += HandleFormationClicked;
                _view.OnRebirthButtonClicked += HandleRebirthClicked;
                _view.OnTitleButtonClicked += HandleTitleClicked;
            }

            _events
                .Subscribe<CurrencyChangedEvent>(OnCurrencyChanged)
                .Subscribe<StageChangedEvent>(OnStageChanged);

            _view?.Render(_model);
        }

        private void HandleFormationClicked() => _uiManager?.Open<FormationController>();
        private void HandleRebirthClicked() => _uiManager?.Open<RebirthController>();

        private void HandleTitleClicked()
        {
            if (_disposed) return;
            GameEventDispatcher.PublishUiSfx(UiSfxType.Click);
            _returnToTitleAction?.Invoke();
        }

        private void OnCurrencyChanged(CurrencyChangedEvent evt)
        {
            if (_disposed || _view == null || evt == null) return;

            if (evt.CurrencyType == CurrencyType.Gold)
                _model.Gold = evt.CurrentAmount;
            else if (evt.CurrencyType == CurrencyType.Gem)
                _model.Gems = evt.CurrentAmount;
            else
                return;

            _view.Render(_model);
        }

        private void OnStageChanged(StageChangedEvent evt)
        {
            if (_disposed || _view == null || evt == null) return;

            _model.StageText = string.IsNullOrEmpty(evt.StageDisplayName) ? "1-1" : evt.StageDisplayName;
            _model.TotalMonsters = evt.TotalMonsters;
            _model.DefeatedMonsters = Math.Max(0, evt.TotalMonsters - evt.RemainingMonsters);
            _model.CanRebirth = evt.CanRebirth;
            _view.Render(_model);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_view != null)
            {
                _view.OnFormationButtonClicked -= HandleFormationClicked;
                _view.OnRebirthButtonClicked -= HandleRebirthClicked;
                _view.OnTitleButtonClicked -= HandleTitleClicked;
            }

            _events.Dispose();
        }
    }
}
