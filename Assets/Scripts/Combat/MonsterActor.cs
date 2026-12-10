using System;
using GameArch.Core;
using GameArch.EventBus;
using GameArch.Pool;
using SpartaGame.Core;
using SpartaGame.Data;
using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 스테이지에 고정 대형으로 배치되는 목표 몬스터 액터(공격 기능 없음).
    /// Destroy 대신 GameObjectPool(IPoolable)을 통해 재사용됨.
    /// </summary>
    public sealed class MonsterActor : MonoBehaviour, IPoolable, ITickable
    {
        private static readonly int HitHash = Animator.StringToHash("Hit");
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Transform hpFillTransform;
        [SerializeField] private Animator animator;

        private Color _baseColor = Color.white;
        private float _hitFlashTimer;
        private Vector3 _hpFillInitialScale = Vector3.one;
        private Action<MonsterActor> _onDefeated;

        public int MonsterId { get; private set; }
        public double MaxHp { get; private set; }
        public double CurrentHp { get; private set; }
        public double GoldReward { get; private set; }
        public bool IsAlive => CurrentHp > 0.0;

        // TO DO : HP 바 및 데미지 텍스트
        private void Awake()
        {
            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            if (bodyRenderer != null)
                _baseColor = bodyRenderer.color;
            if (hpFillTransform != null)
                _hpFillInitialScale = hpFillTransform.localScale;
            if (animator == null)
                animator = GetComponent<Animator>();
        }

        public void OnRent()
        {
            _hitFlashTimer = 0f;
            _onDefeated = null;
            if (bodyRenderer != null)
                bodyRenderer.color = _baseColor;
        }

        public void OnReturn()
        {
            _hitFlashTimer = 0f;
            _onDefeated = null;
            CurrentHp = 0.0;
            if (bodyRenderer != null)
                bodyRenderer.color = _baseColor;
            transform.localScale = Vector3.one;
        }

        public void Initialize(MonsterData data, double hpMultiplier, double goldMultiplier, Action<MonsterActor> onDefeated)
        {
            MonsterId = data.Id;
            MaxHp = Math.Max(1.0, Math.Round(data.BaseHp * hpMultiplier));
            CurrentHp = MaxHp;
            GoldReward = Math.Max(1.0, Math.Round(data.GoldReward * goldMultiplier));
            _onDefeated = onDefeated;
            _hitFlashTimer = 0f;

            if (bodyRenderer != null)
                bodyRenderer.color = _baseColor;

            transform.localScale = Vector3.one * (data.Scale > 0f ? data.Scale : 1f);
            UpdateHpVisual();
        }

        public void TakeDamage(double damage)
        {
            if (!IsAlive || damage <= 0.0) return;

            CurrentHp = Math.Max(0.0, CurrentHp - damage);
            _hitFlashTimer = 0.08f;
            if (bodyRenderer != null)
                bodyRenderer.color = Color.white;

            UpdateHpVisual();
            animator.SetTrigger(HitHash);

            var dmgEvt = EventPool<MonsterDamagedEvent>.GetEvent();
            dmgEvt.MonsterId = MonsterId;
            dmgEvt.WorldPosition = transform.position;
            dmgEvt.Damage = damage;
            dmgEvt.RemainingHp = CurrentHp;
            dmgEvt.MaxHp = MaxHp;
            dmgEvt.IsCritical = false;
            EventManager.Broadcast(dmgEvt);
            EventPool<MonsterDamagedEvent>.ReturnEvent(dmgEvt);

            if (!IsAlive)
            {
                var callback = _onDefeated;
                _onDefeated = null;
                callback?.Invoke(this);
            }
        }

        public void OnTick(float deltaTime)
        {
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer -= deltaTime;
                if (_hitFlashTimer <= 0f && bodyRenderer != null)
                    bodyRenderer.color = _baseColor;
            }
        }

        private void UpdateHpVisual()
        {
            if (hpFillTransform == null) return;
            float ratio = MaxHp > 0.0 ? Mathf.Clamp01((float)(CurrentHp / MaxHp)) : 0f;
            hpFillTransform.localScale = new Vector3(_hpFillInitialScale.x * ratio, _hpFillInitialScale.y, _hpFillInitialScale.z);
        }
    }
}
