using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;

namespace SpartaGame.UI
{
    /// <summary>
    /// RebirthManager와 PassiveManager만 참조하고 재화 변동은 CurrencyChangedEvent로 캐싱해
    /// 환생 화면, 환생 확인 팝업, 플레이어 패시브 해금/강화를 제어하는 MVC 컨트롤러.
    /// </summary>
    public sealed class RebirthController : IDisposable
    {
        private readonly RebirthView _view;
        private readonly RebirthManager _rebirthManager;
        private readonly PassiveManager _passiveManager;
        private readonly Action _openCompanionPassiveAction;
        private readonly List<RebirthView.PlayerPassiveDisplayData> _displayBuffer = new(4);
        private double _currentRebirthPoints;
        private bool _isOpen;
        private bool _disposed;

        public RebirthController(
            RebirthView view,
            RebirthManager rebirthManager,
            PassiveManager passiveManager,
            Action openCompanionPassiveAction)
        {
            _view = view;
            _rebirthManager = rebirthManager;
            _passiveManager = passiveManager;
            _openCompanionPassiveAction = openCompanionPassiveAction;

            if (_view != null)
            {
                _view.OnRequestRebirthConfirm += HandleRequestConfirm;
                _view.OnConfirmRebirthExecute += HandleConfirmExecute;
                _view.OnCancelRebirthConfirm += HandleCancelConfirm;
                _view.OnUpgradePlayerPassiveClicked += HandleUpgradePassive;
                _view.OnUnlockNextPassiveClicked += HandleUnlockNextPassive;
                _view.OnOpenCompanionUpgradeClicked += HandleOpenCompanionUpgrade;
                _view.OnCloseClicked += Close;
                _view.Hide();
            }

            EventManager.AddListener<CurrencyChangedEvent>(OnCurrencyChanged);
            EventManager.AddListener<StageChangedEvent>(OnStageChanged);
            EventManager.AddListener<PassiveUpgradedEvent>(OnPassiveUpgraded);
            EventManager.AddListener<RebirthExecutedEvent>(OnRebirthExecuted);
        }

        public void Open()
        {
            if (_disposed || _view == null) return;
            _isOpen = true;
            _view.Show();
            Refresh();
            GameEventDispatcher.PublishUiSfx(UiSfxType.Open);
        }

        public void Close()
        {
            if (_isOpen)
            {
                _isOpen = false;
                GameEventDispatcher.PublishUiSfx(UiSfxType.Close);
            }
            if (_view != null)
                _view.Hide();
        }

        public void Refresh()
        {
            if (_disposed || _view == null || _passiveManager == null) return;

            bool canRebirth = _rebirthManager != null && _rebirthManager.CanRebirth();
            double expectedRp = _rebirthManager != null ? _rebirthManager.GetExpectedRebirthPoints() : 0.0;

            _displayBuffer.Clear();
            var ordered = _passiveManager.GetOrderedPlayerPassives();
            int baseSlots = _passiveManager.BaseCompanionSlots;

            for (int i = 0; i < ordered.Count; i++)
            {
                var data = ordered[i];
                var state = _passiveManager.GetPlayerPassiveState(data.PassiveId);
                double cost = _passiveManager.GetPlayerPassiveUpgradeCost(data, state.Level);

                string title = data.PassiveType == PlayerPassiveType.CompanionSlot ? "동료 슬롯" : "추가 피해";
                string valueChange;
                if (data.PassiveType == PlayerPassiveType.CompanionSlot)
                {
                    int cur = baseSlots + (int)Math.Round(state.Level * data.ValuePerLevel);
                    int next = baseSlots + (int)Math.Round((state.Level + 1) * data.ValuePerLevel);
                    valueChange = state.Level >= data.MaxLevel ? $"{cur} (MAX)" : $"{cur} → {next}";
                }
                else
                {
                    double cur = state.Level * data.ValuePerLevel;
                    double next = (state.Level + 1) * data.ValuePerLevel;
                    valueChange = state.Level >= data.MaxLevel ? $"+{cur:N0} (MAX)" : $"+{cur:N0} → +{next:N0}";
                }

                _displayBuffer.Add(new RebirthView.PlayerPassiveDisplayData
                {
                    PassiveId = data.PassiveId,
                    IsUnlocked = state.IsUnlocked,
                    Title = title,
                    Description = data.Description,
                    ValueChange = valueChange,
                    Level = state.Level,
                    MaxLevel = data.MaxLevel,
                    UpgradeCost = cost,
                    CanAfford = _currentRebirthPoints >= cost
                });
            }

            var nextLocked = _passiveManager.GetNextLockedPlayerPassive();
            bool hasLocked = nextLocked != null;
            double unlockCost = hasLocked ? nextLocked.UnlockCost : 0.0;

            _view.Render(_currentRebirthPoints, canRebirth, expectedRp, _displayBuffer, hasLocked, unlockCost, _currentRebirthPoints >= unlockCost);
        }

        private void HandleRequestConfirm()
        {
            if (_rebirthManager == null || !_rebirthManager.CanRebirth()) return;
            _view.ShowConfirm(_rebirthManager.GetExpectedRebirthPoints());
            GameEventDispatcher.PublishUiSfx(UiSfxType.Open);
        }

        private void HandleConfirmExecute()
        {
            _view.HideConfirm();
            bool executed = _rebirthManager.TryExecuteRebirth();
            GameEventDispatcher.PublishUiSfx(executed ? UiSfxType.Confirm : UiSfxType.Error);
            Refresh();
        }

        private void HandleCancelConfirm()
        {
            _view.HideConfirm();
            GameEventDispatcher.PublishUiSfx(UiSfxType.Close);
        }

        private void HandleUpgradePassive(int passiveId)
        {
            bool ok = _passiveManager.TryUpgradePlayerPassive(passiveId);
            GameEventDispatcher.PublishUiSfx(ok ? UiSfxType.Confirm : UiSfxType.Error);
        }

        private void HandleUnlockNextPassive()
        {
            bool ok = _passiveManager.TryUnlockNextPlayerPassive();
            GameEventDispatcher.PublishUiSfx(ok ? UiSfxType.Confirm : UiSfxType.Error);
        }

        private void HandleOpenCompanionUpgrade() => _openCompanionPassiveAction?.Invoke();

        private void OnCurrencyChanged(CurrencyChangedEvent evt)
        {
            if (evt.CurrencyType == CurrencyType.RebirthPoint)
            {
                _currentRebirthPoints = evt.CurrentAmount;
                Refresh();
            }
            else if (evt.CurrencyType == CurrencyType.Gold)
            {
                Refresh();
            }
        }

        private void OnStageChanged(StageChangedEvent evt) => Refresh();
        private void OnPassiveUpgraded(PassiveUpgradedEvent evt) => Refresh();
        private void OnRebirthExecuted(RebirthExecutedEvent evt) => Refresh();

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_view != null)
            {
                _view.OnRequestRebirthConfirm -= HandleRequestConfirm;
                _view.OnConfirmRebirthExecute -= HandleConfirmExecute;
                _view.OnCancelRebirthConfirm -= HandleCancelConfirm;
                _view.OnUpgradePlayerPassiveClicked -= HandleUpgradePassive;
                _view.OnUnlockNextPassiveClicked -= HandleUnlockNextPassive;
                _view.OnOpenCompanionUpgradeClicked -= HandleOpenCompanionUpgrade;
                _view.OnCloseClicked -= Close;
            }

            EventManager.RemoveListener<CurrencyChangedEvent>(OnCurrencyChanged);
            EventManager.RemoveListener<StageChangedEvent>(OnStageChanged);
            EventManager.RemoveListener<PassiveUpgradedEvent>(OnPassiveUpgraded);
            EventManager.RemoveListener<RebirthExecutedEvent>(OnRebirthExecuted);
        }
    }
}
