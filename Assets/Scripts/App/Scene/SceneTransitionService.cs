using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using SpartaGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpartaGame.App
{
    /// <summary>
    /// BaseScene을 유지한 채 Additive Shell 씬을 순차적으로 언로드·로드하고
    /// LoadingService와 연동해 프리로드 및 진입/이탈 수명주기를 오케스트레이션하는 전환 서비스.
    /// </summary>
    public sealed class SceneTransitionService
    {
        private readonly AppContext _app;
        private readonly CancellationToken _appDestroyToken;

        public bool IsTransitioning { get; private set; }
        public string CurrentSceneName { get; private set; }
        public ISceneEntry CurrentEntry { get; private set; }

        public SceneTransitionService(AppContext app, CancellationToken appDestroyToken = default)
        {
            _app = app ?? throw new ArgumentNullException(nameof(app));
            _appDestroyToken = appDestroyToken;
        }

        public async UniTask<bool> TransitionToAsync(
            string targetSceneName,
            object payload = null,
            CancellationToken ct = default,
            Action<LoadingService> beforeSceneTasks = null,
            string startMessage = "화면을 불러오는 중",
            string completeMessage = "준비 완료!")
        {
            if (string.IsNullOrEmpty(targetSceneName))
            {
                Debug.LogWarning("[SceneTransitionService] Target scene name is null or empty.");
                return false;
            }

            if (IsTransitioning)
            {
                Debug.LogWarning($"[SceneTransitionService] Scene transition already in progress. Ignored: {targetSceneName}");
                return false;
            }

            CancellationToken effectiveCt = ct.CanBeCanceled ? ct : _appDestroyToken;
            IsTransitioning = true;

            try
            {
                _app.LoadingService.Clear();
                beforeSceneTasks?.Invoke(_app.LoadingService);

                if (!string.IsNullOrEmpty(CurrentSceneName))
                {
                    _app.LoadingService.Enqueue("이전 화면을 정리하는 중", async () =>
                    {
                        await UnloadCurrentSceneAsync(effectiveCt);
                    }, weight: 1f);
                }

                _app.LoadingService.Enqueue("씬을 불러오는 중", async () =>
                {
                    await LoadTargetSceneAndEnqueueTasksAsync(targetSceneName, payload, effectiveCt);
                }, weight: 1.5f);

                return await _app.LoadingService.RunAsync(effectiveCt, startMessage, completeMessage);
            }
            finally
            {
                IsTransitioning = false;
            }
        }

        private async UniTask UnloadCurrentSceneAsync(CancellationToken ct)
        {
            if (CurrentEntry != null)
            {
                await CurrentEntry.OnExitAsync(ct);
                CurrentEntry = null;
            }

            string prevSceneName = CurrentSceneName;
            CurrentSceneName = null;

            if (!string.IsNullOrEmpty(prevSceneName))
            {
                var prevScene = SceneManager.GetSceneByName(prevSceneName);
                if (prevScene.IsValid() && prevScene.isLoaded)
                {
                    await SceneManager.UnloadSceneAsync(prevScene).ToUniTask(cancellationToken: ct);
                }
            }
        }

        private async UniTask LoadTargetSceneAndEnqueueTasksAsync(string targetSceneName, object payload, CancellationToken ct)
        {
            await SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Additive).ToUniTask(cancellationToken: ct);
            ct.ThrowIfCancellationRequested();

            var loadedScene = SceneManager.GetSceneByName(targetSceneName);
            if (!loadedScene.IsValid() || !loadedScene.isLoaded)
                throw new InvalidOperationException($"Failed to load additive scene: {targetSceneName}");

            SceneManager.SetActiveScene(loadedScene);

            ISceneEntry entry = FindSceneEntry(loadedScene);
            CurrentSceneName = targetSceneName;
            CurrentEntry = entry;

            if (entry != null)
            {
                entry.RegisterPreloadTasks(_app, _app.LoadingService, payload, ct);
                _app.LoadingService.Enqueue("화면을 준비하는 중", async () =>
                {
                    await entry.OnEnterAsync(_app, payload, ct);
#if UNITY_EDITOR
                    AddressableEditorShaderFix.FixAllShadersInScene();
#endif
                }, weight: 1f);
            }
        }

        private static ISceneEntry FindSceneEntry(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                var entry = roots[i].GetComponentInChildren<ISceneEntry>(true);
                if (entry != null)
                    return entry;
            }
            return null;
        }
    }
}
