using System;
using System.Collections.Generic;
using GameArch.Core;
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
        private const float AttackFailsafeTimeout = 1.5f;
        private const string DefaultAttackSoundKey = "SFX_Attack_Default";

        // 사용 중인 픽셀판타지 애니메이션 스테이트 초기화 용도
        private static readonly int s_IdleHash = Animator.StringToHash("Idle");
        private static readonly int s_ActionHash = Animator.StringToHash("Action");

        [SerializeField] private Animator animator;

        private Func<IReadOnlyList<MonsterActor>> _getAliveMonsters;
        private GameBalanceConfigSO _balanceConfig;
        private float _cooldownTimer;
        private readonly List<MonsterActor> _targetBuffer = new(16);
        private ICompanionAttackStrategy _attackStrategy;
        private Action<Vector3, float> _cachedBroadcastAttack;

        // 애니메이션 관련 변수
        private int _attackTriggerHash;
        private bool _hasAttackTrigger;
        private bool _hasIdleParam;
        private bool _hasActionParam;
        private bool _isOnAttack;
        private float _attackFailsafeTimer;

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
            _cachedBroadcastAttack = BroadcastAttackEvent;
            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            CacheAnimatorParameters();
        }

        /// <summary>
        /// 풀 반납 등으로 비활성화될 때 진행 중인 공격 잠금과 트리거를 초기화함.
        /// </summary>
        private void OnDisable()
        {
            _isOnAttack = false;
            _attackFailsafeTimer = 0f;
            if (animator != null && _hasAttackTrigger)
                animator.ResetTrigger(_attackTriggerHash);
        }

        /// <summary>
        /// 동료 데이터, 진형 좌표, 공격 전략, 애니메이션 트리거 해시 및 대기 상태를 초기화함.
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

            _isOnAttack = false;
            _attackFailsafeTimer = 0f;
            _hasAttackTrigger = data != null && !string.IsNullOrEmpty(data.AttackAnimationTrigger);
            _attackTriggerHash = _hasAttackTrigger ? Animator.StringToHash(data.AttackAnimationTrigger) : 0;

            ResetAnimatorToIdle();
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

        /// <summary>
        /// 매 틱 쿨타임을 갱신하고 타겟이 존재할 때만 공격 애니메이션을 트리거하거나 폴백 공격을 수행함.
        /// </summary>
        public void OnTick(float deltaTime)
        {
            if (Data == null || _getAliveMonsters == null) return;

            if (_isOnAttack)
            {
                _attackFailsafeTimer -= deltaTime;
                if (_attackFailsafeTimer <= 0f)
                    _isOnAttack = false;
                else
                    return;
            }

            _cooldownTimer -= deltaTime;
            if (_cooldownTimer > 0f) return;

            var monsters = _getAliveMonsters();
            if (monsters == null || monsters.Count == 0) return;

            MonsterActor primary = FindNearestTarget(monsters, out bool isInRange);
            if (primary == null) return;

            if (animator != null && _hasAttackTrigger)
            {
                _isOnAttack = true;
                _attackFailsafeTimer = AttackFailsafeTimeout;
                PlayAttackAnimation();
                return;
            }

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
                _cachedBroadcastAttack ?? BroadcastAttackEvent);
            strategy.Execute(in ctx);
        }

        /// <summary>
        /// 동료 공격 연출 및 이펙트 재생을 위한 이벤트를 발행함.
        /// </summary>
        private void BroadcastAttackEvent(Vector3 targetPos, float aoeRadius)
        {
            var evt = EventPool<CompanionAttackedEvent>.GetEvent();
            evt.CompanionId = Data.Id;
            evt.Role = Data.Role;
            evt.AttackType = Data.AttackType;
            evt.StartPosition = transform.position;
            evt.TargetPosition = targetPos;
            evt.EffectAddress = Data.EffectAddress;
            evt.AttackSoundKey = string.IsNullOrEmpty(Data.AttackSoundKey)
                ? DefaultAttackSoundKey
                : Data.AttackSoundKey;
            evt.AoeRadius = aoeRadius;
            EventManager.Broadcast(evt);
            EventPool<CompanionAttackedEvent>.ReturnEvent(evt);
        }

        #region Animation

        /// <summary>
        /// 애니메이터에 Idle 및 Action 파라미터가 존재하는지 확인해 캐싱함.
        /// </summary>
        private void CacheAnimatorParameters()
        {
            _hasIdleParam = false;
            _hasActionParam = false;
            if (animator == null) return;

            var parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                int nameHash = parameters[i].nameHash;
                if (nameHash == s_IdleHash) _hasIdleParam = true;
                else if (nameHash == s_ActionHash) _hasActionParam = true;
            }
        }

        /// <summary>
        /// 풀에서 재사용될 때 애니메이터 상태를 기본 대기(Idle) 상태로 복원함.
        /// </summary>
        private void ResetAnimatorToIdle()
        {
            if (animator == null) return;

            animator.speed = 1f;
            animator.Rebind();
            animator.Update(0f);

            if (_hasActionParam) animator.SetBool(s_ActionHash, false);
            if (_hasIdleParam) animator.SetBool(s_IdleHash, true);
        }

        /// <summary>
        /// 공격 속도 보너스에 맞춰 애니메이션 재생 속도를 동기화하고 공격 트리거를 발동함.
        /// </summary>
        private void PlayAttackAnimation()
        {
            if (animator == null || !_hasAttackTrigger) return;

            if (_hasIdleParam) animator.SetBool(s_IdleHash, true);
            animator.speed = Mathf.Max(1f, (float)(1.0 + Math.Max(0.0, AttackSpeedBonusRatio)));
            animator.ResetTrigger(_attackTriggerHash);
            animator.SetTrigger(_attackTriggerHash);
        }

        /// <summary>
        /// 공격 애니메이션 타격 프레임 이벤트에서 호출되어 실제 타격과 쿨타임 초기화를 수행함.
        /// </summary>
        public void OnAttackEvent()
        {
            _isOnAttack = false;
            _attackFailsafeTimer = 0f;

            if (Data == null || _getAliveMonsters == null)
                return;

            var monsters = _getAliveMonsters();
            if (monsters == null || monsters.Count == 0)
                return;

            MonsterActor primary = FindNearestTarget(monsters, out bool isInRange);
            if (primary == null)
                return;

            PerformAttack(primary, isInRange, monsters);

            float minCd = _balanceConfig != null ? _balanceConfig.minAttackCooldown : 0.15f;
            _cooldownTimer = DamageCalculator.CalculateCooldown(Data, AttackSpeedBonusRatio, minCd);
        }

        #endregion
    }
}
