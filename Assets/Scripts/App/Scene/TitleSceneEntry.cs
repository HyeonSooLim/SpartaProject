using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using SpartaGame.Core;
using SpartaGame.UI;
using UnityEngine;

namespace SpartaGame.App
{
    /// <summary>
    /// TitleScene의 Additive 수명주기를 담당하는 진입점.
    /// 타이틀 UI 프리팹을 프리로드하고 시작 버튼 클릭 시 BattleScene으로 전환함.
    /// </summary>
    public sealed class TitleSceneEntry : SceneEntryBase
    {
        [Header("UI")]
        [SerializeField] private TitleUIRoot titleUIRoot;

        protected override void OnRegisterPreloadTasks(
            AppContext app,
            LoadingService loading,
            object payload,
            CancellationToken ct)
        {
            if (titleUIRoot == null) return;

            loading.Enqueue(
                "타이틀 인터페이스를 구성하는 중",
                () => SceneObjectPool.PreloadPrefabsAsync(titleUIRoot.GetPrefabAddresses(), ct),
                weight: 1f);
        }

        protected override UniTask OnSceneEnterAsync(AppContext app, object payload, CancellationToken ct)
        {
            if (titleUIRoot != null)
            {
                titleUIRoot.Initialize(
                    SceneObjectPool,
                    onStartGame: () => app.SceneTransition.TransitionToAsync(SceneNames.Battle).Forget());
            }

            if (app.AudioManager != null)
            {
                string defaultBgmKey = app.AudioManager.Settings.DefaultBgmSoundKey;
                if (!app.AudioManager.IsBgmPlaying ||
                    !string.Equals(app.AudioManager.CurrentBgmSoundKey, defaultBgmKey, StringComparison.Ordinal))
                {
                    app.AudioManager.PlayDefaultBgm();
                }
            }

            return UniTask.CompletedTask;
        }

        protected override UniTask OnSceneExitAsync(CancellationToken ct)
        {
            if (titleUIRoot != null)
                titleUIRoot.DisposeControllers();
            return UniTask.CompletedTask;
        }

        protected override void OnDestroy()
        {
            if (titleUIRoot != null)
                titleUIRoot.DisposeControllers();
            base.OnDestroy();
        }
    }
}
