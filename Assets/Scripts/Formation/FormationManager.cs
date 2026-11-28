using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Combat;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.Formation
{
    /// <summary>
    /// 3x3 진형 그리드와 실제 필드 위 동료(CompanionActor)의 스폰·월드 위치 동기화를 관리하는 매니저.
    /// </summary>
    public sealed class FormationManager
    {
        private readonly GameBalanceConfigSO _balanceConfig;
        private readonly GameObjectPool _objectPool;
        private readonly Transform _partyAnchor;
        private readonly float _cellSpacing;
        private readonly Func<IReadOnlyList<MonsterActor>> _getAliveMonsters;

        private readonly List<CompanionActor> _activeCompanions = new();

        public FormationGrid Grid { get; }
        public IReadOnlyList<CompanionActor> ActiveCompanions => _activeCompanions;

        public FormationManager(
            GameBalanceConfigSO balanceConfig,
            GameObjectPool objectPool,
            Transform partyAnchor,
            float cellSpacing,
            Func<IReadOnlyList<MonsterActor>> getAliveMonsters)
        {
            _balanceConfig = balanceConfig;
            _objectPool = objectPool;
            _partyAnchor = partyAnchor;
            _cellSpacing = cellSpacing;
            _getAliveMonsters = getAliveMonsters;

            Vector2Int fixedPos = balanceConfig != null ? balanceConfig.playerFixedGridPos : new Vector2Int(1, 1);
            Grid = new FormationGrid(fixedPos.x, fixedPos.y);
        }

        public Vector3 GetWorldPosition(int row, int col)
        {
            Vector3 center = _partyAnchor != null ? _partyAnchor.position : new Vector3(0f, -2.2f, 0f);
            float x = (col - 1) * _cellSpacing;
            float y = (1 - row) * _cellSpacing;
            return center + new Vector3(x, y, 0f);
        }

        public CompanionActor SpawnDefaultCompanion(CompanionData defaultData, int level = 1)
        {
            if (defaultData == null) return null;
            return SpawnAt(defaultData, Grid.FixedRow, Grid.FixedCol, level);
        }

        public bool TrySpawnInEmptySlot(CompanionData data, int level, out CompanionActor spawned, out int placedRow, out int placedCol)
        {
            spawned = null;
            placedRow = -1;
            placedCol = -1;

            if (data == null || !Grid.TryFindEmptySlot(out placedRow, out placedCol))
                return false;

            spawned = SpawnAt(data, placedRow, placedCol, level);
            return spawned != null;
        }

        public bool TryMoveOrSwap(int rowA, int colA, int rowB, int colB)
        {
            if (!Grid.TryMoveOrSwap(rowA, colA, rowB, colB))
                return false;

            SyncCellWorldPosition(rowA, colA);
            SyncCellWorldPosition(rowB, colB);

            var movedActor = Grid.GetAt(rowB, colB) ?? Grid.GetAt(rowA, colA);
            var evt = EventPool<FormationChangedEvent>.GetEvent();
            evt.MovedCompanionId = movedActor != null && movedActor.Data != null ? movedActor.Data.Id : 0;
            evt.FromRow = rowA;
            evt.FromCol = colA;
            evt.ToRow = rowB;
            evt.ToCol = colB;
            EventManager.Broadcast(evt);
            EventPool<FormationChangedEvent>.ReturnEvent(evt);

            return true;
        }

        public double GetTotalPartyDps()
        {
            double total = 0.0;
            for (int i = 0; i < _activeCompanions.Count; i++)
            {
                if (_activeCompanions[i] != null)
                    total += _activeCompanions[i].GetCurrentDps();
            }
            return total;
        }

        public void ClearAllCompanions()
        {
            for (int i = 0; i < _activeCompanions.Count; i++)
            {
                if (_activeCompanions[i] != null)
                    _objectPool.Return(_activeCompanions[i].gameObject);
            }
            _activeCompanions.Clear();
            Grid.Clear();
        }

        private CompanionActor SpawnAt(CompanionData data, int row, int col, int level)
        {
            Vector3 worldPos = GetWorldPosition(row, col);
            var actor = _objectPool.Rent<CompanionActor>(data.PrefabAddress, worldPos, Quaternion.identity, _partyAnchor);
            if (actor == null)
                return null;

            actor.gameObject.name = $"{data.Name}_{row}_{col}";
            actor.Initialize(data, level, row, col, _balanceConfig, _getAliveMonsters);

            if (!Grid.TryPlace(actor, row, col))
            {
                _objectPool.Return(actor.gameObject);
                return null;
            }

            _activeCompanions.Add(actor);
            return actor;
        }

        private void SyncCellWorldPosition(int row, int col)
        {
            var actor = Grid.GetAt(row, col);
            if (actor != null)
                actor.SetGridPosition(row, col, GetWorldPosition(row, col));
        }
    }
}
