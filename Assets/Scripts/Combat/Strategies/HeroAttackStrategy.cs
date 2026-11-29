using System;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 초보 용사 전용 공격 전략: 고유 패시브(용사의 일격) 수치에 따른 확률·확정 추가 피해를 적용함.
    /// </summary>
    public sealed class HeroAttackStrategy : ICompanionAttackStrategy
    {
        private static readonly int SlashHash = Animator.StringToHash("Slash");

        /// <summary>
        /// 용사의 일격 추가 타격을 반영해 주 대상에게 단일 공격을 수행함.
        /// </summary>
        public void Execute(in CompanionAttackContext ctx)
        {
            double damage = ctx.PrimaryDamage;
            if (ctx.UniqueBonus > 0.0)
            {
                int guaranteed = (int)Math.Floor(ctx.UniqueBonus);
                double rem = ctx.UniqueBonus - guaranteed;
                int extraHits = guaranteed + (UnityEngine.Random.value < rem ? 1 : 0);
                damage *= 1.0 + extraHits;
            }

            ctx.BroadcastAttack?.Invoke(ctx.Primary.transform.position, 0f);
            ctx.Primary.TakeDamage(damage);
            ctx.Animator.SetTrigger(SlashHash);
        }

        /// <summary>
        /// 용사의 일격 평균 추가 피해 배율을 반환함.
        /// </summary>
        public double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus)
            => 1.0 + Math.Max(0.0, uniqueBonus);
    }
}
