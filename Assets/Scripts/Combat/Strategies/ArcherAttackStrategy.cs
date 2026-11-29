using System;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 숲의 궁수 전용 공격 전략: 고유 패시브(멀티 샷) 보너스만큼 추가 대상에게 사거리 판정을 적용해 사격함.
    /// </summary>
    public sealed class ArcherAttackStrategy : ICompanionAttackStrategy
    {
        private static readonly int ShotHash = UnityEngine.Animator.StringToHash("Shot");

        /// <summary>
        /// 주 대상 타격 후 멀티 샷 보너스 수만큼 가장 가까운 추가 몬스터들을 사격함.
        /// </summary>
        public void Execute(in CompanionAttackContext ctx)
        {
            ctx.BroadcastAttack?.Invoke(ctx.Primary.transform.position, 0f);
            ctx.Primary.TakeDamage(ctx.PrimaryDamage);
            ctx.Animator.SetTrigger(ShotHash);

            int extraCount = (int)Math.Floor(ctx.UniqueBonus);
            if (extraCount <= 0 || ctx.AllMonsters == null || ctx.TargetBuffer == null)
                return;

            ctx.TargetBuffer.Clear();
            for (int i = 0; i < ctx.AllMonsters.Count; i++)
            {
                var m = ctx.AllMonsters[i];
                if (m == null || !m.IsAlive || m == ctx.Primary) continue;
                ctx.TargetBuffer.Add(m);
            }

            if (ctx.TargetBuffer.Count == 0) return;
            CompanionAttackHelper.SortBySqrDistance(ctx.TargetBuffer, ctx.MyPosition);

            float maxRangeSqr = ctx.Data.AttackRange * ctx.Data.AttackRange;
            int fireCount = Math.Min(extraCount, ctx.TargetBuffer.Count);
            for (int i = 0; i < fireCount; i++)
            {
                var extra = ctx.TargetBuffer[i];
                if (extra == null || !extra.IsAlive) continue;

                bool extraInRange = (extra.transform.position - ctx.MyPosition).sqrMagnitude <= maxRangeSqr;
                double extraDamage = extraInRange ? ctx.BaseDamage : ctx.BaseDamage * ctx.OutOfRangeMultiplier;
                ctx.BroadcastAttack?.Invoke(extra.transform.position, 0f);
                extra.TakeDamage(extraDamage);
            }
        }

        /// <summary>
        /// 단일 대상 기대 DPS 배율을 반환함.
        /// </summary>
        public double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus) => 1.0;
    }
}
