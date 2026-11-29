using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 3x3 진형 그리드에 배치되어 몬스터를 자동 공격하는 동료(또는 용사) 액터.
    /// 역할별 공격 로직은 ICompanionAttackStrategy에 위임하고 EventBus로 CompanionAttackedEvent를 발행함.
    /// </summary>
    public sealed class CompanionActor : MonoBehaviour, ITickable
    {
        [SerializeField] private Animator animator;

        private Func<IReadOnlyList<MonsterActor>> _getAliveMonsters;
        private GameBalanceConfigSO _balanceConfig;
        private float _cooldownTimer;
        private Vector3 _baseScale = Vector3.one;
        private float _attackPunchTimer;
        private readonly List<MonsterActor> _targetBuffer = new(16);
        private ICompanionAttackStrategy _attackStrategy;
        private Action<Vector3, float> _cachedBroadcastAttack;

        public CompanionData Data { get; private set; }
        public int Level { get; private set; } = 1;
        public int UpgradeTier { get; private set; }
        public int UpgradeExp { get; private set; }
        public int GridRow { get; private set; }
        public int GridCol { get; private set; }

        public float CooldownProgress
        {
            get
            {
                if (Data == null) return 0f;
                float minCd = _balanceConfig != null ? _balanceConfig.minAttackCooldown : 0.15f;
                float totalCd = DamageCalculator.CalculateCooldown(Data, AttackSpeedBonusRatio, minCd);
                return totalCd > 0f ? Mathf.Clamp01(1f - (_cooldownTimer / totalCd)) : 1f;
            }
        }

        public double CompanionDamageBonusRatio { get; set; }
        public double AttackSpeedBonusRatio { get; set; }
        public double PlayerFlatDamageBonus { get; set; }

        /// <summary>
        /// 동료별 1차 고유(Unique) 패시브 보너스 수치.
        /// </summary>
        public double UniquePassiveBonus { get; set; }

        /// <summary>
        /// 동료별 2차 고유(Unique2) 패시브 보너스 수치.
        /// </summary>
        public double Unique2PassiveBonus { get; set; }

        private void Awake()
        {
            _baseScale = transform.localScale;
            _cachedBroadcastAttack = BroadcastAttackEvent;
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        /// <summary>
        /// 동료 데이터, 진형 좌표, 공격 전략 및 밸런스 설정으로 액터를 초기화함.
        /// </summary>
        public void Initialize(
            CompanionData data,
            int level,
            int gridRow,
            int gridCol,
            GameBalanceConfigSO balanceConfig,
            Func<IReadOnlyList<MonsterActor>> getAliveMonsters)
        {
            Data = data;
            Level = Math.Max(1, level);
            UpgradeTier = 0;
            UpgradeExp = 0;
            GridRow = gridRow;
            GridCol = gridCol;
            _balanceConfig = balanceConfig;
            _getAliveMonsters = getAliveMonsters;
            _attackStrategy = data != null ? CompanionAttackStrategyFactory.Get(data.Role) : null;
            _cachedBroadcastAttack ??= BroadcastAttackEvent;
            _cooldownTimer = 0.25f;
        }

        public void SetLevel(int newLevel) => Level = Math.Max(1, newLevel);

        public void SetUpgradeProgress(int newLevel, int newTier, int newExp)
        {
            Level = Math.Max(1, newLevel);
            UpgradeTier = Math.Max(0, newTier);
            UpgradeExp = Math.Max(0, newExp);
        }

        public void SetGridPosition(int row, int col, Vector3 worldPos)
        {
            GridRow = row;
            GridCol = col;
            transform.position = worldPos;
        }

        /// <summary>
        /// 현재 스탯과 고유 패시브 배율이 반영된 초당 기대 피해량(DPS)을 반환함.
        /// </summary>
        public double GetCurrentDps()
        {
            float minCd = _balanceConfig != null ? _balanceConfig.minAttackCooldown : 0.15f;
            return DamageCalculator.CalculateDps(
                Data,
                Level,
                CompanionDamageBonusRatio,
                PlayerFlatDamageBonus,
                AttackSpeedBonusRatio,
                minCd,
                UpgradeTier,
                UniquePassiveBonus,
                Unique2PassiveBonus);
        }

        public void OnTick(float deltaTime)
        {
            if (Data == null || _getAliveMonsters == null) return;

            if (_attackPunchTimer > 0f)
            {
                _attackPunchTimer -= deltaTime;
                float t = Mathf.Clamp01(_attackPunchTimer / 0.12f);
                transform.localScale = _baseScale * (1f + 0.12f * t);
            }
            else if (transform.localScale != _baseScale)
            {
                transform.localScale = _baseScale;
            }

            _cooldownTimer -= deltaTime;
            if (_cooldownTimer > 0f) return;

            var monsters = _getAliveMonsters();
            if (monsters == null || monsters.Count == 0) return;

            MonsterActor primary = FindNearestTarget(monsters, out bool isInRange);
            if (primary == null) return;

            PerformAttack(primary, isInRange, monsters);

            float minCd = _balanceConfig != null ? _balanceConfig.minAttackCooldown : 0.15f;
            _cooldownTimer = DamageCalculator.CalculateCooldown(Data, AttackSpeedBonusRatio, minCd);
        }

        /// <summary>
        /// 가장 가까운 생존 몬스터를 탐색하고 사거리 내 포함 여부를 반환함.
        /// </summary>
        private MonsterActor FindNearestTarget(IReadOnlyList<MonsterActor> monsters, out bool isInRange)
        {
            MonsterActor nearest = null;
            float bestSqrDist = float.MaxValue;
            Vector3 myPos = transform.position;

            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m == null || !m.IsAlive) continue;

                float sqrDist = (m.transform.position - myPos).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    nearest = m;
                }
            }

            isInRange = nearest != null && bestSqrDist <= Data.AttackRange * Data.AttackRange;
            return nearest;
        }

        /// <summary>
        /// 사거리 페널티를 반영한 공격 컨텍스트를 구성해 주입된 역할 공격 전략에 실행을 위임함.
        /// </summary>
        private void PerformAttack(MonsterActor primary, bool isInRange, IReadOnlyList<MonsterActor> allMonsters)
        {
            double baseDamage = DamageCalculator.CalculateDamage(
                Data,
                Level,
                CompanionDamageBonusRatio,
                PlayerFlatDamageBonus,
                UpgradeTier);
            float outOfRangeMult = _balanceConfig != null ? _balanceConfig.outOfRangeDamageMultiplier : 0.5f;
            int basePierce = _balanceConfig != null ? _balanceConfig.basePierceTargetCount : 2;
            double primaryDamage = isInRange ? baseDamage : baseDamage * outOfRangeMult;

            _attackPunchTimer = 0.12f;

            var strategy = _attackStrategy ?? CompanionAttackStrategyFactory.Get(Data.Role);
            var ctx = new CompanionAttackContext(
                Data,
                primary,
                allMonsters,
                _targetBuffer,
                transform.position,
                baseDamage,
                primaryDamage,
                outOfRangeMult,
                basePierce,
                Math.Max(0.0, UniquePassiveBonus),
                Math.Max(0.0, Unique2PassiveBonus),
                _cachedBroadcastAttack ?? BroadcastAttackEvent,
                animator);
            strategy.Execute(in ctx);

        }

        /// <summary>
        /// 동료 공격 연출 및 이펙트 재생을 위한 이벤트를 발행함.
        /// </summary>
        private void BroadcastAttackEvent(Vector3 targetPos, float aoeRadius)
        {
            var evt = EventPool<CompanionAttackedEvent>.GetEvent();
            evt.CompanionId = Data.Id;
            evt.AttackType = Data.AttackType;
            evt.StartPosition = transform.position;
            evt.TargetPosition = targetPos;
            evt.EffectAddress = Data.EffectAddress;
            evt.AoeRadius = aoeRadius;
            EventManager.Broadcast(evt);
            EventPool<CompanionAttackedEvent>.ReturnEvent(evt);
        }
    }
}
