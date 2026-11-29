using System.Collections.Generic;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 동료 공격 전략들이 공통으로 사용하는 광역 타격 및 거리 정렬 유틸리티(GC 미발생).
    /// </summary>
    public static class CompanionAttackHelper
    {
        /// <summary>
        /// 지정 좌표 반경 내 모든 생존 몬스터에게 광역 피해를 적용하고 공격 이벤트를 발행함.
        /// </summary>
        public static void ExecuteAoe(in CompanionAttackContext ctx, Vector3 targetPos, double damage, float effectiveAoe)
        {
            ctx.BroadcastAttack?.Invoke(targetPos, effectiveAoe);

            if (effectiveAoe <= 0f || ctx.AllMonsters == null || ctx.TargetBuffer == null)
                return;

            ctx.TargetBuffer.Clear();
            float aoeSqr = effectiveAoe * effectiveAoe;
            for (int i = 0; i < ctx.AllMonsters.Count; i++)
            {
                var m = ctx.AllMonsters[i];
                if (m == null || !m.IsAlive) continue;
                if ((m.transform.position - targetPos).sqrMagnitude <= aoeSqr)
                    ctx.TargetBuffer.Add(m);
            }

            for (int i = 0; i < ctx.TargetBuffer.Count; i++)
            {
                var target = ctx.TargetBuffer[i];
                if (target != null && target.IsAlive)
                    target.TakeDamage(damage);
            }
        }

        /// <summary>
        /// 재사용 버퍼에 수집된 몬스터를 기준 좌표로부터의 거리 오름차순으로 정렬함.
        /// </summary>
        public static void SortBySqrDistance(List<MonsterActor> buffer, Vector3 origin)
        {
            if (buffer == null) return;

            for (int i = 1; i < buffer.Count; i++)
            {
                var key = buffer[i];
                float keyDist = (key.transform.position - origin).sqrMagnitude;
                int j = i - 1;
                while (j >= 0 && (buffer[j].transform.position - origin).sqrMagnitude > keyDist)
                {
                    buffer[j + 1] = buffer[j];
                    j--;
                }
                buffer[j + 1] = key;
            }
        }
    }
}
