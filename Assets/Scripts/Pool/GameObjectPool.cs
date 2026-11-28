using System;
using System.Collections.Generic;
using GameArch.Pool;
using SpartaGame.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpartaGame.Pool
{
    /// <summary>
    /// ResourcePool을 캡슐화한 Addressables 기반 GameObject 풀.
    /// 주소별 프리팹 에셋은 최초 1회만 로드(RefCount = 1)하고 씬 인스턴스를 Rent/Return으로 재사용함.
    /// </summary>
    public sealed class GameObjectPool : IDisposable
    {
        private sealed class PoolBucket
        {
            public string Address;
            public GameObject Prefab;
            public readonly Stack<GameObject> Inactive = new();
        }

        private readonly ResourcePool _resourcePool;
        private readonly TickManager _tickManager;
        private readonly Transform _poolRoot;
        private readonly Dictionary<string, PoolBucket> _buckets = new(StringComparer.Ordinal);
        private readonly Dictionary<int, string> _activeInstances = new();
        private bool _disposed;

        public int ActiveCount => _activeInstances.Count;
        public int BucketCount => _buckets.Count;

        public int InactiveCount
        {
            get
            {
                int total = 0;
                foreach (var b in _buckets.Values)
                    total += b.Inactive.Count;
                return total;
            }
        }

        public GameObjectPool(ResourcePool resourcePool, Transform poolRoot = null, TickManager tickManager = null)
        {
            _resourcePool = resourcePool ?? throw new ArgumentNullException(nameof(resourcePool));
            _tickManager = tickManager;
            if (poolRoot != null)
            {
                _poolRoot = poolRoot;
            }
            else
            {
                var rootGo = new GameObject("[GameObjectPool]");
                _poolRoot = rootGo.transform;
            }
        }

        public GameObject Rent(string address, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (_disposed || string.IsNullOrEmpty(address)) return null;

            var bucket = GetOrCreateBucket(address);
            if (bucket == null || bucket.Prefab == null) return null;

            GameObject instance = null;
            while (bucket.Inactive.Count > 0 && instance == null)
            {
                instance = bucket.Inactive.Pop();
            }

            if (instance == null)
            {
                instance = Object.Instantiate(bucket.Prefab, position, rotation, parent);
            }
            else
            {
                Transform t = instance.transform;
                t.SetParent(parent, false);
                t.SetPositionAndRotation(position, rotation);
                instance.SetActive(true);
            }

            _activeInstances[instance.GetInstanceID()] = address;
            NotifyPoolableRent(instance);
            RegisterTickables(instance);
            return instance;
        }

        public T Rent<T>(string address, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            var go = Rent(address, position, rotation, parent);
            if (go == null) return null;

            var comp = go.GetComponent<T>();
            if (comp == null)
                comp = go.AddComponent<T>();
            return comp;
        }

        public void Prewarm(string address, int count)
        {
            if (_disposed || string.IsNullOrEmpty(address) || count <= 0) return;

            var bucket = GetOrCreateBucket(address);
            if (bucket == null || bucket.Prefab == null) return;

            for (int i = 0; i < count; i++)
            {
                var instance = Object.Instantiate(bucket.Prefab, _poolRoot);
                instance.SetActive(false);
                bucket.Inactive.Push(instance);
            }
        }

        public void Return(GameObject instance)
        {
            if (instance == null) return;

            int id = instance.GetInstanceID();
            if (_disposed || !_activeInstances.TryGetValue(id, out string address))
            {
                Object.Destroy(instance);
                return;
            }

            _activeInstances.Remove(id);
            UnregisterTickables(instance);
            NotifyPoolableReturn(instance);

            if (!_buckets.TryGetValue(address, out var bucket))
            {
                Object.Destroy(instance);
                return;
            }

            instance.SetActive(false);
            if (_poolRoot != null)
                instance.transform.SetParent(_poolRoot, false);
            bucket.Inactive.Push(instance);
        }

        public void ReleaseBucket(string address)
        {
            if (string.IsNullOrEmpty(address) || !_buckets.TryGetValue(address, out var bucket))
                return;

            while (bucket.Inactive.Count > 0)
            {
                var inst = bucket.Inactive.Pop();
                if (inst != null) Object.Destroy(inst);
            }

            _buckets.Remove(address);
            _resourcePool.Unload(new ResourcePool.Key(address, typeof(GameObject)), suppressErrorLog: true);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            foreach (var bucket in _buckets.Values)
            {
                while (bucket.Inactive.Count > 0)
                {
                    var inst = bucket.Inactive.Pop();
                    if (inst != null) Object.Destroy(inst);
                }

                _resourcePool.Unload(new ResourcePool.Key(bucket.Address, typeof(GameObject)), suppressErrorLog: true);
            }

            _buckets.Clear();
            _activeInstances.Clear();

            if (_poolRoot != null)
                Object.Destroy(_poolRoot.gameObject);
        }

        private PoolBucket GetOrCreateBucket(string address)
        {
            if (_buckets.TryGetValue(address, out var existing))
                return existing;

            var prefab = _resourcePool.Load<GameObject>(address, suppressErrorLog: true);
            if (prefab == null)
            {
                Debug.LogWarning($"[GameObjectPool] Failed to load prefab for address: {address}");
                return null;
            }

            var bucket = new PoolBucket
            {
                Address = address,
                Prefab = prefab
            };
            _buckets[address] = bucket;
            return bucket;
        }

        private static void NotifyPoolableRent(GameObject instance)
        {
            if (instance == null) return;

            // 반환된 PooledObject 에서 IDisposable.Dispose() 실행
            using (UnityEngine.Pool.ListPool<IPoolable>.Get(out var poolables))
            {
                instance.GetComponents(poolables);
                for (int i = 0; i < poolables.Count; i++)
                    poolables[i].OnRent();
            }
        }

        private static void NotifyPoolableReturn(GameObject instance)
        {
            if (instance == null) return;

            // 반환된 PooledObject 에서 IDisposable.Dispose() 실행
            using (UnityEngine.Pool.ListPool<IPoolable>.Get(out var poolables))
            {
                instance.GetComponents(poolables);
                for (int i = 0; i < poolables.Count; i++)
                    poolables[i].OnReturn();
            }
        }

        private void RegisterTickables(GameObject instance)
        {
            if (_tickManager == null || instance == null) return;

            using (UnityEngine.Pool.ListPool<ITickable>.Get(out var tickables))
            {
                instance.GetComponents(tickables);
                for (int i = 0; i < tickables.Count; i++)
                    _tickManager.Register(tickables[i]);
            }
        }

        private void UnregisterTickables(GameObject instance)
        {
            if (_tickManager == null || instance == null) return;

            using (UnityEngine.Pool.ListPool<ITickable>.Get(out var tickables))
            {
                instance.GetComponents(tickables);
                for (int i = 0; i < tickables.Count; i++)
                    _tickManager.Unregister(tickables[i]);
            }
        }
    }
}
