using System;
using System.Collections.Generic;
using SpartaGame.Data;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 동료 공격 전략 실행에 필요한 전투 상태와 버퍼를 무할당(GC 0)으로 전달하는 컨텍스트.
    /// </summary>
    public readonly struct CompanionAttackContext
    {
        public readonly CompanionData Data;
        public readonly MonsterActor Primary;
        public readonly IReadOnlyList<MonsterActor> AllMonsters;
        public readonly List<MonsterActor> TargetBuffer;
        public readonly Vector3 MyPosition;
        public readonly double BaseDamage;
        public readonly double PrimaryDamage;
        public readonly float OutOfRangeMultiplier;
        public readonly int BasePierceCount;
        public readonly double UniqueBonus;
        public readonly double Unique2Bonus;
        public readonly Action<Vector3, float> BroadcastAttack;
        public readonly Animator Animator;

        public CompanionAttackContext(
            CompanionData data,
            MonsterActor primary,
            IReadOnlyList<MonsterActor> allMonsters,
            List<MonsterActor> targetBuffer,
            Vector3 myPosition,
            double baseDamage,
            double primaryDamage,
            float outOfRangeMultiplier,
            int basePierceCount,
            double uniqueBonus,
            double unique2Bonus,
            Action<Vector3, float> broadcastAttack,
            Animator animator)
        {
            Data = data;
            Primary = primary;
            AllMonsters = allMonsters;
            TargetBuffer = targetBuffer;
            MyPosition = myPosition;
            BaseDamage = baseDamage;
            PrimaryDamage = primaryDamage;
            OutOfRangeMultiplier = outOfRangeMultiplier;
            BasePierceCount = basePierceCount;
            UniqueBonus = uniqueBonus;
            Unique2Bonus = unique2Bonus;
            BroadcastAttack = broadcastAttack;
            Animator = animator;
        }
    }

    /// <summary>
    /// 동료 역할별 공격 방식 및 고유 패시브 효과를 캡슐화하는 전략 인터페이스.
    /// </summary>
    public interface ICompanionAttackStrategy
    {
        /// <summary>
        /// 주어진 공격 컨텍스트를 바탕으로 실제 타격과 공격 이벤트 발행을 수행함.
        /// </summary>
        void Execute(in CompanionAttackContext ctx);

        /// <summary>
        /// 고유 패시브 수치를 반영한 기대 DPS 배율을 반환함.
        /// </summary>
        double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus);
    }
}
