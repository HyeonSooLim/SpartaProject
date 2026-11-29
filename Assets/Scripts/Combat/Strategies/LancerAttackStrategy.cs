using System;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 창술사 전용 공격 전략: 고유 패시브(관통 창술) 보너스만큼 공격 방향 직선 관통 대상 수를 확장함.
    /// </summary>
    public sealed class LancerAttackStrategy : ICompanionAttackStrategy
    {
        private static readonly int SlashHash = Animator.StringToHash("Slash");

        /// <summary>
        /// 공격 방향 직선 범위 내 몬스터들을 거리순으로 최대 관통 대상 수까지 타격함.
        /// </summary>
        public void Execute(in CompanionAttackContext ctx)
        {
            Vector3 targetPos = ctx.Primary.transform.position;
            int maxTargets = Math.Max(1, ctx.BasePierceCount + (int)Math.Floor(ctx.UniqueBonus));

            Vector3 toPrimary = targetPos - ctx.MyPosition;
            float primaryDist = toPrimary.magnitude;
            Vector3 dir = primaryDist > 0.0001f ? toPrimary / primaryDist : Vector3.right;
            float halfWidth = Mathf.Max(0.5f, ctx.Data.AoeRadius);
            float halfWidthSqr = halfWidth * halfWidth;

            ctx.TargetBuffer.Clear();
            ctx.TargetBuffer.Add(ctx.Primary);
            if (ctx.AllMonsters != null)
            {
                for (int i = 0; i < ctx.AllMonsters.Count; i++)
                {
                    var m = ctx.AllMonsters[i];
                    if (m == null || !m.IsAlive || m == ctx.Primary) continue;

                    Vector3 toM = m.transform.position - ctx.MyPosition;
                    float proj = Vector3.Dot(toM, dir);
                    if (proj < 0f) continue;

                    Vector3 perp = toM - dir * proj;
                    if (perp.sqrMagnitude <= halfWidthSqr)
                        ctx.TargetBuffer.Add(m);
                }
            }

            CompanionAttackHelper.SortBySqrDistance(ctx.TargetBuffer, ctx.MyPosition);
            ctx.BroadcastAttack?.Invoke(targetPos, ctx.Data.AoeRadius);

            int hitCount = Math.Min(maxTargets, ctx.TargetBuffer.Count);
            for (int i = 0; i < hitCount; i++)
            {
                var target = ctx.TargetBuffer[i];
                if (target != null && target.IsAlive)
                    target.TakeDamage(ctx.PrimaryDamage);
            }
            ctx.Animator.SetTrigger(SlashHash);
        }

        /// <summary>
        /// 단일 대상 기대 DPS 배율을 반환함.
        /// </summary>
        public double GetExpectedDpsMultiplier(double uniqueBonus, double unique2Bonus) => 1.0;
    }
}
