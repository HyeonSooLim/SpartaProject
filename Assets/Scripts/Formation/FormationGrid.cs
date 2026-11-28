using System.Collections.Generic;
using SpartaGame.Combat;

namespace SpartaGame.Formation
{
    /// <summary>
    /// 플레이어를 중앙(1,1)에 고정하고 나머지 8칸에 동료를 배치·이동·교체하는 3x3 진형 그리드 모델.
    /// </summary>
    public sealed class FormationGrid
    {
        public const int GridSize = 3;

        private readonly CompanionActor[,] _cells = new CompanionActor[GridSize, GridSize];
        private readonly int _fixedRow;
        private readonly int _fixedCol;

        // 빈 슬롯 자동 배치 우선순위 (전열 중앙 → 전열 좌/우 → 중열 좌/우 → 후열)
        private static readonly (int row, int col)[] s_SpawnOrder =
        {
            (0, 1), (0, 0), (0, 2),
            (1, 0), (1, 2),
            (2, 1), (2, 0), (2, 2)
        };

        public int FixedRow => _fixedRow;
        public int FixedCol => _fixedCol;

        public FormationGrid(int fixedRow = 1, int fixedCol = 1)
        {
            _fixedRow = fixedRow;
            _fixedCol = fixedCol;
        }

        public bool IsValidCell(int row, int col)
            => row >= 0 && row < GridSize && col >= 0 && col < GridSize;

        public bool IsPlayerFixedCell(int row, int col)
            => row == _fixedRow && col == _fixedCol;

        public CompanionActor GetAt(int row, int col)
            => IsValidCell(row, col) ? _cells[row, col] : null;

        public bool TryFindEmptySlot(out int row, out int col)
        {
            for (int i = 0; i < s_SpawnOrder.Length; i++)
            {
                var (r, c) = s_SpawnOrder[i];
                if (IsPlayerFixedCell(r, c)) continue;
                if (_cells[r, c] == null)
                {
                    row = r;
                    col = c;
                    return true;
                }
            }

            row = -1;
            col = -1;
            return false;
        }

        public bool TryPlace(CompanionActor actor, int row, int col)
        {
            if (actor == null || !IsValidCell(row, col) || _cells[row, col] != null)
                return false;

            _cells[row, col] = actor;
            return true;
        }

        /// <summary>
        /// 두 칸 사이의 이동(빈칸↔동료) 또는 교체(동료↔동료)를 수행함.
        /// 중앙 플레이어 고정 칸은 이동·교체할 수 없음.
        /// </summary>
        public bool TryMoveOrSwap(int rowA, int colA, int rowB, int colB)
        {
            if (!IsValidCell(rowA, colA) || !IsValidCell(rowB, colB))
                return false;
            if (rowA == rowB && colA == colB)
                return false;
            if (IsPlayerFixedCell(rowA, colA) || IsPlayerFixedCell(rowB, colB))
                return false;

            var actorA = _cells[rowA, colA];
            var actorB = _cells[rowB, colB];
            if (actorA == null && actorB == null)
                return false;

            _cells[rowA, colA] = actorB;
            _cells[rowB, colB] = actorA;
            return true;
        }

        public void CollectAll(List<CompanionActor> results)
        {
            results.Clear();
            for (int r = 0; r < GridSize; r++)
            {
                for (int c = 0; c < GridSize; c++)
                {
                    if (_cells[r, c] != null)
                        results.Add(_cells[r, c]);
                }
            }
        }

        public void Clear()
        {
            for (int r = 0; r < GridSize; r++)
                for (int c = 0; c < GridSize; c++)
                    _cells[r, c] = null;
        }
    }
}
