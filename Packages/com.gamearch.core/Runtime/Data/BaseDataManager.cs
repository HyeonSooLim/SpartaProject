#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Cysharp.Threading.Tasks;
using GameArch.Utilities;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace GameArch.Data
{
    /// <summary>
    /// Reusable base DataManager using a declarative table loader registry.
    /// Guarantees Addressables handle release via try/finally and avoids thread-safety issues.
    /// </summary>
    public abstract class BaseDataManager
    {
        public const string UseJsonDataPrefKey = "GameArch_UseJsonData";

        private readonly Dictionary<string, Func<string, UniTask>> _jsonLoaders = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<byte[], UniTask>> _binaryLoaders = new(StringComparer.Ordinal);

        /// <summary>
        /// 에디터에서 GAMEARCH_MESSAGEPACK 활성 시 DeviceRepository 설정을 따르고(기본 true),
        /// 실기 빌드에서는 GAMEARCH_MESSAGEPACK 활성이면 false(MessagePack), 비활성이면 true(JSON)를 반환함.
        /// </summary>
        public static bool UseJsonData
        {
            get
            {
#if GAMEARCH_MESSAGEPACK
#if UNITY_EDITOR
                return DeviceRepository.LoadBool(UseJsonDataPrefKey, defaultValue: true);
#else
                return false;
#endif
#else
                return true;
#endif
            }
            set
            {
#if GAMEARCH_MESSAGEPACK && UNITY_EDITOR
                DeviceRepository.SaveBool(UseJsonDataPrefKey, value);
#endif
            }
        }

        public bool IsLoaded { get; private set; }

        protected virtual string JsonLabel => "JsonData";
        protected virtual string MessagePackLabel => "MessagePackData";

        protected void RegisterTable(
            string tableName,
            Func<byte[], UniTask> binaryLoader,
            Func<string, UniTask> jsonLoader = null)
        {
            if (binaryLoader != null)
                _binaryLoaders[tableName] = binaryLoader;
            if (jsonLoader != null)
                _jsonLoaders[tableName] = jsonLoader;
        }

        protected abstract void RegisterTables();

        protected virtual UniTask PostLoadDataAsync() => UniTask.CompletedTask;

        public UniTask ReadDataAsync() => ReadDataAsync(UseJsonData);

        public virtual UniTask ReadDataAsync(bool useJson = false)
        {
            return useJson ? LoadAllJsonsAsync() : LoadAllMessagePackAsync();
        }

        public async UniTask LoadAllJsonsAsync()
        {
            EnsureRegistered();

            var locationsHandle = Addressables.LoadResourceLocationsAsync(JsonLabel, typeof(TextAsset));
            try
            {
                var locations = await locationsHandle;
                if (locations == null || locations.Count == 0)
                {
                    CoreLogger.LogWarning($"[BaseDataManager] No assets found for label '{JsonLabel}'.");
                    return;
                }

                var assetsHandle = Addressables.LoadAssetsAsync<TextAsset>(locations, null);
                try
                {
                    var textAssets = await assetsHandle;
                    await LoadJsonTextAssetsAsync(textAssets);
                    await PostLoadDataAsync();
                    IsLoaded = true;
                }
                finally
                {
                    if (assetsHandle.IsValid())
                        Addressables.Release(assetsHandle);
                }
            }
            finally
            {
                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }
        }

        public async UniTask LoadAllMessagePackAsync()
        {
            EnsureRegistered();

            var locationsHandle = Addressables.LoadResourceLocationsAsync(MessagePackLabel, typeof(TextAsset));
            try
            {
                var locations = await locationsHandle;
                if (locations == null || locations.Count == 0)
                {
                    CoreLogger.LogWarning($"[BaseDataManager] No assets found for label '{MessagePackLabel}'.");
                    return;
                }

                var assetsHandle = Addressables.LoadAssetsAsync<TextAsset>(locations, null);
                try
                {
                    var textAssets = await assetsHandle;
                    await LoadMessagePackAssetsAsync(textAssets);
                    await PostLoadDataAsync();
                    IsLoaded = true;
                }
                finally
                {
                    if (assetsHandle.IsValid())
                        Addressables.Release(assetsHandle);
                }
            }
            finally
            {
                if (locationsHandle.IsValid())
                    Addressables.Release(locationsHandle);
            }
        }

        private void EnsureRegistered()
        {
            if (_binaryLoaders.Count == 0 && _jsonLoaders.Count == 0)
                RegisterTables();
        }

        private async UniTask LoadJsonTextAssetsAsync(IList<TextAsset> textAssets)
        {
            var stopwatch = Stopwatch.StartNew();
            var tasks = new List<UniTask>(textAssets.Count);

            for (int i = 0; i < textAssets.Count; i++)
            {
                var asset = textAssets[i];
                if (asset == null || !_jsonLoaders.TryGetValue(asset.name, out var loader))
                    continue;

                string jsonText = asset.text;
                tasks.Add(UniTask.RunOnThreadPool(() => loader(jsonText)));
            }

            await UniTask.WhenAll(tasks);
            await UniTask.SwitchToMainThread();
            CoreLogger.Log($"[BaseDataManager] Loaded JSON tables in {stopwatch.ElapsedMilliseconds} ms");
        }

        private async UniTask LoadMessagePackAssetsAsync(IList<TextAsset> textAssets)
        {
            var stopwatch = Stopwatch.StartNew();
            var tasks = new List<UniTask>(textAssets.Count);

            for (int i = 0; i < textAssets.Count; i++)
            {
                var asset = textAssets[i];
                if (asset == null || !_binaryLoaders.TryGetValue(asset.name, out var loader))
                    continue;

                byte[] bytes = asset.bytes;
                tasks.Add(UniTask.RunOnThreadPool(() => loader(bytes)));
            }

            await UniTask.WhenAll(tasks);
            await UniTask.SwitchToMainThread();
            CoreLogger.Log($"[BaseDataManager] Loaded MessagePack tables in {stopwatch.ElapsedMilliseconds} ms");
        }
    }
}
#endif
