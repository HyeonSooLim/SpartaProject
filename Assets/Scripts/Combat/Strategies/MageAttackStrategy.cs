using System;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 화염 마법사 전용 공격 전략: 고유 패시브(대폭발) 수치만큼 폭발 반경과 피해를 동시에 증가시킴.
    /// </summary>
    public sealed class MageAttackStrategy : ICompanionAttackStrategy
    {
        private static readonly int SlashHash = UnityEngine.Animator.StringToHash("Slash");

        /// <summary>
        /// 확대된 화염구 폭발 반경과 증가된 피해량으로 광역 공격을 수행함.
        /// </summary>
        public void Execute(in CompanionAttackContext ctx)
        {
            float effectiveAoe = ctx.Data.AoeRadius * (1f + (float)ctx.UniqueBonus);
            double effectiveDamage = ctx.PrimaryDamage * (1.0 + ctx.UniqueBonus);
            CompanionAttackHelper.ExecuteAoe(ctx, ctx.Primary.transform.position, effectiveDamage, effectiveAoe);
            ctx.Animator.SetTrigger(SlashHash);
        }

        /// <summary>
        /// 대폭발 고유 패시브로 증가한 피해 배율을 기대 DPS에 반영함.
        /// </summary>
        public double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus)
            => 1.0 + Math.Max(0.0, uniqueBonus);
    }
}
