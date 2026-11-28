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
    /// 이펙트를 직접 생성하지 않고 EventBus로 CompanionAttackedEvent를 발행함.
    /// </summary>
    public sealed class CompanionActor : MonoBehaviour, ITickable
    {
        [SerializeField] private Animator animator;

        private Func<IReadOnlyList<MonsterActor>> _getAliveMonsters;
        private GameBalanceConfigSO _balanceConfig;
        private float _cooldownTimer;
        private Vector3 _baseScale = Vector3.one;
        private float _attackPunchTimer;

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

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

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

        public double GetCurrentDps()
        {
            float minCd = _balanceConfig != null ? _balanceConfig.minAttackCooldown : 0.15f;
            return DamageCalculator.CalculateDps(Data, Level, CompanionDamageBonusRatio, PlayerFlatDamageBonus, AttackSpeedBonusRatio, minCd, UpgradeTier);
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

            MonsterActor primary = FindNearestTarget(monsters);
            if (primary == null) return;

            PerformAttack(primary, monsters);

            float minCd = _balanceConfig != null ? _balanceConfig.minAttackCooldown : 0.15f;
            _cooldownTimer = DamageCalculator.CalculateCooldown(Data, AttackSpeedBonusRatio, minCd);
        }

        private MonsterActor FindNearestTarget(IReadOnlyList<MonsterActor> monsters)
        {
            MonsterActor nearest = null;
            float bestSqrDist = float.MaxValue;
            float maxRangeSqr = Data.AttackRange * Data.AttackRange;
            Vector3 myPos = transform.position;

            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m == null || !m.IsAlive) continue;

                float sqrDist = (m.transform.position - myPos).sqrMagnitude;
                if (sqrDist <= maxRangeSqr && sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    nearest = m;
                }
            }

            if (nearest == null)
            {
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
            }

            return nearest;
        }

        private void PerformAttack(MonsterActor primary, IReadOnlyList<MonsterActor> allMonsters)
        {
            double damage = DamageCalculator.CalculateDamage(Data, Level, CompanionDamageBonusRatio, PlayerFlatDamageBonus, UpgradeTier);
            Vector3 targetPos = primary.transform.position;

            _attackPunchTimer = 0.12f;
            BroadcastAttackEvent(targetPos);

            if ((Data.AttackType == AttackType.AoE || Data.AttackType == AttackType.Pierce) && Data.AoeRadius > 0f)
            {
                float aoeSqr = Data.AoeRadius * Data.AoeRadius;
                var targets = new List<MonsterActor>();
                for (int i = 0; i < allMonsters.Count; i++)
                {
                    var m = allMonsters[i];
                    if (m == null || !m.IsAlive) continue;
                    if ((m.transform.position - targetPos).sqrMagnitude <= aoeSqr)
                        targets.Add(m);
                }

                for (int i = 0; i < targets.Count; i++)
                    targets[i].TakeDamage(damage);
            }
            else
            {
                primary.TakeDamage(damage);
            }
        }

        private void BroadcastAttackEvent(Vector3 targetPos)
        {
            var evt = EventPool<CompanionAttackedEvent>.GetEvent();
            evt.CompanionId = Data.Id;
            evt.AttackType = Data.AttackType;
            evt.StartPosition = transform.position;
            evt.TargetPosition = targetPos;
            evt.EffectAddress = Data.EffectAddress;
            evt.AoeRadius = Data.AoeRadius;
            EventManager.Broadcast(evt);
            EventPool<CompanionAttackedEvent>.ReturnEvent(evt);
        }
    }
}
