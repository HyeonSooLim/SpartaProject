namespace SpartaGame.Combat
{
    /// <summary>
    /// 용병 전사 전용 공격 전략: 고유 패시브(회전 베기) 수치만큼 광역 폭발 반경을 확대함.
    /// </summary>
    public sealed class WarriorAttackStrategy : ICompanionAttackStrategy
    {
        private static readonly int SlashHash = UnityEngine.Animator.StringToHash("Slash");

        /// <summary>
        /// 확대된 회전 베기 반경 내 모든 생존 몬스터에게 광역 피해를 적용함.
        /// </summary>
        public void Execute(in CompanionAttackContext ctx)
        {
            float effectiveAoe = ctx.Data.AoeRadius * (1f + (float)ctx.UniqueBonus);
            CompanionAttackHelper.ExecuteAoe(ctx, ctx.Primary.transform.position, ctx.PrimaryDamage, effectiveAoe);
            ctx.Animator.SetTrigger(SlashHash);
        }

        /// <summary>
        /// 단일 대상 기대 DPS 배율을 반환함.
        /// </summary>
        public double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus) => 1.0;
    }
}
