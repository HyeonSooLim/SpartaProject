using System;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// EventBus의 전투 이벤트를 구독하여 GameObjectPool로 풀링된 이펙트를 재생하는 컨트롤러.
    /// 전투 로직(CompanionActor/MonsterActor)과 시각·사운드·컷씬 연출을 분리함.
    /// </summary>
    public sealed class CombatVfxController : IDisposable
    {
        private readonly GameObjectPool _objectPool;
        private bool _disposed;

        public CombatVfxController(GameObjectPool objectPool)
        {
            _objectPool = objectPool ?? throw new ArgumentNullException(nameof(objectPool));
            EventManager.AddListener<CompanionAttackedEvent>(OnCompanionAttacked);
            EventManager.AddListener<MonsterDamagedEvent>(OnMonsterDamaged);
            EventManager.AddListener<MonsterDefeatedEvent>(OnMonsterDefeated);
        }

        private void OnCompanionAttacked(CompanionAttackedEvent evt)
        {
            if (_disposed || evt == null || string.IsNullOrEmpty(evt.EffectAddress))
                return;

            bool isProjectile = evt.AttackType == AttackType.Projectile;
            Vector3 spawnPos = isProjectile ? evt.StartPosition : evt.TargetPosition;

            var effectActor = _objectPool.Rent<AttackEffectActor>(evt.EffectAddress, spawnPos, Quaternion.identity);
            if (effectActor == null)
                return;

            float scale = evt.AoeRadius > 0f ? Mathf.Max(1f, evt.AoeRadius) : 1f;
            effectActor.Play(
                evt.StartPosition,
                evt.TargetPosition,
                isProjectile,
                scale,
                onComplete: actor => _objectPool.Return(actor.gameObject));
        }

        private void OnMonsterDamaged(MonsterDamagedEvent evt)
        {
            // Extension point for hit spark VFX (pixelFX) and floating damage text via GameObjectPool.
        }

        private void OnMonsterDefeated(MonsterDefeatedEvent evt)
        {
            // Extension point for monster death burst VFX and gold drop particles via GameObjectPool.
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            EventManager.RemoveListener<CompanionAttackedEvent>(OnCompanionAttacked);
            EventManager.RemoveListener<MonsterDamagedEvent>(OnMonsterDamaged);
            EventManager.RemoveListener<MonsterDefeatedEvent>(OnMonsterDefeated);
        }
    }
}
