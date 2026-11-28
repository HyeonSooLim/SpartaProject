using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Combat;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Formation;

namespace SpartaGame.Progression
{
    /// <summary>
    /// 골드 기반 동료 레벨업 및 동료 슬롯 오픈(랜덤 2종 중 1종 선택 영입)을 관리하는 매니저.
    /// </summary>
    public sealed class UpgradeManager
    {
        private readonly GameDataManager _dataManager;
        private readonly GameBalanceConfigSO _balanceConfig;
        private readonly CurrencyManager _currencyManager;
        private readonly FormationManager _formationManager;
        private readonly System.Random _random = new();

        private int _bonusCompanionSlots;

        public int MaxCompanionSlots
        {
            get
            {
                int baseSlots = _balanceConfig != null ? _balanceConfig.initialMaxCompanionSlots : 3;
                int hardCap = _balanceConfig != null ? _balanceConfig.maxGridCompanionSlots : 8;
                return Math.Min(hardCap, baseSlots + _bonusCompanionSlots);
            }
        }

        public int ExpPerTier => _balanceConfig != null ? Math.Max(1, _balanceConfig.upgradeExpPerTier) : 10;
        public int MaxUpgradeTier => _balanceConfig != null ? Math.Max(1, _balanceConfig.maxUpgradeTier) : 5;
        public int CurrentCompanionCount => _formationManager.ActiveCompanions.Count;
        public IReadOnlyList<CompanionActor> ActiveCompanions => _formationManager.ActiveCompanions;

        public UpgradeManager(
            GameDataManager dataManager,
            GameBalanceConfigSO balanceConfig,
            CurrencyManager currencyManager,
            FormationManager formationManager)
        {
            _dataManager = dataManager;
            _balanceConfig = balanceConfig;
            _currencyManager = currencyManager;
            _formationManager = formationManager;
        }

        public void SetBonusCompanionSlots(int bonusSlots)
        {
            _bonusCompanionSlots = Math.Max(0, bonusSlots);
        }

        public bool CanRecruitMore()
        {
            return CurrentCompanionCount < MaxCompanionSlots
                   && _formationManager.Grid.TryFindEmptySlot(out _, out _);
        }

        public double GetNextRecruitCost()
        {
            int nextSlotNumber = CurrentCompanionCount + 1;
            if (_dataManager.SlotUnlockCosts.TryGet(nextSlotNumber, out var costData))
                return costData.GoldCost;

            return Math.Ceiling(50.0 * Math.Pow(3.5, Math.Max(0, nextSlotNumber - 2)));
        }

        public bool CanAffordRecruit()
            => CanRecruitMore() && _currencyManager.Gold >= GetNextRecruitCost();

        /// <summary>
        /// 영입 팝업에 제시할 랜덤 동료 후보(기본 2종)를 추출함. 미보유 동료를 우선 선정함.
        /// </summary>
        public List<CompanionData> GenerateRecruitOffers()
        {
            int offerCount = _balanceConfig != null ? _balanceConfig.recruitOfferCount : 2;
            var ownedIds = new HashSet<int>();
            var active = _formationManager.ActiveCompanions;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i]?.Data != null)
                    ownedIds.Add(active[i].Data.Id);
            }

            var unownedPool = new List<CompanionData>();
            var allRecruitablePool = new List<CompanionData>();

            foreach (var companion in _dataManager.Companions.Values)
            {
                if (companion.IsDefault) continue;
                allRecruitablePool.Add(companion);
                if (!ownedIds.Contains(companion.Id))
                    unownedPool.Add(companion);
            }

            var offers = new List<CompanionData>(offerCount);
            PickRandomDistinct(unownedPool, offers, offerCount);
            if (offers.Count < offerCount)
                PickRandomDistinct(allRecruitablePool, offers, offerCount);

            return offers;
        }

        public bool TryRecruitCompanion(int companionId, out CompanionActor recruited)
        {
            recruited = null;
            if (!CanAffordRecruit())
                return false;

            if (!_dataManager.Companions.TryGet(companionId, out var companionData))
                return false;

            double cost = GetNextRecruitCost();
            if (!_currencyManager.TrySpendGold(cost))
                return false;

            if (!_formationManager.TrySpawnInEmptySlot(companionData, level: 1, out recruited, out int row, out int col))
            {
                _currencyManager.AddGold(cost);
                return false;
            }

            var evt = EventPool<CompanionRecruitedEvent>.GetEvent();
            evt.CompanionId = companionData.Id;
            evt.GridRow = row;
            evt.GridCol = col;
            EventManager.Broadcast(evt);
            EventPool<CompanionRecruitedEvent>.ReturnEvent(evt);

            return true;
        }

        public double GetCompanionLevelUpCost(CompanionActor actor)
        {
            if (actor == null || _balanceConfig == null) return 0.0;
            return _balanceConfig.CalculateCompanionLevelUpCost(actor.Level);
        }

        public bool TryLevelUpCompanion(CompanionActor actor)
        {
            if (actor == null || actor.Data == null)
                return false;

            double cost = GetCompanionLevelUpCost(actor);
            if (!_currencyManager.TrySpendGold(cost))
                return false;

            int nextLevel = actor.Level + 1;
            int nextTier = actor.UpgradeTier;
            int nextExp = actor.UpgradeExp + 1;
            if (nextTier < MaxUpgradeTier && nextExp >= ExpPerTier)
            {
                nextExp = 0;
                nextTier++;
            }

            actor.SetUpgradeProgress(nextLevel, nextTier, nextExp);

            var evt = EventPool<CompanionLevelUpEvent>.GetEvent();
            evt.CompanionId = actor.Data.Id;
            evt.NewLevel = actor.Level;
            EventManager.Broadcast(evt);
            EventPool<CompanionLevelUpEvent>.ReturnEvent(evt);

            return true;
        }

        private void PickRandomDistinct(List<CompanionData> source, List<CompanionData> target, int desiredCount)
        {
            var candidates = new List<CompanionData>();
            for (int i = 0; i < source.Count; i++)
            {
                if (!target.Contains(source[i]))
                    candidates.Add(source[i]);
            }

            while (target.Count < desiredCount && candidates.Count > 0)
            {
                int idx = _random.Next(candidates.Count);
                target.Add(candidates[idx]);
                candidates.RemoveAt(idx);
            }
        }
    }
}
