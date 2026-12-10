using System.Collections.Generic;

namespace GameArch.Core
{
    /// <summary>
    /// 액터·컴포넌트 등의 프레임별 업데이트를 통합 관리하는 틱 매니저.
    /// 연속 메모리 List 순회(0-GC)와 Swap-and-Pop O(1) 삭제를 사용하며,
    /// UnityEngine.Time.timeScale과 독립적인 일시정지/배속 제어 및 순회 중 안전한 등록/해제를 지원함.
    /// </summary>
    public sealed class TickManager
    {
        private readonly List<ITickable> _tickables = new(64);
        private readonly Dictionary<ITickable, int> _indexMap = new(64);
        private readonly HashSet<ITickable> _pendingAdd = new();
        private readonly HashSet<ITickable> _pendingRemove = new();

        private bool _isTicking;

        public bool IsPaused { get; set; }
        public float TimeScale { get; set; } = 1f;
        public int RegisteredCount => _tickables.Count;

        public void Register(ITickable tickable)
        {
            if (tickable == null) return;

            if (_isTicking)
            {
                _pendingRemove.Remove(tickable);
                if (!_indexMap.ContainsKey(tickable))
                    _pendingAdd.Add(tickable);
                return;
            }

            AddImmediate(tickable);
        }

        public void Unregister(ITickable tickable)
        {
            if (tickable == null) return;

            if (_isTicking)
            {
                _pendingAdd.Remove(tickable);
                if (_indexMap.ContainsKey(tickable))
                    _pendingRemove.Add(tickable);
                return;
            }

            SwapRemoveImmediate(tickable);
        }

        public void Tick(float rawDeltaTime)
        {
            if (IsPaused || TimeScale <= 0f || rawDeltaTime <= 0f)
                return;

            float dt = rawDeltaTime * TimeScale;
            _isTicking = true;

            try
            {
                int count = _tickables.Count;
                for (int i = 0; i < count; i++)
                {
                    var item = _tickables[i];
                    if (item == null || (_pendingRemove.Count > 0 && _pendingRemove.Contains(item)))
                        continue;

                    item.OnTick(dt);
                }
            }
            finally
            {
                _isTicking = false;
                FlushPending();
            }
        }

        public void Clear()
        {
            _tickables.Clear();
            _indexMap.Clear();
            _pendingAdd.Clear();
            _pendingRemove.Clear();
            _isTicking = false;
        }

        private void AddImmediate(ITickable tickable)
        {
            if (_indexMap.ContainsKey(tickable))
                return;

            int index = _tickables.Count;
            _tickables.Add(tickable);
            _indexMap[tickable] = index;
        }

        private void SwapRemoveImmediate(ITickable tickable)
        {
            if (!_indexMap.TryGetValue(tickable, out int index))
                return;

            int lastIndex = _tickables.Count - 1;
            if (index != lastIndex)
            {
                var lastItem = _tickables[lastIndex];
                _tickables[index] = lastItem;
                _indexMap[lastItem] = index;
            }

            _tickables.RemoveAt(lastIndex);
            _indexMap.Remove(tickable);
        }

        private void FlushPending()
        {
            if (_pendingRemove.Count > 0)
            {
                foreach (var item in _pendingRemove)
                    SwapRemoveImmediate(item);
                _pendingRemove.Clear();
            }

            if (_pendingAdd.Count > 0)
            {
                foreach (var item in _pendingAdd)
                    AddImmediate(item);
                _pendingAdd.Clear();
            }
        }
    }
}
