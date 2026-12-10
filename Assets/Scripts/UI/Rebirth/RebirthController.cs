using System;
using System.Collections.Generic;
using GameArch.Audio;
using GameArch.UI;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;

namespace SpartaGame.UI
{
    /// <summary>
    /// RebirthManager와 PassiveManager만 참조하고 재화 변동은 CurrencyChangedEvent 및 초기 상태 동기화로 관리하며
    /// 환생 화면, 환생 확인 팝업, 플레이어 패시브 해금/강화를 제어하는 MVC 컨트롤러.
    /// </summary>
    public sealed class RebirthController : UIPopupBase<RebirthView>
    {
        private readonly RebirthManager _rebirthManager;
        private readonly PassiveManager _passiveManager;
        private readonly List<RebirthView.PlayerPassiveDisplayData> _displayBuffer = new(4);
        private double _currentRebirthPoints;

        public RebirthController(
            RebirthView view,
            RebirthManager rebirthManager,
            PassiveManager passiveManager,
            UIManager uiManager = null)
            : base(view, uiManager)
        {
            _rebirthManager = rebirthManager;
            _passiveManager = passiveManager;
            _currentRebirthPoints = _passiveManager != null ? _passiveManager.CurrentRebirthPoints : 0.0;

            if (View != null)
            {
                View.OnRequestRebirthConfirm += HandleRequestConfirm;
                View.OnConfirmRebirthExecute += HandleConfirmExecute;
                View.OnCancelRebirthConfirm += HandleCancelConfirm;
                View.OnUpgradePlayerPassiveClicked += HandleUpgradePassive;
                View.OnUnlockNextPassiveClicked += HandleUnlockNextPassive;
                View.OnOpenCompanionUpgradeClicked += HandleOpenCompanionUpgrade;
                View.OnCloseClicked += RequestClose;
            }

            Events
                .Subscribe<CurrencyChangedEvent>(OnCurrencyChanged)
                .Subscribe<StageChangedEvent>(OnStageChanged)
                .Subscribe<PassiveUpgradedEvent>(OnPassiveUpgraded)
                .Subscribe<RebirthExecutedEvent>(OnRebirthExecuted);
        }

        protected override void OnOpen()
        {
            View.Show();
            MarkDirty();
        }

        protected override void OnClose()
        {
            if (View != null)
            {
                View.HideConfirm();
                if (UIManager == null)
                    View.Hide();
            }
        }

        public override bool HandleBackKey()
        {
            if (View != null && View.IsConfirmOpen)
            {
                HandleCancelConfirm();
                return true;
            }

            return base.HandleBackKey();
        }

        protected override void OnRefresh()
        {
            if (IsDisposed || View == null || _passiveManager == null)
                return;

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

            View.Render(_currentRebirthPoints, canRebirth, expectedRp, _displayBuffer, hasLocked, unlockCost, _currentRebirthPoints >= unlockCost);
        }

        private void HandleRequestConfirm()
        {
            if (_rebirthManager == null || !_rebirthManager.CanRebirth()) return;
            View.ShowConfirm(_rebirthManager.GetExpectedRebirthPoints());
            GameEventDispatcher.PublishUiSfx(UiSfxType.Open);
        }

        private void HandleConfirmExecute()
        {
            View.HideConfirm();
            bool executed = _rebirthManager.TryExecuteRebirth();
            GameEventDispatcher.PublishUiSfx(executed ? UiSfxType.Confirm : UiSfxType.Error);
            RequestRefresh();
        }

        private void HandleCancelConfirm()
        {
            View.HideConfirm();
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

        private void HandleOpenCompanionUpgrade() => UIManager?.Open<CompanionPassiveController>();

        private void OnCurrencyChanged(CurrencyChangedEvent evt)
        {
            if (evt.CurrencyType == CurrencyType.RebirthPoint)
            {
                _currentRebirthPoints = evt.CurrentAmount;
                RequestRefresh();
            }
            else if (evt.CurrencyType == CurrencyType.Gold)
            {
                RequestRefresh();
            }
        }

        private void OnStageChanged(StageChangedEvent evt) => RequestRefresh();
        private void OnPassiveUpgraded(PassiveUpgradedEvent evt) => RequestRefresh();
        private void OnRebirthExecuted(RebirthExecutedEvent evt) => RequestRefresh();

        protected override void OnDispose()
        {
            if (View != null)
            {
                View.OnRequestRebirthConfirm -= HandleRequestConfirm;
                View.OnConfirmRebirthExecute -= HandleConfirmExecute;
                View.OnCancelRebirthConfirm -= HandleCancelConfirm;
                View.OnUpgradePlayerPassiveClicked -= HandleUpgradePassive;
                View.OnUnlockNextPassiveClicked -= HandleUnlockNextPassive;
                View.OnOpenCompanionUpgradeClicked -= HandleOpenCompanionUpgrade;
                View.OnCloseClicked -= RequestClose;
            }
        }
    }
}
