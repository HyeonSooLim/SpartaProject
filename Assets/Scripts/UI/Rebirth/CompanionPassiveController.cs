using System;
using System.Collections.Generic;
using GameArch.Audio;
using GameArch.UI;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// PassiveManager 단일 매니저 참조와 CurrencyChangedEvent 및 초기 상태 동기화를 통해
    /// 동료 강화 그리드 및 개별 동료 패시브 순차 개방/강화 팝업을 제어하는 MVC 컨트롤러.
    /// </summary>
    public sealed class CompanionPassiveController : UIPopupBase<CompanionPassiveView>
    {
        private readonly PassiveManager _passiveManager;
        private readonly Func<string, Sprite> _loadSprite;

        private readonly List<CompanionPassiveView.GridCellDisplayData> _gridBuffer = new(8);
        private readonly List<CompanionPassiveView.PassiveRowDisplayData> _rowBuffer = new(4);
        private double _currentRebirthPoints;
        private int _selectedCompanionId = -1;
        private bool _isDetailOpen;

        public CompanionPassiveController(
            CompanionPassiveView view,
            PassiveManager passiveManager,
            Func<string, Sprite> loadSprite = null,
            UIManager uiManager = null)
            : base(view, uiManager)
        {
            _passiveManager = passiveManager;
            _loadSprite = loadSprite;
            _currentRebirthPoints = _passiveManager != null ? _passiveManager.CurrentRebirthPoints : 0.0;

            if (View != null)
            {
                View.OnGridCellClicked += HandleGridCellClicked;
                View.OnUnlockNextCompanionClicked += HandleUnlockNextCompanion;
                View.OnCloseGridClicked += RequestClose;
                View.OnPassiveRowActionClicked += HandlePassiveRowClicked;
                View.OnCloseDetailClicked += CloseDetail;
            }

            Events
                .Subscribe<CurrencyChangedEvent>(OnCurrencyChanged)
                .Subscribe<PassiveUpgradedEvent>(OnPassiveUpgraded);
        }

        protected override void OnOpen()
        {
            _selectedCompanionId = -1;
            _isDetailOpen = false;
            View.ShowGrid();
            MarkDirty();
        }

        protected override void OnClose()
        {
            _selectedCompanionId = -1;
            _isDetailOpen = false;
            if (View != null)
            {
                View.HideDetail();
                if (UIManager == null)
                    View.HideAll();
            }
        }

        public override bool HandleBackKey()
        {
            if (_isDetailOpen)
            {
                CloseDetail();
                return true;
            }

            return base.HandleBackKey();
        }

        public void CloseDetail()
        {
            _selectedCompanionId = -1;
            if (_isDetailOpen)
            {
                _isDetailOpen = false;
                GameEventDispatcher.PublishUiSfx(UiSfxType.Close);
            }

            if (View != null)
                View.HideDetail();

            RequestRefresh();
        }

        protected override void OnRefresh()
        {
            RefreshGrid();
            if (_isDetailOpen)
                RefreshDetail();
        }

        private void RefreshGrid()
        {
            if (IsDisposed || View == null || _passiveManager == null)
                return;

            var companions = _passiveManager.GetOrderedCompanions();
            _gridBuffer.Clear();

            for (int i = 0; i < companions.Count; i++)
            {
                var c = companions[i];
                bool unlocked = _passiveManager.IsCompanionUnlockedForPassive(c.Id);
                _gridBuffer.Add(new CompanionPassiveView.GridCellDisplayData
                {
                    IsUnlocked = unlocked,
                    Name = c.Name,
                    TotalPassiveLevel = unlocked ? _passiveManager.GetCompanionTotalPassiveLevel(c.Id) : 0,
                    Icon = _loadSprite?.Invoke(c.IconAddress)
                });
            }

            var nextLocked = _passiveManager.GetNextLockedCompanionForPassive();
            bool hasNext = nextLocked != null;
            double unlockCost = hasNext ? _passiveManager.GetNextCompanionUnlockCost() : 0.0;

            View.RenderGrid(_currentRebirthPoints, _gridBuffer, hasNext, unlockCost, _currentRebirthPoints >= unlockCost);
        }

        private void RefreshDetail()
        {
            if (IsDisposed || View == null || _passiveManager == null || _selectedCompanionId <= 0)
                return;

            if (!_passiveManager.TryGetCompanion(_selectedCompanionId, out var companion))
                return;

            var passives = _passiveManager.GetOrderedPassivesForCompanion(_selectedCompanionId);
            _rowBuffer.Clear();

            double prevAtkSpd = 1.0;
            double prevDmg = 1.0;
            int uniqueCount = 0;
            int unique2Count = 0;

            for (int i = 0; i < passives.Count; i++)
            {
                var p = passives[i];
                var state = _passiveManager.GetCompanionPassiveState(p.PassiveId);
                bool isCompleted = state.IsUnlocked;
                bool canPurchaseNow = _passiveManager.CanUnlockCompanionPassive(_selectedCompanionId, p.PassiveId);

                string typeTitle = p.PassiveType switch
                {
                    CompanionPassiveType.Unique => "[고유 패시브]",
                    CompanionPassiveType.AttackSpeed => "[공통] 공격 속도",
                    CompanionPassiveType.Damage => "[공통] 피해량",
                    CompanionPassiveType.Unique2 => "[2차 고유 패시브]",
                    _ => "패시브"
                };

                string progressText;
                switch (p.PassiveType)
                {
                    case CompanionPassiveType.AttackSpeed:
                        progressText = $"x{prevAtkSpd:0.##} -> x{p.EffectValue:0.##}";
                        prevAtkSpd = p.EffectValue;
                        break;

                    case CompanionPassiveType.Damage:
                        progressText = $"x{prevDmg:0.##} -> x{p.EffectValue:0.##}";
                        prevDmg = p.EffectValue;
                        break;

                    case CompanionPassiveType.Unique:
                        if (p.IsUnlockOnly)
                        {
                            progressText = isCompleted ? "개방 완료" : "개방";
                        }
                        else
                        {
                            progressText = $"레벨 {1 + uniqueCount} -> {2 + uniqueCount}";
                            uniqueCount++;
                        }
                        break;

                    case CompanionPassiveType.Unique2:
                        if (p.IsUnlockOnly)
                        {
                            progressText = isCompleted ? "개방 완료" : "개방";
                        }
                        else
                        {
                            progressText = $"레벨 {1 + unique2Count} -> {2 + unique2Count}";
                            unique2Count++;
                        }
                        break;

                    default:
                        progressText = isCompleted ? "완료" : "강화";
                        break;
                }

                _rowBuffer.Add(new CompanionPassiveView.PassiveRowDisplayData
                {
                    TypeTitle = typeTitle,
                    Description = p.Description,
                    ProgressText = progressText,
                    IsCompleted = isCompleted,
                    CanPurchaseNow = canPurchaseNow,
                    IsUnlockOnly = p.IsUnlockOnly,
                    Cost = p.Cost,
                    CanAfford = _currentRebirthPoints >= p.Cost
                });
            }

            View.RenderDetail(companion.Name, _currentRebirthPoints, _rowBuffer);
        }

        private void HandleGridCellClicked(int index)
        {
            var companions = _passiveManager.GetOrderedCompanions();
            if (index < 0 || index >= companions.Count)
                return;

            var c = companions[index];
            if (!_passiveManager.IsCompanionUnlockedForPassive(c.Id))
                return;

            _selectedCompanionId = c.Id;
            _isDetailOpen = true;
            View.ShowDetail();
            RefreshDetail();
            GameEventDispatcher.PublishUiSfx(UiSfxType.Open);
        }

        private void HandleUnlockNextCompanion()
        {
            bool ok = _passiveManager.TryUnlockNextCompanionForPassive();
            GameEventDispatcher.PublishUiSfx(ok ? UiSfxType.Confirm : UiSfxType.Error);
        }

        private void HandlePassiveRowClicked(int index)
        {
            if (_selectedCompanionId <= 0)
                return;

            var passives = _passiveManager.GetOrderedPassivesForCompanion(_selectedCompanionId);
            if (index < 0 || index >= passives.Count)
                return;

            bool ok = _passiveManager.TryUnlockOrUpgradeCompanionPassive(_selectedCompanionId, passives[index].PassiveId);
            GameEventDispatcher.PublishUiSfx(ok ? UiSfxType.Confirm : UiSfxType.Error);
        }

        private void OnCurrencyChanged(CurrencyChangedEvent evt)
        {
            if (evt.CurrencyType != CurrencyType.RebirthPoint)
                return;

            _currentRebirthPoints = evt.CurrentAmount;
            RequestRefresh();
        }

        private void OnPassiveUpgraded(PassiveUpgradedEvent evt) => RequestRefresh();

        protected override void OnDispose()
        {
            if (View != null)
            {
                View.OnGridCellClicked -= HandleGridCellClicked;
                View.OnUnlockNextCompanionClicked -= HandleUnlockNextCompanion;
                View.OnCloseGridClicked -= RequestClose;
                View.OnPassiveRowActionClicked -= HandlePassiveRowClicked;
                View.OnCloseDetailClicked -= CloseDetail;
            }
        }
    }
}
