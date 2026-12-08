using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
using SpartaGame.Core;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.App
{
    /// <summary>
    /// Additive 씬 진입점의 공통 기반 클래스.
    /// 씬 전용 ResourcePool, SpriteAtlasPool, GameObjectPool 및 선택적 TickManager의 생성·정리를 자동 관리함.
    /// </summary>
    public abstract class SceneEntryBase : MonoBehaviour, ISceneEntry
    {
        private TickablePoolHook _tickablePoolHook;
        private Transform _poolRoot;
        private bool _scopeInitialized;
        private bool _scopeDisposed;

        protected virtual bool UseTickManager => false;

        public virtual string SceneDisplayName => gameObject.scene.name;
        public ResourcePool SceneResourcePool { get; private set; }
        public SpriteAtlasPool SceneAtlasPool { get; private set; }
        public GameObjectPool SceneObjectPool { get; private set; }
        public TickManager TickManager { get; private set; }
        public bool IsEntered { get; private set; }

        protected AppContext App { get; private set; }

        public void RegisterPreloadTasks(AppContext app, LoadingService loading, object payload, CancellationToken ct)
        {
            App = app;
            EnsureSceneScopeInitialized();
            OnRegisterPreloadTasks(app, loading, payload, ct);
        }

        public async UniTask OnEnterAsync(AppContext app, object payload, CancellationToken ct)
        {
            App = app;
            EnsureSceneScopeInitialized();
            await OnSceneEnterAsync(app, payload, ct);
            IsEntered = true;
        }

        public async UniTask OnExitAsync(CancellationToken ct)
        {
            IsEntered = false;
            await OnSceneExitAsync(ct);
            DisposeSceneScope();
        }

        protected virtual void OnRegisterPreloadTasks(
            AppContext app,
            LoadingService loading,
            object payload,
            CancellationToken ct)
        {
        }

        protected virtual UniTask OnSceneEnterAsync(AppContext app, object payload, CancellationToken ct)
            => UniTask.CompletedTask;

        protected virtual UniTask OnSceneExitAsync(CancellationToken ct)
            => UniTask.CompletedTask;

        protected virtual void Update()
        {
            if (IsEntered && TickManager != null)
                TickManager.Tick(Time.deltaTime);
        }

        protected virtual void OnDestroy()
        {
            IsEntered = false;
            DisposeSceneScope();
        }

        private void EnsureSceneScopeInitialized()
        {
            if (_scopeInitialized)
                return;

            _scopeInitialized = true;
            _scopeDisposed = false;

            SceneResourcePool = new ResourcePool();
            SceneAtlasPool = new SpriteAtlasPool(SceneResourcePool);

            if (UseTickManager)
            {
                TickManager = new TickManager();
                _tickablePoolHook = new TickablePoolHook(TickManager);
            }

            var poolRootGo = new GameObject($"[{GetType().Name}_Pool]");
            poolRootGo.transform.SetParent(transform, false);
            _poolRoot = poolRootGo.transform;

            SceneObjectPool = new GameObjectPool(SceneResourcePool, _poolRoot, _tickablePoolHook);
        }

        private void DisposeSceneScope()
        {
            if (!_scopeInitialized || _scopeDisposed)
                return;

            _scopeDisposed = true;

            SceneObjectPool?.Dispose();
            SceneObjectPool = null;

            SceneAtlasPool?.Dispose();
            SceneAtlasPool = null;

            _tickablePoolHook?.ClearCache();
            _tickablePoolHook = null;

            TickManager?.Clear();
            TickManager = null;

            SceneResourcePool?.Dispose();
            SceneResourcePool = null;

            if (_poolRoot != null)
            {
                Destroy(_poolRoot.gameObject);
                _poolRoot = null;
            }
        }
    }
}
