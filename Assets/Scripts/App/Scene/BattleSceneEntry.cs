using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using SpartaGame.Audio;
using SpartaGame.Combat;
using SpartaGame.Core;
using SpartaGame.Formation;
using SpartaGame.Progression;
using SpartaGame.Stage;
using SpartaGame.UI;
using UnityEngine;

namespace SpartaGame.App
{
    /// <summary>
    /// BattleScene의 Additive 수명주기를 담당하는 진입점.
    /// 씬 전용 풀·TickManager·전투 매니저·UI·배경을 조립하고 이탈 시 일괄 해제함.
    /// </summary>
    public sealed class BattleSceneEntry : SceneEntryBase
    {
        [Header("Scene Anchors")]
        [SerializeField] private Transform partyAnchor;
        [SerializeField] private Transform stageAnchor;
        [SerializeField] private float formationCellSpacing = 1.15f;

        [Header("UI")]
        [SerializeField] private GameUIRoot uiRoot;

        [Header("Scene Assets")]
        [SerializeField] private string[] sceneAtlasKeys = { "UI_Icons" };
        [SerializeField] private string backgroundPrefabAddress =
            "Assets/AddressableResources/Prefabs/Environment/Background_GrassMeadow.prefab";

        private GameObject _spawnedBackground;

        protected override bool UseTickManager => true;

        public GameAudioController AudioController { get; private set; }
        public CombatVfxController VfxController { get; private set; }
        public CurrencyManager CurrencyManager { get; private set; }
        public StageManager StageManager { get; private set; }
        public FormationManager FormationManager { get; private set; }
        public UpgradeManager UpgradeManager { get; private set; }
        public PassiveManager PassiveManager { get; private set; }
        public RebirthManager RebirthManager { get; private set; }

        private int DefaultCompanionId => App?.BalanceConfig != null ? App.BalanceConfig.defaultCompanionId : 1001;
        private int StartStageId => App?.BalanceConfig != null ? App.BalanceConfig.startStageId : 101;

        protected override void OnRegisterPreloadTasks(
            AppContext app,
            LoadingService loading,
            object payload,
            CancellationToken ct)
        {
            loading.Enqueue("전투 매니저를 준비하는 중", () => BuildBattleManagers(app), weight: 1f);
            loading.Enqueue("전투 아틀라스를 준비하는 중", () => PreloadSceneAtlasesAsync(ct), weight: 1.5f);
            loading.Enqueue("배경 및 동료 리소스를 준비하는 중", () => PreloadEnvironmentAndCompanionsAsync(app, ct), weight: 2.5f);
            loading.Enqueue("스테이지 몬스터를 준비하는 중", () => PreloadStageAsync(ct), weight: 2f);
            loading.Enqueue("전투 인터페이스를 구성하는 중", () => PreloadUIAsync(ct), weight: 2.5f);
            loading.Enqueue("전투 사운드를 준비하는 중", () => PreloadBattleAudioAsync(app, ct), weight: 1f);
        }

        private void BuildBattleManagers(AppContext app)
        {
            var dataManager = app.DataManager;
            var balanceConfig = app.BalanceConfig;
            var audioConfig = app.AudioSettingsConfig;

            int rebirthStageId = balanceConfig != null ? balanceConfig.rebirthUnlockStageId : 103;
            int baseSlots = balanceConfig != null ? balanceConfig.initialMaxCompanionSlots : 3;

            CurrencyManager = new CurrencyManager();
            VfxController = new CombatVfxController(SceneObjectPool);

            string defaultAttackKey = audioConfig != null ? audioConfig.defaultAttackSoundKey : "SFX_Attack_Default";
            AudioController = new GameAudioController(
                app.AudioManager,
                defaultAttackKey,
                companionId => dataManager.Companions.TryGet(companionId, out var c) ? c.AttackSoundKey : null);

            StageManager = new StageManager(dataManager, SceneObjectPool, stageAnchor, rebirthStageId);
            FormationManager = new FormationManager(
                balanceConfig,
                SceneObjectPool,
                SceneAtlasPool,
                partyAnchor,
                formationCellSpacing,
                () => StageManager?.ActiveMonsters);
            UpgradeManager = new UpgradeManager(dataManager, balanceConfig, CurrencyManager, FormationManager);
            PassiveManager = new PassiveManager(dataManager, CurrencyManager, FormationManager, UpgradeManager, baseSlots, DefaultCompanionId);
            RebirthManager = new RebirthManager(
                dataManager,
                balanceConfig,
                CurrencyManager,
                FormationManager,
                PassiveManager,
                () => StageManager != null ? StageManager.CurrentStageId : 101,
                stageId => StageManager?.LoadStage(stageId));
        }

        private UniTask PreloadSceneAtlasesAsync(CancellationToken ct)
        {
            return SceneAtlasPool != null
                ? SceneAtlasPool.PreloadAtlasesAsync(sceneAtlasKeys, ct)
                : UniTask.CompletedTask;
        }

        private async UniTask PreloadEnvironmentAndCompanionsAsync(AppContext app, CancellationToken ct)
        {
            if (!string.IsNullOrEmpty(backgroundPrefabAddress))
                await SceneObjectPool.PreloadPrefabAsync(backgroundPrefabAddress);

            ct.ThrowIfCancellationRequested();

            if (FormationManager != null)
                await FormationManager.PreloadInitialAssetsAsync(app.DataManager, DefaultCompanionId, ct);
        }

        private UniTask PreloadStageAsync(CancellationToken ct)
        {
            return StageManager != null
                ? StageManager.PreloadStageAsync(StartStageId, ct)
                : UniTask.CompletedTask;
        }

        private UniTask PreloadUIAsync(CancellationToken ct)
        {
            return uiRoot != null
                ? SceneObjectPool.PreloadPrefabsAsync(uiRoot.GetPrefabAddresses(), ct)
                : UniTask.CompletedTask;
        }

        private UniTask PreloadBattleAudioAsync(AppContext app, CancellationToken ct)
        {
            if (app.AudioManager == null)
                return UniTask.CompletedTask;

            var keys = new List<string>(4);
            string startBgmKey = StageManager?.GetStageBgmSoundKey(StartStageId);
            if (string.IsNullOrEmpty(startBgmKey))
                startBgmKey = app.AudioSettingsConfig != null ? app.AudioSettingsConfig.defaultBgmSoundKey : "BGM_World1";
            if (!string.IsNullOrEmpty(startBgmKey))
                keys.Add(startBgmKey);

            if (app.DataManager != null &&
                app.DataManager.Companions.TryGet(DefaultCompanionId, out var defaultCompanion) &&
                !string.IsNullOrEmpty(defaultCompanion.AttackSoundKey))
            {
                keys.Add(defaultCompanion.AttackSoundKey);
            }

            string defaultAttackKey = app.AudioSettingsConfig != null
                ? app.AudioSettingsConfig.defaultAttackSoundKey
                : "SFX_Attack_Default";
            if (!string.IsNullOrEmpty(defaultAttackKey))
                keys.Add(defaultAttackKey);

            return app.AudioManager.PreloadSoundKeysAsync(keys, ct);
        }

        protected override async UniTask OnSceneEnterAsync(AppContext app, object payload, CancellationToken ct)
        {
            if (!string.IsNullOrEmpty(backgroundPrefabAddress))
                _spawnedBackground = SceneObjectPool.Rent(backgroundPrefabAddress, new Vector3(0f, 0.3f, 0f), Quaternion.identity, transform);

            if (app.DataManager.Companions.TryGet(DefaultCompanionId, out var defaultCompanion))
                FormationManager.SpawnDefaultCompanion(defaultCompanion, level: 1);

            PassiveManager.ApplyAllPassives();
            StageManager.LoadStage(StartStageId);
            await UniTask.NextFrame(ct);

            if (uiRoot != null)
            {
                uiRoot.Initialize(
                    SceneObjectPool,
                    SceneAtlasPool,
                    FormationManager,
                    UpgradeManager,
                    PassiveManager,
                    RebirthManager,
                    tickManager: TickManager,
                    returnToTitleAction: () => app.SceneTransition.TransitionToAsync(SceneNames.Title).Forget());
            }

            CurrencyManager.BroadcastAll();
            StageManager.BroadcastCurrentState();

            if (app.AudioManager != null)
            {
                string bgmKey = StageManager?.GetStageBgmSoundKey(StartStageId);
                if (string.IsNullOrEmpty(bgmKey))
                    bgmKey = app.AudioSettingsConfig != null ? app.AudioSettingsConfig.defaultBgmSoundKey : "BGM_World1";
                if (!string.IsNullOrEmpty(bgmKey) &&
                    (!app.AudioManager.IsBgmPlaying ||
                     !string.Equals(app.AudioManager.CurrentBgmSoundKey, bgmKey, StringComparison.Ordinal)))
                {
                    app.AudioManager.PlayBgmByKey(bgmKey);
                }
            }

            Debug.Log($"[BattleSceneEntry] 전투 진입 완료! Stage={StageManager.CurrentStageDisplayName}, Companions={FormationManager.ActiveCompanions.Count}");
        }

        protected override UniTask OnSceneExitAsync(CancellationToken ct)
        {
            CleanupBattleManagers();
            return UniTask.CompletedTask;
        }

        protected override void OnDestroy()
        {
            CleanupBattleManagers();
            base.OnDestroy();
        }

        private void CleanupBattleManagers()
        {
            if (uiRoot != null)
                uiRoot.DisposeControllers();

            PassiveManager?.Dispose();
            PassiveManager = null;

            CurrencyManager?.Dispose();
            CurrencyManager = null;

            VfxController?.Dispose();
            VfxController = null;

            AudioController?.Dispose();
            AudioController = null;

            StageManager?.ClearCurrentMonsters();
            StageManager = null;

            FormationManager?.ClearAllCompanions();
            FormationManager = null;

            UpgradeManager = null;
            RebirthManager = null;

            if (_spawnedBackground != null)
            {
                if (SceneObjectPool != null)
                    SceneObjectPool.Return(_spawnedBackground);
                else
                    Destroy(_spawnedBackground);
                _spawnedBackground = null;
            }
        }
    }
}
