#if GAMEARCH_ADDRESSABLES
using System;
using System.Collections;
using System.Collections.Generic;
using GameArch.Utilities;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using Object = UnityEngine.Object;
#if GAMEARCH_UNITASK
using Cysharp.Threading.Tasks;
#endif

namespace GameArch.Pool
{
    /// <summary>
    /// Reference-counted Addressables asset pool.
    /// - Implements IDisposable (never calls Unity/Addressables APIs from a GC finalizer).
    /// - Reuses the existing AsyncOperationHandle on duplicate loads instead of leaking handles.
    /// - Key implements IEquatable&lt;Key&gt; to prevent Dictionary boxing allocations.
    /// </summary>
    public sealed class ResourcePool : IDisposable
    {
        private sealed class AssetEntry
        {
            public AsyncOperationHandle Handle;
            public int RefCount;
        }

        public readonly struct Key : IEquatable<Key>
        {
            public object Obj { get; }
            public Type Type { get; }

            public Key(object obj, Type type)
            {
                Obj = obj;
                Type = type;
            }

            public bool Equals(Key other) => Equals(Obj, other.Obj) && Type == other.Type;
            public override bool Equals(object obj) => obj is Key other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 23 + (Obj?.GetHashCode() ?? 0);
                    hash = hash * 23 + (Type?.GetHashCode() ?? 0);
                    return hash;
                }
            }

            public override string ToString() => $"({Obj}, {Type?.Name})";
        }

        private readonly Dictionary<Key, AssetEntry> _entries = new();
        private readonly Dictionary<int, Key> _instanceIdToKey = new();
        private bool _disposed;

        private static bool IsInvalidKey(object key)
            => key == null || (key is string s && string.IsNullOrEmpty(s));

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnloadAll();
        }

        #region Load

        private bool TryGetCached<T>(Key key, out T asset) where T : Object
        {
            asset = null;
            if (!_entries.TryGetValue(key, out var entry))
                return false;

            if (!entry.Handle.IsValid() || entry.Handle.Status != AsyncOperationStatus.Succeeded)
            {
                _entries.Remove(key);
                return false;
            }

            entry.RefCount++;
            asset = entry.Handle.Result as T;
            return asset != null;
        }

        private void RegisterEntry(Key key, AsyncOperationHandle handle)
        {
            var entry = new AssetEntry { Handle = handle, RefCount = 1 };
            _entries[key] = entry;

            if (handle.Result is Object unityObj && unityObj != null)
            {
                _instanceIdToKey[unityObj.GetInstanceID()] = key;
            }
        }

        public T Load<T>(object key, bool suppressErrorLog = false) where T : Object
        {
            if (IsInvalidKey(key))
            {
                if (!suppressErrorLog) CoreLogger.LogError("[ResourcePool] Key is null or empty.");
                return null;
            }

            Key poolKey = new(key, typeof(T));
            if (TryGetCached<T>(poolKey, out var cached))
                return cached;

            try
            {
                var handle = Addressables.LoadAssetAsync<T>(key);
                handle.WaitForCompletion();

                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded)
                {
                    if (handle.IsValid()) Addressables.Release(handle);
                    if (!suppressErrorLog) CoreLogger.LogError($"[ResourcePool] Failed to load asset: {key}");
                    return null;
                }

                RegisterEntry(poolKey, handle);
                return handle.Result;
            }
            catch (Exception e)
            {
                if (!suppressErrorLog) CoreLogger.LogException(e);
                return null;
            }
        }

        public bool TryLoad<T>(object key, out T asset, bool suppressErrorLog = false) where T : Object
        {
            asset = Load<T>(key, suppressErrorLog);
            return asset != null;
        }

        public IEnumerator LoadRoutine<T>(object key, Action<T> onLoaded = null, bool suppressErrorLog = false) where T : Object
        {
            if (IsInvalidKey(key))
            {
                if (!suppressErrorLog) CoreLogger.LogError("[ResourcePool] Key is null or empty.");
                onLoaded?.Invoke(null);
                yield break;
            }

            Key poolKey = new(key, typeof(T));
            if (TryGetCached<T>(poolKey, out var cached))
            {
                onLoaded?.Invoke(cached);
                yield break;
            }

            var handle = Addressables.LoadAssetAsync<T>(key);
            yield return handle;

            if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded)
            {
                if (handle.IsValid()) Addressables.Release(handle);
                if (!suppressErrorLog) CoreLogger.LogError($"[ResourcePool] Failed to load asset: {key}");
                onLoaded?.Invoke(null);
                yield break;
            }

            if (_entries.TryGetValue(poolKey, out var existing))
            {
                // Another load for the same key completed while we yielded
                Addressables.Release(handle);
                existing.RefCount++;
                onLoaded?.Invoke(existing.Handle.Result as T);
                yield break;
            }

            RegisterEntry(poolKey, handle);
            onLoaded?.Invoke(handle.Result);
        }

#if GAMEARCH_UNITASK
        public async UniTask<T> LoadAsync<T>(object key, bool suppressErrorLog = false) where T : Object
        {
            if (IsInvalidKey(key))
            {
                if (!suppressErrorLog) CoreLogger.LogError("[ResourcePool] Key is null or empty.");
                return null;
            }

            Key poolKey = new(key, typeof(T));
            if (TryGetCached<T>(poolKey, out var cached))
                return cached;

            try
            {
                var handle = Addressables.LoadAssetAsync<T>(key);
                await handle.ToUniTask();

                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded)
                {
                    if (handle.IsValid()) Addressables.Release(handle);
                    if (!suppressErrorLog) CoreLogger.LogError($"[ResourcePool] Failed to load asset: {key}");
                    return null;
                }

                if (_entries.TryGetValue(poolKey, out var existing))
                {
                    // Deduplicate concurrent async loads for the same key
                    Addressables.Release(handle);
                    existing.RefCount++;
                    return existing.Handle.Result as T;
                }

                RegisterEntry(poolKey, handle);
                return handle.Result;
            }
            catch (Exception e)
            {
                if (!suppressErrorLog) CoreLogger.LogException(e);
                return null;
            }
        }
#endif

        #endregion

        #region Unload

        public int Unload(Key key, bool suppressErrorLog = false)
        {
            if (key.Obj == null) return -1;
            if (!_entries.TryGetValue(key, out var entry))
            {
                if (!suppressErrorLog) CoreLogger.LogWarning($"[ResourcePool] Key not found in pool: {key}");
                return -1;
            }

            entry.RefCount--;
            if (entry.RefCount > 0)
                return entry.RefCount;

            ReleaseEntry(key, entry);
            return 0;
        }

        public int Unload(Object asset, bool suppressErrorLog = false)
        {
            if (asset == null) return -1;

            int instanceId = asset.GetInstanceID();
            if (!_instanceIdToKey.TryGetValue(instanceId, out var key))
            {
                if (!suppressErrorLog) CoreLogger.LogWarning($"[ResourcePool] Asset is not tracked by pool: {asset.name}");
                return -1;
            }

            return Unload(key, suppressErrorLog);
        }

        public void UnloadAll(Key key)
        {
            if (key.Obj == null) return;
            if (!_entries.TryGetValue(key, out var entry)) return;

            ReleaseEntry(key, entry);
        }

        public void UnloadAll()
        {
            foreach (var kvp in _entries)
            {
                var handle = kvp.Value.Handle;
                if (handle.IsValid())
                {
                    try
                    {
                        Addressables.Release(handle);
                    }
                    catch (Exception e)
                    {
                        CoreLogger.LogError($"[ResourcePool] Addressables.Release failed for {kvp.Key}: {e.Message}");
                    }
                }
            }

            _entries.Clear();
            _instanceIdToKey.Clear();
        }

        private void ReleaseEntry(Key key, AssetEntry entry)
        {
            if (entry.Handle.IsValid())
            {
                if (entry.Handle.Result is Object unityObj && unityObj != null)
                {
                    _instanceIdToKey.Remove(unityObj.GetInstanceID());
                }

                Addressables.Release(entry.Handle);
            }

            _entries.Remove(key);
        }

        #endregion
    }
}
#endif
