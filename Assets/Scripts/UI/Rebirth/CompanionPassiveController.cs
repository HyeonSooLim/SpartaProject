using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;

namespace SpartaGame.UI
{
    /// <summary>
    /// PassiveManager 단일 매니저 참조와 CurrencyChangedEvent 캐싱을 통해
    /// 동료 강화 그리드 및 개별 동료 패시브 순차 개방/강화 팝업을 제어하는 MVC 컨트롤러.
    /// </summary>
    public sealed class CompanionPassiveController : IDisposable
    {
        private readonly CompanionPassiveView _view;
        private readonly PassiveManager _passiveManager;

        private readonly List<CompanionPassiveView.GridCellDisplayData> _gridBuffer = new(8);
        private readonly List<CompanionPassiveView.PassiveRowDisplayData> _rowBuffer = new(4);
        private double _currentRebirthPoints;
        private int _selectedCompanionId = -1;
        private bool _disposed;

        public CompanionPassiveController(CompanionPassiveView view, PassiveManager passiveManager)
        {
            _view = view;
            _passiveManager = passiveManager;

            if (_view != null)
            {
                _view.OnGridCellClicked += HandleGridCellClicked;
                _view.OnUnlockNextCompanionClicked += HandleUnlockNextCompanion;
                _view.OnCloseGridClicked += CloseAll;
                _view.OnPassiveRowActionClicked += HandlePassiveRowClicked;
                _view.OnCloseDetailClicked += CloseDetail;
                _view.HideAll();
            }

            EventManager.AddListener<CurrencyChangedEvent>(OnCurrencyChanged);
            EventManager.AddListener<PassiveUpgradedEvent>(OnPassiveUpgraded);
        }

        public void OpenGrid()
        {
            if (_disposed || _view == null) return;
            _selectedCompanionId = -1;
            _view.ShowGrid();
            RefreshGrid();
        }

        public void CloseAll()
        {
            _selectedCompanionId = -1;
            if (_view != null)
                _view.HideAll();
        }

        public void CloseDetail()
        {
            _selectedCompanionId = -1;
            if (_view != null)
                _view.HideDetail();
            RefreshGrid();
        }

        public void RefreshGrid()
        {
            if (_disposed || _view == null || _passiveManager == null) return;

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
                    TotalPassiveLevel = unlocked ? _passiveManager.GetCompanionTotalPassiveLevel(c.Id) : 0
                });
            }

            var nextLocked = _passiveManager.GetNextLockedCompanionForPassive();
            bool hasNext = nextLocked != null;
            double unlockCost = hasNext ? _passiveManager.GetNextCompanionUnlockCost() : 0.0;

            _view.RenderGrid(_currentRebirthPoints, _gridBuffer, hasNext, unlockCost, _currentRebirthPoints >= unlockCost);
        }

        public void RefreshDetail()
        {
            if (_disposed || _view == null || _passiveManager == null || _selectedCompanionId <= 0) return;
            if (!_passiveManager.TryGetCompanion(_selectedCompanionId, out var companion)) return;

            var passives = _passiveManager.GetOrderedPassivesForCompanion(_selectedCompanionId);
            _rowBuffer.Clear();

            for (int i = 0; i < passives.Count; i++)
            {
                var p = passives[i];
                var state = _passiveManager.GetCompanionPassiveState(p.PassiveId);
                bool canUnlockNow = _passiveManager.CanUnlockCompanionPassive(_selectedCompanionId, p.PassiveId);
                double cost = state.IsUnlocked
                    ? _passiveManager.GetCompanionPassiveUpgradeCost(p, state.Level)
                    : p.UnlockCost;

                string typeTitle = p.PassiveType switch
                {
                    CompanionPassiveType.Unique => "[고유 패시브]",
                    CompanionPassiveType.AttackSpeed => "[공통] 공격 속도",
                    CompanionPassiveType.Damage => "[공통] 피해량",
                    _ => "패시브"
                };

                _rowBuffer.Add(new CompanionPassiveView.PassiveRowDisplayData
                {
                    TypeTitle = typeTitle,
                    Description = p.Description,
                    IsUnlocked = state.IsUnlocked,
                    CanUnlockNow = canUnlockNow,
                    Level = state.Level,
                    MaxLevel = p.MaxLevel,
                    Cost = cost,
                    CanAfford = _currentRebirthPoints >= cost
                });
            }

            _view.RenderDetail(companion.Name, _currentRebirthPoints, _rowBuffer);
        }

        private void HandleGridCellClicked(int index)
        {
            var companions = _passiveManager.GetOrderedCompanions();
            if (index < 0 || index >= companions.Count) return;

            var c = companions[index];
            if (!_passiveManager.IsCompanionUnlockedForPassive(c.Id)) return;

            _selectedCompanionId = c.Id;
            _view.ShowDetail();
            RefreshDetail();
        }

        private void HandleUnlockNextCompanion() => _passiveManager.TryUnlockNextCompanionForPassive();

        private void HandlePassiveRowClicked(int index)
        {
            if (_selectedCompanionId <= 0) return;
            var passives = _passiveManager.GetOrderedPassivesForCompanion(_selectedCompanionId);
            if (index < 0 || index >= passives.Count) return;

            _passiveManager.TryUnlockOrUpgradeCompanionPassive(_selectedCompanionId, passives[index].PassiveId);
        }

        private void OnCurrencyChanged(CurrencyChangedEvent evt)
        {
            if (evt.CurrencyType != CurrencyType.RebirthPoint) return;
            _currentRebirthPoints = evt.CurrentAmount;
            RefreshGrid();
            RefreshDetail();
        }

        private void OnPassiveUpgraded(PassiveUpgradedEvent evt)
        {
            RefreshGrid();
            RefreshDetail();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_view != null)
            {
                _view.OnGridCellClicked -= HandleGridCellClicked;
                _view.OnUnlockNextCompanionClicked -= HandleUnlockNextCompanion;
                _view.OnCloseGridClicked -= CloseAll;
                _view.OnPassiveRowActionClicked -= HandlePassiveRowClicked;
                _view.OnCloseDetailClicked -= CloseDetail;
            }

            EventManager.RemoveListener<CurrencyChangedEvent>(OnCurrencyChanged);
            EventManager.RemoveListener<PassiveUpgradedEvent>(OnPassiveUpgraded);
        }
    }
}
