using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Formation;

namespace SpartaGame.Progression
{
    /// <summary>
    /// 환생 포인트를 사용해 플레이어 패시브(동료 슬롯, 추가 피해)와
    /// 동료별 패시브(고유 1종, 공격 속도, 피해량)를 개방·강화하고 전투 액터에 적용하는 매니저.
    /// </summary>
    public sealed class PassiveManager : IDisposable
    {
        private readonly GameDataManager _dataManager;
        private readonly CurrencyManager _currencyManager;
        private readonly FormationManager _formationManager;
        private readonly UpgradeManager _upgradeManager;

        private readonly Dictionary<int, PassiveUpgradeState> _playerPassives = new();
        private readonly Dictionary<int, PassiveUpgradeState> _companionPassives = new();
        private readonly HashSet<int> _unlockedCompanionsForPassive = new();

        private readonly List<PlayerPassiveData> _orderedPlayerPassives = new();
        private readonly List<CompanionData> _orderedCompanions = new();
        private readonly EventScope _events = new();

        private bool _disposed;

        public int BaseCompanionSlots { get; }
        public double CurrentRebirthPoints => _currencyManager != null ? _currencyManager.RebirthPoints : 0.0;

        public PassiveManager(
            GameDataManager dataManager,
            CurrencyManager currencyManager,
            FormationManager formationManager,
            UpgradeManager upgradeManager,
            int baseCompanionSlots = 3,
            int defaultCompanionId = 1001)
        {
            _dataManager = dataManager;
            _currencyManager = currencyManager;
            _formationManager = formationManager;
            _upgradeManager = upgradeManager;
            BaseCompanionSlots = Math.Max(1, baseCompanionSlots);

            BuildOrderedCaches();
            InitializeDefaultStates(defaultCompanionId);

            _events.Subscribe<CompanionRecruitedEvent>(OnCompanionRecruited);
        }

        public bool TryGetCompanion(int companionId, out CompanionData data)
            => _dataManager.Companions.TryGet(companionId, out data);

        public IReadOnlyList<PlayerPassiveData> GetOrderedPlayerPassives() => _orderedPlayerPassives;
        public IReadOnlyList<CompanionData> GetOrderedCompanions() => _orderedCompanions;

        /// <summary>
        /// 지정한 동료의 패시브 데이터 목록을 데이터 매니저에서 직접 조회해 반환함.
        /// </summary>
        public IReadOnlyList<CompanionPassiveData> GetOrderedPassivesForCompanion(int companionId)
        {
            return _dataManager.CompanionPassives.TryGet(companionId, out var list)
                    ? list
                    : System.Array.Empty<CompanionPassiveData>();
        }

        public PassiveUpgradeState GetPlayerPassiveState(int passiveId)
        {
            if (!_playerPassives.TryGetValue(passiveId, out var state))
            {
                state = new PassiveUpgradeState { PassiveId = passiveId, IsUnlocked = false, Level = 0 };
                _playerPassives[passiveId] = state;
            }
            return state;
        }

        public PassiveUpgradeState GetCompanionPassiveState(int passiveId)
        {
            if (!_companionPassives.TryGetValue(passiveId, out var state))
            {
                state = new PassiveUpgradeState { PassiveId = passiveId, IsUnlocked = false, Level = 0 };
                _companionPassives[passiveId] = state;
            }
            return state;
        }

        public bool IsCompanionUnlockedForPassive(int companionId)
            => _unlockedCompanionsForPassive.Contains(companionId);

        public PlayerPassiveData GetNextLockedPlayerPassive()
        {
            for (int i = 0; i < _orderedPlayerPassives.Count; i++)
            {
                var p = _orderedPlayerPassives[i];
                if (!GetPlayerPassiveState(p.PassiveId).IsUnlocked)
                    return p;
            }
            return null;
        }

        public bool TryUnlockNextPlayerPassive()
        {
            var next = GetNextLockedPlayerPassive();
            if (next == null) return false;

            if (!_currencyManager.TrySpendRebirthPoints(next.UnlockCost))
                return false;

            var state = GetPlayerPassiveState(next.PassiveId);
            state.IsUnlocked = true;
            state.Level = 0;

            ApplyAllPassives();
            BroadcastPassiveEvent(true, next.PassiveId, true, state.Level);
            return true;
        }

        public double GetPlayerPassiveUpgradeCost(PlayerPassiveData data, int currentLevel)
        {
            if (data == null) return 0.0;
            return Math.Ceiling(data.BaseLevelCost * Math.Pow(data.CostGrowth, Math.Max(0, currentLevel)));
        }

        public bool TryUpgradePlayerPassive(int passiveId)
        {
            if (!_dataManager.PlayerPassives.TryGet(passiveId, out var data))
                return false;

            var state = GetPlayerPassiveState(passiveId);
            if (!state.IsUnlocked || state.Level >= data.MaxLevel)
                return false;

            double cost = GetPlayerPassiveUpgradeCost(data, state.Level);
            if (!_currencyManager.TrySpendRebirthPoints(cost))
                return false;

            state.Level++;
            ApplyAllPassives();
            BroadcastPassiveEvent(true, passiveId, true, state.Level);
            return true;
        }

        public CompanionData GetNextLockedCompanionForPassive()
        {
            for (int i = 0; i < _orderedCompanions.Count; i++)
            {
                var c = _orderedCompanions[i];
                if (!IsCompanionUnlockedForPassive(c.Id))
                    return c;
            }
            return null;
        }

        public double GetNextCompanionUnlockCost()
        {
            var next = GetNextLockedCompanionForPassive();
            if (next == null) return 0.0;
            return 10.0 * Math.Max(1, _unlockedCompanionsForPassive.Count);
        }

        public bool TryUnlockNextCompanionForPassive()
        {
            var next = GetNextLockedCompanionForPassive();
            if (next == null) return false;

            double cost = GetNextCompanionUnlockCost();
            if (!_currencyManager.TrySpendRebirthPoints(cost))
                return false;

            _unlockedCompanionsForPassive.Add(next.Id);
            BroadcastPassiveEvent(false, next.Id, true, 0);
            return true;
        }

        /// <summary>
        /// 동료 패시브 목록의 위에서부터 차례대로 해금 가능 여부를 검사함.
        /// </summary>
        public bool CanUnlockCompanionPassive(int companionId, int passiveId)
        {
            if (!IsCompanionUnlockedForPassive(companionId))
                return false;

            var ordered = GetOrderedPassivesForCompanion(companionId);
            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].PassiveId != passiveId) continue;

                var selfState = GetCompanionPassiveState(passiveId);
                if (selfState.IsUnlocked) return false;

                if (i == 0) return true;
                return GetCompanionPassiveState(ordered[i - 1].PassiveId).IsUnlocked;
            }
            return false;
        }

        /// <summary>
        /// 지정한 동료 패시브 노드의 1회 강화(또는 개방) 비용을 반환함.
        /// </summary>
        public double GetCompanionPassiveCost(CompanionPassiveData data)
            => data != null ? data.Cost : 0.0;

        /// <summary>
        /// 지정한 동료의 정렬된 패시브 목록에서 패시브 ID에 해당하는 데이터를 찾음.
        /// </summary>
        private CompanionPassiveData FindCompanionPassiveData(int companionId, int passiveId)
        {
            var ordered = GetOrderedPassivesForCompanion(companionId);
            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i].PassiveId == passiveId)
                    return ordered[i];
            }
            return null;
        }

        /// <summary>
        /// 시트 순서상 현재 차례인 동료 패시브 노드를 1회 완료(개방/강화)하고 능력치를 반영함.
        /// </summary>
        public bool TryUnlockOrUpgradeCompanionPassive(int companionId, int passiveId)
        {
            var data = FindCompanionPassiveData(companionId, passiveId);
            if (data == null || !CanUnlockCompanionPassive(companionId, passiveId))
                return false;

            if (!_currencyManager.TrySpendRebirthPoints(data.Cost))
                return false;

            var state = GetCompanionPassiveState(passiveId);
            state.IsUnlocked = true;
            state.Level = 1;

            ApplyAllPassives();
            BroadcastPassiveEvent(false, passiveId, true, state.Level);
            return true;
        }

        /// <summary>
        /// 해당 동료의 완료된 패시브 노드 수를 반환함.
        /// </summary>
        public int GetCompanionTotalPassiveLevel(int companionId)
        {
            int total = 0;
            var list = GetOrderedPassivesForCompanion(companionId);
            for (int i = 0; i < list.Count; i++)
            {
                if (GetCompanionPassiveState(list[i].PassiveId).IsUnlocked)
                    total++;
            }
            return total;
        }

        public int GetBonusCompanionSlots()
        {
            int bonus = 0;
            for (int i = 0; i < _orderedPlayerPassives.Count; i++)
            {
                var data = _orderedPlayerPassives[i];
                if (data.PassiveType != PlayerPassiveType.CompanionSlot) continue;

                var state = GetPlayerPassiveState(data.PassiveId);
                if (state.IsUnlocked)
                    bonus += (int)Math.Round(state.Level * data.ValuePerLevel);
            }
            return bonus;
        }

        public double GetPlayerFlatDamageBonus()
        {
            double bonus = 0.0;
            for (int i = 0; i < _orderedPlayerPassives.Count; i++)
            {
                var data = _orderedPlayerPassives[i];
                if (data.PassiveType != PlayerPassiveType.FlatDamage) continue;

                var state = GetPlayerPassiveState(data.PassiveId);
                if (state.IsUnlocked)
                    bonus += state.Level * data.ValuePerLevel;
            }
            return bonus;
        }

        /// <summary>
        /// 완료된 공격 피해량 패시브의 최종 목표 배율을 추가 피해 비율로 변환해 반환함.
        /// </summary>
        public double GetCompanionDamageBonusRatio(int companionId)
        {
            double targetMult = GetLastCompletedPassiveValue(companionId, CompanionPassiveType.Damage, 1.0);
            return Math.Max(0.0, targetMult - 1.0);
        }

        /// <summary>
        /// 완료된 공격 속도 패시브의 최종 목표 배율을 추가 공속 비율로 변환해 반환함.
        /// </summary>
        public double GetCompanionAttackSpeedBonusRatio(int companionId)
        {
            double targetMult = GetLastCompletedPassiveValue(companionId, CompanionPassiveType.AttackSpeed, 1.0);
            return Math.Max(0.0, targetMult - 1.0);
        }

        /// <summary>
        /// 지정한 동료의 완료된 1차 고유(Unique) 패시브 최종 목표 수치를 반환함.
        /// </summary>
        public double GetCompanionUniquePassiveBonus(int companionId)
            => GetLastCompletedPassiveValue(companionId, CompanionPassiveType.Unique, 0.0);

        /// <summary>
        /// 지정한 동료의 완료된 2차 고유(Unique2) 패시브 최종 목표 수치를 반환함.
        /// </summary>
        public double GetCompanionUnique2PassiveBonus(int companionId)
            => GetLastCompletedPassiveValue(companionId, CompanionPassiveType.Unique2, 0.0);

        public void ApplyAllPassives()
        {
            _upgradeManager?.SetBonusCompanionSlots(GetBonusCompanionSlots());

            if (_formationManager == null) return;
            double flatBonus = GetPlayerFlatDamageBonus();
            var active = _formationManager.ActiveCompanions;
            for (int i = 0; i < active.Count; i++)
            {
                var actor = active[i];
                if (actor == null || actor.Data == null) continue;

                actor.PlayerFlatDamageBonus = flatBonus;
                actor.CompanionDamageBonusRatio = GetCompanionDamageBonusRatio(actor.Data.Id);
                actor.AttackSpeedBonusRatio = GetCompanionAttackSpeedBonusRatio(actor.Data.Id);
                actor.UniquePassiveBonus = GetCompanionUniquePassiveBonus(actor.Data.Id);
                actor.Unique2PassiveBonus = GetCompanionUnique2PassiveBonus(actor.Data.Id);
            }
        }

        /// <summary>
        /// 시트 순서상 완료된 지정 타입 패시브 중 가장 마지막 노드의 목표 수치를 반환함.
        /// </summary>
        private double GetLastCompletedPassiveValue(int companionId, CompanionPassiveType type, double defaultValue)
        {
            double result = defaultValue;
            var list = GetOrderedPassivesForCompanion(companionId);
            for (int i = 0; i < list.Count; i++)
            {
                var data = list[i];
                if (data.PassiveType != type) continue;

                var state = GetCompanionPassiveState(data.PassiveId);
                if (state.IsUnlocked)
                    result = data.EffectValue;
            }
            return result;
        }

        private void BuildOrderedCaches()
        {
            _orderedPlayerPassives.Clear();
            foreach (var p in _dataManager.PlayerPassives.Values)
                _orderedPlayerPassives.Add(p);
            _orderedPlayerPassives.Sort((a, b) => a.PassiveId.CompareTo(b.PassiveId));

            _orderedCompanions.Clear();
            foreach (var c in _dataManager.Companions.Values)
                _orderedCompanions.Add(c);
            _orderedCompanions.Sort((a, b) => a.Id.CompareTo(b.Id));
        }

        /// <summary>
        /// 기본 영웅 ID를 초기 패시브 해금 동료 목록에 등록함.
        /// </summary>
        private void InitializeDefaultStates(int defaultCompanionId)
        {
            if (_dataManager.Companions.TryGet(defaultCompanionId, out var defaultComp))
                _unlockedCompanionsForPassive.Add(defaultComp.Id);
        }

        private void OnCompanionRecruited(CompanionRecruitedEvent evt) => ApplyAllPassives();

        private void BroadcastPassiveEvent(bool isPlayer, int passiveId, bool unlocked, int level)
        {
            var evt = EventPool<PassiveUpgradedEvent>.GetEvent();
            evt.IsPlayerPassive = isPlayer;
            evt.PassiveId = passiveId;
            evt.IsUnlocked = unlocked;
            evt.NewLevel = level;
            EventManager.Broadcast(evt);
            EventPool<PassiveUpgradedEvent>.ReturnEvent(evt);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _events.Dispose();
        }
    }
}
