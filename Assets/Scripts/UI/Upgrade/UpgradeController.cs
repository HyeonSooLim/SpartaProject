using System;
using System.Collections.Generic;
using GameArch.Audio;
using GameArch.Core;
using GameArch.EventBus;
using GameArch.UI;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// UpgradeManager 단일 매니저 참조와 CurrencyChangedEvent 캐싱, ITickable 기반 쿨타임 갱신을 통해
    /// 보유 동료 슬롯의 레벨·강화 등급·경험치 바·실시간 쿨타임 표시와 강화/영입 입력을 제어하는 MVC 컨트롤러.
    /// </summary>
    public sealed class UpgradeController : ITickable, IDisposable
    {
        private readonly UpgradeView _view;
        private readonly UpgradeManager _upgradeManager;
        private readonly UIManager _uiManager;
        private readonly TickManager _tickManager;
        private readonly Func<string, Sprite> _loadSprite;
        private readonly List<UpgradeView.RowDisplayData> _rowBuffer = new(8);
        private readonly List<float> _cooldownBuffer = new(8);
        private readonly List<float> _lastCooldownBuffer = new(8);
        private readonly EventScope _events = new();
        private double _currentGold;
        private bool _disposed;

        public UpgradeController(
            UpgradeView view,
            UpgradeManager upgradeManager,
            UIManager uiManager,
            TickManager tickManager = null,
            Func<string, Sprite> loadSprite = null)
        {
            _view = view;
            _upgradeManager = upgradeManager;
            _uiManager = uiManager;
            _tickManager = tickManager;
            _loadSprite = loadSprite;

            if (_view != null)
            {
                _view.OnLevelUpRowClicked += HandleLevelUpClicked;
                _view.OnRecruitButtonClicked += HandleRecruitClicked;
            }

            _events
                .Subscribe<CurrencyChangedEvent>(OnCurrencyChanged)
                .Subscribe<CompanionRecruitedEvent>(OnPartyChanged)
                .Subscribe<CompanionLevelUpEvent>(OnPartyChanged)
                .Subscribe<PassiveUpgradedEvent>(OnPassiveUpgraded)
                .Subscribe<RebirthExecutedEvent>(OnRebirthExecuted);

            _tickManager?.Register(this);

            Refresh();
        }

        public void OnTick(float deltaTime) => RefreshCooldowns();

        public void Refresh()
        {
            if (_disposed || _view == null || _upgradeManager == null) return;

            _rowBuffer.Clear();
            _lastCooldownBuffer.Clear();
            var companions = _upgradeManager.ActiveCompanions;
            int expPerTier = _upgradeManager.ExpPerTier;
            int maxTier = _upgradeManager.MaxUpgradeTier;

            for (int i = 0; i < companions.Count; i++)
            {
                var actor = companions[i];
                if (actor == null || actor.Data == null) continue;

                double cost = _upgradeManager.GetCompanionLevelUpCost(actor);
                float expProgress = actor.UpgradeTier >= maxTier
                    ? 1f
                    : (float)actor.UpgradeExp / expPerTier;

                _rowBuffer.Add(new UpgradeView.RowDisplayData
                {
                    Name = actor.Data.Name,
                    Level = actor.Level,
                    UpgradeTier = actor.UpgradeTier,
                    MaxUpgradeTier = maxTier,
                    ExpProgress = expProgress,
                    CooldownProgress = actor.CooldownProgress,
                    Dps = actor.GetCurrentDps(),
                    LevelUpCost = cost,
                    CanAfford = _currentGold >= cost,
                    RoleColor = GetRoleColor(actor.Data.Role),
                    Icon = _loadSprite?.Invoke(actor.Data.IconAddress)
                });
            }

            bool canRecruitMore = _upgradeManager.CanRecruitMore();
            double recruitCost = _upgradeManager.GetNextRecruitCost();
            bool canAffordRecruit = canRecruitMore && _currentGold >= recruitCost;
            bool showLockedNotice = !canRecruitMore && _upgradeManager.MaxCompanionSlots < 8;

            _view.Render(_rowBuffer, canRecruitMore, canAffordRecruit, recruitCost, showLockedNotice);
        }

        public void RefreshCooldowns()
        {
            if (_disposed || _view == null || _upgradeManager == null) return;

            _cooldownBuffer.Clear();
            var companions = _upgradeManager.ActiveCompanions;
            bool changed = _lastCooldownBuffer.Count != companions.Count;

            for (int i = 0; i < companions.Count; i++)
            {
                var actor = companions[i];
                float value = actor != null ? actor.CooldownProgress : 0f;
                _cooldownBuffer.Add(value);

                if (!changed && Mathf.Abs(value - _lastCooldownBuffer[i]) >= 0.002f)
                    changed = true;
            }

            if (!changed)
                return;

            _lastCooldownBuffer.Clear();
            _lastCooldownBuffer.AddRange(_cooldownBuffer);
            _view.UpdateCooldowns(_cooldownBuffer);
        }

        private static Color GetRoleColor(CompanionRole role)
        {
            return role switch
            {
                CompanionRole.Hero => new Color(0.95f, 0.78f, 0.25f, 1f),
                CompanionRole.Warrior => new Color(0.92f, 0.35f, 0.35f, 1f),
                CompanionRole.Archer => new Color(0.35f, 0.85f, 0.45f, 1f),
                CompanionRole.Mage => new Color(0.45f, 0.55f, 0.98f, 1f),
                CompanionRole.Lancer => new Color(0.35f, 0.85f, 0.95f, 1f),
                _ => Color.white
            };
        }

        private void HandleLevelUpClicked(int index)
        {
            var companions = _upgradeManager.ActiveCompanions;
            if (index < 0 || index >= companions.Count) return;
            bool upgraded = _upgradeManager.TryLevelUpCompanion(companions[index]);
            GameEventDispatcher.PublishUiSfx(upgraded ? UiSfxType.Confirm : UiSfxType.Error);
        }

        private void HandleRecruitClicked() => _uiManager?.Open<CompanionPickController>();

        private void OnCurrencyChanged(CurrencyChangedEvent evt)
        {
            if (evt.CurrencyType != CurrencyType.Gold) return;
            _currentGold = evt.CurrentAmount;
            Refresh();
        }

        private void OnPartyChanged(CompanionRecruitedEvent evt) => Refresh();
        private void OnPartyChanged(CompanionLevelUpEvent evt) => Refresh();
        private void OnPassiveUpgraded(PassiveUpgradedEvent evt) => Refresh();
        private void OnRebirthExecuted(RebirthExecutedEvent evt) => Refresh();

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _tickManager?.Unregister(this);

            if (_view != null)
            {
                _view.OnLevelUpRowClicked -= HandleLevelUpClicked;
                _view.OnRecruitButtonClicked -= HandleRecruitClicked;
            }

            _events.Dispose();
        }
    }
}
