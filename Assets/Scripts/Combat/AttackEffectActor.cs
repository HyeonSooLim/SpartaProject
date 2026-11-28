using System;
using SpartaGame.Core;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 공격 베기, 투사체, 광역(AoE) 폭발 등을 재생하는 풀링 기반 이펙트 컨트롤러.
    /// 매 공격마다 Instantiate/Destroy 없이 pixelFX 프리팹을 감싸 재사용하도록 설계됨.
    /// </summary>
    public sealed class AttackEffectActor : MonoBehaviour, IPoolable, ITickable
    {
        [SerializeField] private float defaultLifetime = 0.3f;
        [SerializeField] private float projectileSpeed = 14f;

        private Vector3 _targetPosition;
        private bool _isProjectile;
        private bool _isPlaying;
        private float _elapsed;
        private float _lifetime;
        private Action<AttackEffectActor> _onComplete;

        public void OnRent()
        {
            _isPlaying = false;
            _elapsed = 0f;
            _onComplete = null;
            transform.rotation = Quaternion.identity;
        }

        public void OnReturn()
        {
            _isPlaying = false;
            _elapsed = 0f;
            _onComplete = null;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        public void Play(
            Vector3 startPosition,
            Vector3 targetPosition,
            bool isProjectile,
            float scale = 1f,
            Action<AttackEffectActor> onComplete = null)
        {
            transform.position = isProjectile ? startPosition : targetPosition;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * Mathf.Max(0.35f, scale);
            _targetPosition = targetPosition;
            _isProjectile = isProjectile;
            _elapsed = 0f;
            _lifetime = defaultLifetime;
            _onComplete = onComplete;
            _isPlaying = true;

            if (isProjectile)
            {
                Vector3 dir = targetPosition - startPosition;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }
        }

        public void OnTick(float deltaTime)
        {
            if (!_isPlaying) return;

            _elapsed += deltaTime;
            if (_isProjectile)
            {
                transform.position = Vector3.MoveTowards(transform.position, _targetPosition, projectileSpeed * deltaTime);
                if ((transform.position - _targetPosition).sqrMagnitude <= 0.02f)
                {
                    Complete();
                    return;
                }
            }

            if (_elapsed >= _lifetime)
            {
                Complete();
            }
        }

        private void Complete()
        {
            if (!_isPlaying) return;
            _isPlaying = false;

            var callback = _onComplete;
            _onComplete = null;

            if (callback != null)
                callback(this);
            else
                Destroy(gameObject);
        }
    }
}
