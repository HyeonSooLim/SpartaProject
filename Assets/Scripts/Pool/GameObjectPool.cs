using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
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
        private readonly Transform _poolRoot;
        private readonly Dictionary<string, PoolBucket> _buckets = new(StringComparer.Ordinal);
        private readonly Dictionary<int, string> _activeInstances = new();
        private readonly Dictionary<string, Sprite> _spriteCache = new(StringComparer.Ordinal);
        private readonly Dictionary<int, IPoolable[]> _poolableCache = new();
        private readonly List<IPoolLifecycleHook> _lifecycleHooks = new();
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

        public GameObjectPool(ResourcePool resourcePool, Transform poolRoot = null, IPoolLifecycleHook lifecycleHook = null)
        {
            _resourcePool = resourcePool ?? throw new ArgumentNullException(nameof(resourcePool));
            if (lifecycleHook != null)
                _lifecycleHooks.Add(lifecycleHook);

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

        public void AddLifecycleHook(IPoolLifecycleHook hook)
        {
            if (hook != null && !_lifecycleHooks.Contains(hook))
                _lifecycleHooks.Add(hook);
        }

        public void RemoveLifecycleHook(IPoolLifecycleHook hook)
        {
            if (hook != null)
                _lifecycleHooks.Remove(hook);
        }

        public GameObject Rent(string address, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            var instance = AcquireInstance(address, position, rotation, parent);
            if (instance == null) return null;

            FinalizeRent(instance, address);
            return instance;
        }

        public T Rent<T>(string address, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            var instance = AcquireInstance(address, position, rotation, parent);
            if (instance == null) return null;

            var comp = EnsureComponent<T>(instance);
            FinalizeRent(instance, address);
            return comp;
        }

        /// <summary>
        /// RectTransform 앵커·오프셋·스케일을 보존한 채 Addressables UI 프리팹을 풀에서 대여함.
        /// </summary>
        public T RentUI<T>(string address, Transform parent) where T : Component
        {
            var instance = AcquireUIInstance(address, parent);
            if (instance == null) return null;

            var comp = EnsureComponent<T>(instance);
            FinalizeRent(instance, address);
            return comp;
        }

        /// <summary>
        /// Addressables 프리팹을 비동기로 사전 로드해 풀 버킷에 캐싱함.
        /// </summary>
        public async UniTask<bool> PreloadPrefabAsync(string address)
        {
            if (_disposed || string.IsNullOrEmpty(address)) return false;
            if (_buckets.ContainsKey(address)) return true;

            var prefab = await _resourcePool.LoadAsync<GameObject>(address, suppressErrorLog: true);
            if (prefab == null)
            {
                Debug.LogWarning($"[GameObjectPool] Failed to preload prefab for address: {address}");
                return false;
            }

            if (_disposed)
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(GameObject)), suppressErrorLog: true);
                return false;
            }

            if (_buckets.ContainsKey(address))
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(GameObject)), suppressErrorLog: true);
                return true;
            }

            _buckets[address] = new PoolBucket
            {
                Address = address,
                Prefab = prefab
            };
            return true;
        }

        /// <summary>
        /// Addressables Sprite 에셋을 비동기로 사전 로드해 캐싱함.
        /// </summary>
        public async UniTask<bool> PreloadSpriteAsync(string address)
        {
            if (_disposed || string.IsNullOrEmpty(address)) return false;
            if (_spriteCache.ContainsKey(address)) return true;

            var sprite = await _resourcePool.LoadAsync<Sprite>(address, suppressErrorLog: true);
            if (sprite == null)
            {
                Debug.LogWarning($"[GameObjectPool] Failed to preload sprite for address: {address}");
                return false;
            }

            if (_disposed)
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
                return false;
            }

            if (_spriteCache.ContainsKey(address))
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
                return true;
            }

            _spriteCache[address] = sprite;
            return true;
        }

        /// <summary>
        /// 여러 Addressables 프리팹을 순차 비동기 프리로드함.
        /// </summary>
        public async UniTask PreloadPrefabsAsync(
            IReadOnlyList<string> addresses,
            CancellationToken ct = default)
        {
            if (_disposed || addresses == null) return;

            for (int i = 0; i < addresses.Count; i++)
            {
                string addr = addresses[i];
                if (string.IsNullOrEmpty(addr)) continue;

                ct.ThrowIfCancellationRequested();
                await PreloadPrefabAsync(addr);
                ct.ThrowIfCancellationRequested();
            }
        }

        /// <summary>
        /// 여러 Addressables Sprite 에셋을 순차 비동기 프리로드함.
        /// </summary>
        public async UniTask PreloadSpritesAsync(
            IReadOnlyList<string> addresses,
            CancellationToken ct = default)
        {
            if (_disposed || addresses == null) return;

            for (int i = 0; i < addresses.Count; i++)
            {
                string addr = addresses[i];
                if (string.IsNullOrEmpty(addr)) continue;

                ct.ThrowIfCancellationRequested();
                await PreloadSpriteAsync(addr);
                ct.ThrowIfCancellationRequested();
            }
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
                DestroyInstance(instance);
                return;
            }

            _activeInstances.Remove(id);
            NotifyHooksReturn(instance);
            NotifyPoolableReturn(instance);

            if (!_buckets.TryGetValue(address, out var bucket))
            {
                DestroyInstance(instance);
                return;
            }

            instance.SetActive(false);
            if (_poolRoot != null)
                instance.transform.SetParent(_poolRoot, false);
            bucket.Inactive.Push(instance);
        }

        /// <summary>
        /// Addressables 주소에 해당하는 Sprite 에셋을 1회만 로드하여 캐싱하고 반환함.
        /// </summary>
        public Sprite LoadSprite(string address)
        {
            if (_disposed || string.IsNullOrEmpty(address)) return null;
            if (_spriteCache.TryGetValue(address, out var cached)) return cached;

            var sprite = _resourcePool.Load<Sprite>(address, suppressErrorLog: true);
            if (sprite == null)
            {
                Debug.LogWarning($"[GameObjectPool] Failed to load sprite for address: {address}");
                return null;
            }

            _spriteCache[address] = sprite;
            return sprite;
        }

        public void ReleaseBucket(string address)
        {
            if (string.IsNullOrEmpty(address) || !_buckets.TryGetValue(address, out var bucket))
                return;

            while (bucket.Inactive.Count > 0)
            {
                var inst = bucket.Inactive.Pop();
                DestroyInstance(inst);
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
                    DestroyInstance(inst);
                }

                _resourcePool.Unload(new ResourcePool.Key(bucket.Address, typeof(GameObject)), suppressErrorLog: true);
            }

            _buckets.Clear();
            _activeInstances.Clear();
            _poolableCache.Clear();

            foreach (var address in _spriteCache.Keys)
            {
                _resourcePool.Unload(new ResourcePool.Key(address, typeof(Sprite)), suppressErrorLog: true);
            }
            _spriteCache.Clear();

            if (_poolRoot != null)
                Object.Destroy(_poolRoot.gameObject);
        }

        private GameObject AcquireInstance(string address, Vector3 position, Quaternion rotation, Transform parent)
        {
            if (!TryGetBucketAndPop(address, out var bucket, out var instance))
                return null;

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

            return instance;
        }

        private GameObject AcquireUIInstance(string address, Transform parent)
        {
            if (!TryGetBucketAndPop(address, out var bucket, out var instance))
                return null;

            if (instance == null)
            {
                instance = Object.Instantiate(bucket.Prefab, parent, false);
            }
            else
            {
                instance.transform.SetParent(parent, false);
                instance.SetActive(bucket.Prefab.activeSelf);
            }

            return instance;
        }

        private bool TryGetBucketAndPop(string address, out PoolBucket bucket, out GameObject instance)
        {
            bucket = null;
            instance = null;

            if (_disposed || string.IsNullOrEmpty(address))
                return false;

            bucket = GetOrCreateBucket(address);
            if (bucket == null || bucket.Prefab == null)
                return false;

            while (bucket.Inactive.Count > 0 && instance == null)
            {
                instance = bucket.Inactive.Pop();
            }

            return true;
        }

        private T EnsureComponent<T>(GameObject instance) where T : Component
        {
            var comp = instance.GetComponent<T>();
            if (comp == null)
            {
                comp = instance.AddComponent<T>();
                _poolableCache.Remove(instance.GetInstanceID());
            }
            return comp;
        }

        private void FinalizeRent(GameObject instance, string address)
        {
            _activeInstances[instance.GetInstanceID()] = address;
            NotifyPoolableRent(instance);
            NotifyHooksRent(instance);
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

        private IPoolable[] GetOrCachePoolables(GameObject instance)
        {
            int id = instance.GetInstanceID();
            if (_poolableCache.TryGetValue(id, out var cached))
                return cached;

            // using 문이 끝나면 PooledObject<List<IPoolable>> 는 자동 Dispose 됨
            using (UnityEngine.Pool.ListPool<IPoolable>.Get(out var poolables))
            {
                instance.GetComponents(poolables);
                cached = poolables.Count > 0 ? poolables.ToArray() : Array.Empty<IPoolable>();
            }

            _poolableCache[id] = cached;
            return cached;
        }

        private void NotifyPoolableRent(GameObject instance)
        {
            if (instance == null) return;

            var poolables = GetOrCachePoolables(instance);
            for (int i = 0; i < poolables.Length; i++)
                poolables[i].OnRent();
        }

        private void NotifyPoolableReturn(GameObject instance)
        {
            if (instance == null) return;

            var poolables = GetOrCachePoolables(instance);
            for (int i = 0; i < poolables.Length; i++)
                poolables[i].OnReturn();
        }

        private void NotifyHooksRent(GameObject instance)
        {
            for (int i = 0; i < _lifecycleHooks.Count; i++)
                _lifecycleHooks[i].OnRent(instance);
        }

        private void NotifyHooksReturn(GameObject instance)
        {
            for (int i = 0; i < _lifecycleHooks.Count; i++)
                _lifecycleHooks[i].OnReturn(instance);
        }

        private void NotifyHooksDestroy(GameObject instance)
        {
            for (int i = 0; i < _lifecycleHooks.Count; i++)
                _lifecycleHooks[i].OnDestroy(instance);
        }

        private void DestroyInstance(GameObject instance)
        {
            if (instance == null) return;

            _poolableCache.Remove(instance.GetInstanceID());
            NotifyHooksDestroy(instance);
            Object.Destroy(instance);
        }
    }
}
