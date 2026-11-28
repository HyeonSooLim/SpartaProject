using System;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;

namespace SpartaGame.UI
{
    /// <summary>
    /// 도메인 매니저 참조 없이 EventBus(CurrencyChangedEvent, StageChangedEvent) Push 수신만으로
    /// HUDModel을 갱신하고 HUDView에 반영하는 순수 이벤트 기반 MVC 컨트롤러.
    /// </summary>
    public sealed class HUDController : IDisposable
    {
        private readonly HUDModel _model = new();
        private readonly HUDView _view;
        private readonly Action _openFormationAction;
        private readonly Action _openRebirthAction;
        private bool _disposed;

        public HUDController(
            HUDView view,
            Action openFormationAction,
            Action openRebirthAction)
        {
            _view = view;
            _openFormationAction = openFormationAction;
            _openRebirthAction = openRebirthAction;

            if (_view != null)
            {
                _view.OnFormationButtonClicked += HandleFormationClicked;
                _view.OnRebirthButtonClicked += HandleRebirthClicked;
            }

            EventManager.AddListener<CurrencyChangedEvent>(OnCurrencyChanged);
            EventManager.AddListener<StageChangedEvent>(OnStageChanged);

            _view?.Render(_model);
        }

        private void HandleFormationClicked() => _openFormationAction?.Invoke();
        private void HandleRebirthClicked() => _openRebirthAction?.Invoke();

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
            }

            EventManager.RemoveListener<CurrencyChangedEvent>(OnCurrencyChanged);
            EventManager.RemoveListener<StageChangedEvent>(OnStageChanged);
        }
    }
}
