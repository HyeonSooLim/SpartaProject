using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.EventBus;
using SpartaGame.Combat;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.Stage
{
    /// <summary>
    /// GameObjectPool을 통해 스테이지 몬스터 대형을 스폰하고,
    /// 모든 몬스터가 전멸하면 자동으로 다음 스테이지로 전환하며 StageChangedEvent를 발행하는 매니저.
    /// </summary>
    public sealed class StageManager
    {
        private readonly GameDataManager _dataManager;
        private readonly GameObjectPool _objectPool;
        private readonly Transform _stageAnchor;
        private readonly int _rebirthUnlockStageId;

        private readonly List<MonsterActor> _activeMonsters = new();
        private StageData _currentStage;
        private int _totalMonstersInStage;
        private bool _isTransitioning;

        public int CurrentStageId => _currentStage?.StageId ?? 101;
        public string CurrentStageDisplayName => _currentStage?.DisplayName ?? "1-1";
        public IReadOnlyList<MonsterActor> ActiveMonsters => _activeMonsters;

        public StageManager(
            GameDataManager dataManager,
            GameObjectPool objectPool,
            Transform stageAnchor,
            int rebirthUnlockStageId = 103)
        {
            _dataManager = dataManager;
            _objectPool = objectPool;
            _stageAnchor = stageAnchor;
            _rebirthUnlockStageId = rebirthUnlockStageId;
        }

        /// <summary>
        /// 지정 스테이지에 등장하는 몬스터 프리팹들을 비동기로 사전 로드함.
        /// </summary>
        public async UniTask PreloadStageAsync(int stageId, CancellationToken ct = default)
        {
            if (_dataManager == null || _objectPool == null ||
                !_dataManager.Stages.TryGet(stageId, out var stage) ||
                !_dataManager.StagePatterns.TryGet(stage.PatternId, out var patternSlots))
            {
                return;
            }

            var addresses = new List<string>(4);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < patternSlots.Count; i++)
            {
                var slot = patternSlots[i];
                int monsterId = slot.MonsterOverrideId > 0 ? slot.MonsterOverrideId : stage.MonsterId;
                if (_dataManager.Monsters.TryGet(monsterId, out var monsterData) &&
                    !string.IsNullOrEmpty(monsterData.PrefabAddress) &&
                    seen.Add(monsterData.PrefabAddress))
                {
                    addresses.Add(monsterData.PrefabAddress);
                }
            }

            await _objectPool.PreloadPrefabsAsync(addresses, ct);
        }

        public void LoadStage(int stageId)
        {
            ClearCurrentMonsters();

            if (!_dataManager.Stages.TryGet(stageId, out var stage))
            {
                Debug.LogError($"[StageManager] StageId {stageId} not found in StageData.");
                return;
            }

            _currentStage = stage;
            _isTransitioning = false;

            if (!_dataManager.StagePatterns.TryGet(stage.PatternId, out var patternSlots) || patternSlots.Count == 0)
            {
                Debug.LogError($"[StageManager] PatternId {stage.PatternId} not found in StagePatternData.");
                return;
            }

            Vector3 anchorPos = _stageAnchor != null ? _stageAnchor.position : Vector3.zero;
            for (int i = 0; i < patternSlots.Count; i++)
            {
                var slot = patternSlots[i];
                int monsterId = slot.MonsterOverrideId > 0 ? slot.MonsterOverrideId : stage.MonsterId;
                if (!_dataManager.Monsters.TryGet(monsterId, out var monsterData))
                    continue;

                Vector3 spawnPos = anchorPos + new Vector3(slot.OffsetX, slot.OffsetY, 0f);
                var actor = _objectPool.Rent<MonsterActor>(monsterData.PrefabAddress, spawnPos, Quaternion.identity, _stageAnchor);
                if (actor == null)
                    continue;

                actor.gameObject.name = $"{monsterData.Name}_{slot.SlotIndex}";
                actor.Initialize(monsterData, stage.HpMultiplier, stage.GoldMultiplier, HandleMonsterDefeated);
                _activeMonsters.Add(actor);
            }

            _totalMonstersInStage = _activeMonsters.Count;
            BroadcastStageChanged();
        }

        public void BroadcastCurrentState() => BroadcastStageChanged();

        public string GetStageBgmSoundKey(int stageId)
            => _dataManager != null && _dataManager.Stages.TryGet(stageId, out var stage) ? stage.BgmSoundKey : null;

        public void ClearCurrentMonsters()
        {
            for (int i = 0; i < _activeMonsters.Count; i++)
            {
                if (_activeMonsters[i] != null)
                    _objectPool.Return(_activeMonsters[i].gameObject);
            }
            _activeMonsters.Clear();
        }

        private void HandleMonsterDefeated(MonsterActor monster)
        {
            int monsterId = monster.MonsterId;
            Vector3 worldPos = monster.transform.position;
            double goldReward = monster.GoldReward;

            _activeMonsters.Remove(monster);
            _objectPool.Return(monster.gameObject);

            var defeatEvt = EventPool<MonsterDefeatedEvent>.GetEvent();
            defeatEvt.MonsterId = monsterId;
            defeatEvt.WorldPosition = worldPos;
            defeatEvt.GoldDropped = goldReward;
            EventManager.Broadcast(defeatEvt);
            EventPool<MonsterDefeatedEvent>.ReturnEvent(defeatEvt);

            BroadcastStageChanged();

            if (_activeMonsters.Count == 0 && !_isTransitioning && _currentStage != null)
            {
                _isTransitioning = true;
                AdvanceStageAfterDelayAsync(_currentStage.NextStageId).Forget();
            }
        }

        private async UniTaskVoid AdvanceStageAfterDelayAsync(int nextStageId)
        {
            await UniTask.Delay(400);
            if (_stageAnchor == null) return;
            LoadStage(nextStageId);
        }

        private void BroadcastStageChanged()
        {
            var evt = EventPool<StageChangedEvent>.GetEvent();
            evt.StageId = CurrentStageId;
            evt.StageDisplayName = CurrentStageDisplayName;
            evt.BgmSoundKey = _currentStage?.BgmSoundKey;
            evt.RemainingMonsters = _activeMonsters.Count;
            evt.TotalMonsters = _totalMonstersInStage;
            evt.CanRebirth = CurrentStageId >= _rebirthUnlockStageId;
            EventManager.Broadcast(evt);
            EventPool<StageChangedEvent>.ReturnEvent(evt);
        }
    }
}
