using SpartaGame.Data;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 별도 전략이 등록되지 않은 역할에 대해 AttackType 기준 기본 단일/광역 공격을 수행하는 폴백 전략.
    /// </summary>
    public sealed class DefaultAttackStrategy : ICompanionAttackStrategy
    {
        /// <summary>
        /// 데이터에 지정된 AttackType과 AoeRadius에 따라 기본 공격을 수행함.
        /// </summary>
        public void Execute(in CompanionAttackContext ctx)
        {
            if ((ctx.Data.AttackType == AttackType.AoE || ctx.Data.AttackType == AttackType.Pierce) && ctx.Data.AoeRadius > 0f)
            {
                CompanionAttackHelper.ExecuteAoe(ctx, ctx.Primary.transform.position, ctx.PrimaryDamage, ctx.Data.AoeRadius);
                return;
            }

            ctx.BroadcastAttack?.Invoke(ctx.Primary.transform.position, 0f);
            ctx.Primary.TakeDamage(ctx.PrimaryDamage);
        }

        /// <summary>
        /// 기본 기대 DPS 배율(1.0)을 반환함.
        /// </summary>
        public double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus) => 1.0;
    }
}
