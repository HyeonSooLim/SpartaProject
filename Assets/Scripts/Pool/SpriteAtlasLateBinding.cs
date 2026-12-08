// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:RUNTIME-LOADER]
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using GameArch.Utilities;

#if UNITY_ADDRESSABLES
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

namespace SpartaGame.Pool
{
    /// <summary>
    /// BeforeSceneLoad 시점에 SpriteAtlasManager.atlasRequested를 구독하는 Late-Binding 안전망.
    /// 1) 프리로드된 SpriteAtlasPool 히트 시 즉시 동기 바인딩,
    /// 2) 미로드 아틀라스는 Addressables 비동기 로드를 중복 요청 없이 병합 처리,
    /// 3) 비동기 바인딩 완료 시 활성 UGUI Image를 SetAllDirty()로 강제 갱신해 흰 사각형 고착을 방지함.
    /// </summary>
    public static class SpriteAtlasLateBinding
    {
        private static readonly List<SpriteAtlasPool> _activePools = new();
        private static bool _isRegistered;

#if UNITY_ADDRESSABLES
        private static readonly Dictionary<string, AsyncOperationHandle<SpriteAtlas>> _fallbackHandles =
            new(StringComparer.Ordinal);
        private static readonly Dictionary<string, Action<SpriteAtlas>> _pendingCallbacks =
            new(StringComparer.Ordinal);
#endif

        public static Func<string, string> TagToAddressResolver { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            UnregisterCallbacks();
            ReleaseFallbackHandles();
            _activePools.Clear();
            TagToAddressResolver = null;
            _isRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeBeforeSceneLoad()
        {
            RegisterCallbacks();
        }

        public static void AttachPool(SpriteAtlasPool pool)
        {
            if (pool != null && !_activePools.Contains(pool))
                _activePools.Add(pool);
            if (!_isRegistered)
                RegisterCallbacks();
        }

        public static void DetachPool(SpriteAtlasPool pool)
        {
            if (pool != null)
                _activePools.Remove(pool);
        }

        private static void RegisterCallbacks()
        {
            SpriteAtlasManager.atlasRequested -= OnAtlasRequested;
            SpriteAtlasManager.atlasRequested += OnAtlasRequested;

            SpriteAtlasManager.atlasRegistered -= OnAtlasRegistered;
            SpriteAtlasManager.atlasRegistered += OnAtlasRegistered;

            Application.quitting -= OnApplicationQuitting;
            Application.quitting += OnApplicationQuitting;

            _isRegistered = true;
        }

        private static void UnregisterCallbacks()
        {
            SpriteAtlasManager.atlasRequested -= OnAtlasRequested;
            SpriteAtlasManager.atlasRegistered -= OnAtlasRegistered;
            Application.quitting -= OnApplicationQuitting;
            _isRegistered = false;
        }

        private static void OnApplicationQuitting()
        {
            UnregisterCallbacks();
            ReleaseFallbackHandles();
            _activePools.Clear();
        }

        private static void OnAtlasRequested(string tag, Action<SpriteAtlas> callback)
        {
            if (string.IsNullOrEmpty(tag) || callback == null)
                return;

            // 1. Preload-First 다중 풀 캐시 히트 시 즉시 동기 바인딩
            for (int i = 0; i < _activePools.Count; i++)
            {
                var pool = _activePools[i];
                if (pool != null && pool.TryGetAtlas(tag, out var pooledAtlas))
                {
                    callback.Invoke(pooledAtlas);
                    return;
                }
            }

#if UNITY_ADDRESSABLES
            // 2. 기존 Fallback 캐시 히트 시 즉시 바인딩
            if (_fallbackHandles.TryGetValue(tag, out var cachedHandle))
            {
                if (cachedHandle.IsValid() && cachedHandle.IsDone)
                {
                    if (cachedHandle.Status == AsyncOperationStatus.Succeeded && cachedHandle.Result != null)
                    {
                        callback.Invoke(cachedHandle.Result);
                        return;
                    }

                    _fallbackHandles.Remove(tag);
                    Addressables.Release(cachedHandle);
                }
                else if (!cachedHandle.IsValid())
                {
                    _fallbackHandles.Remove(tag);
                }
            }

            // 3. 동일 tag 비동기 로드가 이미 진행 중이면 중복 콜백 누적 방지(1회 Register 보장)
            if (_pendingCallbacks.ContainsKey(tag))
                return;

            // 4. 비동기 Fallback 로드 + 완료 후 UGUI 강제 갱신
            _pendingCallbacks[tag] = callback;
            string address = TagToAddressResolver != null ? TagToAddressResolver(tag) : tag;
            var loadHandle = Addressables.LoadAssetAsync<SpriteAtlas>(address);
            _fallbackHandles[tag] = loadHandle;
            loadHandle.Completed += handle => OnFallbackLoadCompleted(tag, handle);
#else
            CoreLogger.LogError($"[SpriteAtlasLateBinding] Addressables package not installed. Cannot load atlas: {tag}");
#endif
        }

#if UNITY_ADDRESSABLES
        private static void OnFallbackLoadCompleted(string tag, AsyncOperationHandle<SpriteAtlas> handle)
        {
            _pendingCallbacks.Remove(tag, out var callback);

            if (handle.IsValid() && handle.Status == AsyncOperationStatus.Succeeded && handle.Result != null)
            {
                var atlas = handle.Result;
                callback?.Invoke(atlas);
                RefreshDirtyImages(atlas);
                return;
            }

            CoreLogger.LogError($"[SpriteAtlasLateBinding] Failed to load SpriteAtlas via Addressables: {tag}");
            _fallbackHandles.Remove(tag);
            if (handle.IsValid())
                Addressables.Release(handle);
        }
#endif

        private static void RefreshDirtyImages(SpriteAtlas atlas)
        {
            if (atlas == null) return;

            var images = Object.FindObjectsByType<Image>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img != null && img.sprite != null && atlas.CanBindTo(img.sprite))
                    img.SetAllDirty();
            }
        }

        private static void OnAtlasRegistered(SpriteAtlas atlas)
        {
            // 필요 시 디버그 추적용 훅
            CoreLogger.Log($"[SpriteAtlasLateBinding] OnAtlasRegistered: {atlas.name}");
        }

        private static void ReleaseFallbackHandles()
        {
#if UNITY_ADDRESSABLES
            foreach (var handle in _fallbackHandles.Values)
            {
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            _fallbackHandles.Clear();
            _pendingCallbacks.Clear();
#endif
        }
    }
}
