using System;
using System.Collections.Generic;
using SpartaGame.Core;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.App
{
    /// <summary>
    /// GameObjectPool의 대여·반납·파괴 생명주기에 맞춰 ITickable 컴포넌트를 TickManager에 자동 등록·해제하는 훅.
    /// </summary>
    public sealed class TickablePoolHook : IPoolLifecycleHook
    {
        private readonly TickManager _tickManager;
        private readonly Dictionary<int, ITickable[]> _tickableCache = new();

        public TickablePoolHook(TickManager tickManager)
        {
            _tickManager = tickManager ?? throw new ArgumentNullException(nameof(tickManager));
        }

        public void OnRent(GameObject instance)
        {
            if (instance == null) return;

            var tickables = GetOrCacheTickables(instance);
            for (int i = 0; i < tickables.Length; i++)
                _tickManager.Register(tickables[i]);
        }

        public void OnReturn(GameObject instance)
        {
            if (instance == null) return;

            var tickables = GetOrCacheTickables(instance);
            for (int i = 0; i < tickables.Length; i++)
                _tickManager.Unregister(tickables[i]);
        }

        public void OnDestroy(GameObject instance)
        {
            if (instance == null) return;

            int id = instance.GetInstanceID();
            if (_tickableCache.TryGetValue(id, out var tickables))
            {
                for (int i = 0; i < tickables.Length; i++)
                    _tickManager.Unregister(tickables[i]);
                _tickableCache.Remove(id);
            }
        }

        public void ClearCache()
        {
            _tickableCache.Clear();
        }

        private ITickable[] GetOrCacheTickables(GameObject instance)
        {
            int id = instance.GetInstanceID();
            if (_tickableCache.TryGetValue(id, out var cached))
                return cached;

            // using 문이 끝나면 PooledObject<List<ITickable>> 는 자동 Dispose 됨
            using (UnityEngine.Pool.ListPool<ITickable>.Get(out var tickables))
            {
                instance.GetComponents(tickables);
                cached = tickables.Count > 0 ? tickables.ToArray() : Array.Empty<ITickable>();
            }

            _tickableCache[id] = cached;
            return cached;
        }
    }
}
