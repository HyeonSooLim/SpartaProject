using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
using SpartaGame.Audio;
using SpartaGame.Combat;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Formation;
using SpartaGame.Pool;
using SpartaGame.Progression;
using SpartaGame.Stage;
using SpartaGame.UI;
using UnityEngine;

namespace SpartaGame.App
{
    /// <summary>
    /// 씬 진입점. GameDataManager로 마스터 데이터를 로드하고,
    /// ResourcePool을 GameObjectPool/AudioSourcePool 내부에 캡슐화한 뒤
    /// 전투·진형·성장·환생·UI 매니저를 조립하고 초기 상태를 이벤트로 브로드캐스트함.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private GameBalanceConfigSO balanceConfig;
        [SerializeField] private AudioSettingsConfigSO audioSettingsConfig;

        [Header("Scene Anchors")]
        [SerializeField] private Transform partyAnchor;
        [SerializeField] private Transform stageAnchor;
        [SerializeField] private float formationCellSpacing = 1.15f;

        [Header("UI")]
        [SerializeField] private GameUIRoot uiRoot;
        [SerializeField] private float loadingFadeOutDuration = 0.3f;

        [Header("Data")]
        [SerializeField] bool useJsonData = true;

        [Header("Sprite Atlases")]
        [SerializeField] private string[] preloadAtlasKeys = { "UI_Common", "UI_Icons" };
        [SerializeField] private string iconAtlasKey = "UI_Icons";

        private ResourcePool _resourcePool;
        private TickablePoolHook _tickablePoolHook;
        private CancellationToken _destroyToken;

        private int DefaultCompanionId => balanceConfig != null ? balanceConfig.defaultCompanionId : 1001;
        private int StartStageId => balanceConfig != null ? balanceConfig.startStageId : 101;

        public GameBalanceConfigSO BalanceConfig => balanceConfig;
        public TickManager TickManager { get; private set; }
        public SpriteAtlasPool AtlasPool { get; private set; }
        public GameObjectPool ObjectPool { get; private set; }
        public AudioSourcePool AudioPool { get; private set; }
        public AudioManager AudioManager { get; private set; }
        public GameAudioController AudioController { get; private set; }
        public CombatVfxController VfxController { get; private set; }
        public GameDataManager DataManager { get; private set; }
        public CurrencyManager CurrencyManager { get; private set; }
        public LoadingService LoadingService { get; private set; }
        public StageManager StageManager { get; private set; }
        public FormationManager FormationManager { get; private set; }
        public UpgradeManager UpgradeManager { get; private set; }
        public PassiveManager PassiveManager { get; private set; }
        public RebirthManager RebirthManager { get; private set; }
        public IReadOnlyList<CompanionActor> ActiveCompanions => FormationManager?.ActiveCompanions;
        public bool IsInitialized { get; private set; }

        private void Start()
        {
            InitializeAsync().Forget();
        }

        private void Update()
        {
            if (!IsInitialized) return;
            TickManager?.Tick(Time.deltaTime);
        }

        private async UniTaskVoid InitializeAsync()
        {
            _destroyToken = this.GetCancellationTokenOnDestroy();

            try
            {
                _resourcePool = new ResourcePool();
                TickManager = new TickManager();
                _tickablePoolHook = new TickablePoolHook(TickManager);
                ObjectPool = new GameObjectPool(_resourcePool, lifecycleHook: _tickablePoolHook);
                AtlasPool = new SpriteAtlasPool(_resourcePool, defaultAtlasKey: iconAtlasKey);
                AudioPool = new AudioSourcePool(_resourcePool);
                VfxController = new CombatVfxController(ObjectPool);

                DataManager = new GameDataManager();
                CurrencyManager = new CurrencyManager();
                LoadingService = new LoadingService
                {
                    FadeOutDuration = loadingFadeOutDuration
                };

                LoadingService.Enqueue("게임 데이터를 불러오는 중", LoadMasterDataAndBuildManagersAsync, weight: 2f);
                LoadingService.Enqueue("UI 아틀라스를 준비하는 중", PreloadAtlasesAsync, weight: 1.5f);
                LoadingService.Enqueue("동료 리소스를 준비하는 중", PreloadCompanionsAsync, weight: 2.5f);
                LoadingService.Enqueue("스테이지 몬스터를 준비하는 중", PreloadStageAsync, weight: 2f);
                LoadingService.Enqueue("인터페이스를 구성하는 중", PreloadUIAsync, weight: 2.5f);
                LoadingService.Enqueue("사운드 리소스를 준비하는 중", PreloadAudioAsync, weight: 1.5f);
                LoadingService.Enqueue("전투 준비를 마치는 중", SetupWorldAndUIAsync, weight: 1f);

                bool loaded = await LoadingService.RunAsync(_destroyToken, onBeforeFadeOut: () =>
                {
                    IsInitialized = true;
                    if (AudioManager != null && !AudioManager.IsBgmPlaying)
                    {
                        string bgmKey = StageManager?.GetStageBgmSoundKey(StartStageId);
                        if (string.IsNullOrEmpty(bgmKey))
                            bgmKey = audioSettingsConfig != null ? audioSettingsConfig.defaultBgmSoundKey : "BGM_World1";
                        AudioManager.PlayBgmByKey(bgmKey);
                    }
                });
                if (loaded)
                {
                    Debug.Log($"[GameBootstrap] 초기화 완료! Stage={StageManager.CurrentStageDisplayName}, Companions={FormationManager.ActiveCompanions.Count}");

#if UNITY_EDITOR
                    // 에디터에서 테스트할 때만 셰이더 복구 실행
                    AddressableEditorShaderFix.FixAllShadersInScene();
#endif
                }
            }
            catch (OperationCanceledException)
            {
                // 씬 종료/파괴 시 정상 취소
            }
        }

        private async UniTask LoadMasterDataAndBuildManagersAsync()
        {
            GameDataManager.IsJsonLoaded = useJsonData;
            await DataManager.ReadDataAsync(GameDataManager.IsJsonLoaded);
            _destroyToken.ThrowIfCancellationRequested();

            if (!DataManager.IsLoaded)
                throw new InvalidOperationException("게임 데이터를 불러오지 못했습니다.");

            int rebirthStageId = balanceConfig != null ? balanceConfig.rebirthUnlockStageId : 103;
            int baseSlots = balanceConfig != null ? balanceConfig.initialMaxCompanionSlots : 3;

            AudioManager = new AudioManager(AudioPool, DataManager.Sounds, audioSettingsConfig);
            string defaultAttackKey = audioSettingsConfig != null ? audioSettingsConfig.defaultAttackSoundKey : "SFX_Attack_Default";
            AudioController = new GameAudioController(
                AudioManager,
                defaultAttackKey,
                companionId => DataManager.Companions.TryGet(companionId, out var c) ? c.AttackSoundKey : null);

            StageManager = new StageManager(DataManager, ObjectPool, stageAnchor, rebirthStageId);
            FormationManager = new FormationManager(
                balanceConfig,
                ObjectPool,
                AtlasPool,
                partyAnchor,
                formationCellSpacing,
                () => StageManager?.ActiveMonsters);
            UpgradeManager = new UpgradeManager(DataManager, balanceConfig, CurrencyManager, FormationManager);
            PassiveManager = new PassiveManager(DataManager, CurrencyManager, FormationManager, UpgradeManager, baseSlots, DefaultCompanionId);
            RebirthManager = new RebirthManager(
                DataManager,
                balanceConfig,
                CurrencyManager,
                FormationManager,
                PassiveManager,
                () => StageManager != null ? StageManager.CurrentStageId : 101,
                stageId => StageManager?.LoadStage(stageId));
        }

        private UniTask PreloadAtlasesAsync()
        {
            return AtlasPool != null
                ? AtlasPool.PreloadAtlasesAsync(preloadAtlasKeys, _destroyToken)
                : UniTask.CompletedTask;
        }

        private UniTask PreloadCompanionsAsync()
        {
            return FormationManager.PreloadInitialAssetsAsync(DataManager, DefaultCompanionId, _destroyToken);
        }

        private UniTask PreloadStageAsync()
        {
            return StageManager.PreloadStageAsync(StartStageId, _destroyToken);
        }

        private UniTask PreloadUIAsync()
        {
            return uiRoot != null
                ? ObjectPool.PreloadPrefabsAsync(uiRoot.GetPrefabAddresses(), _destroyToken)
                : UniTask.CompletedTask;
        }

        private UniTask PreloadAudioAsync()
        {
            if (AudioManager == null)
                return UniTask.CompletedTask;

            var keys = new List<string>(10);
            var uiKeys = AudioManager.AllUiSoundKeys;
            for (int i = 0; i < uiKeys.Count; i++)
                keys.Add(uiKeys[i]);

            string startBgmKey = StageManager?.GetStageBgmSoundKey(StartStageId);
            if (string.IsNullOrEmpty(startBgmKey))
                startBgmKey = audioSettingsConfig != null ? audioSettingsConfig.defaultBgmSoundKey : "BGM_World1";
            if (!string.IsNullOrEmpty(startBgmKey))
                keys.Add(startBgmKey);

            if (DataManager != null && DataManager.Companions.TryGet(DefaultCompanionId, out var defaultCompanion) &&
                !string.IsNullOrEmpty(defaultCompanion.AttackSoundKey))
            {
                keys.Add(defaultCompanion.AttackSoundKey);
            }

            string defaultAttackKey = audioSettingsConfig != null ? audioSettingsConfig.defaultAttackSoundKey : "SFX_Attack_Default";
            if (!string.IsNullOrEmpty(defaultAttackKey))
                keys.Add(defaultAttackKey);

            return AudioManager.PreloadSoundKeysAsync(keys, _destroyToken);
        }

        private async UniTask SetupWorldAndUIAsync()
        {
            if (DataManager.Companions.TryGet(DefaultCompanionId, out var defaultCompanion))
                FormationManager.SpawnDefaultCompanion(defaultCompanion, level: 1);
            PassiveManager.ApplyAllPassives();

            StageManager.LoadStage(StartStageId);
            await UniTask.NextFrame(_destroyToken);

            if (uiRoot != null)
            {
                uiRoot.Initialize(
                    ObjectPool,
                    AtlasPool,
                    FormationManager,
                    UpgradeManager,
                    PassiveManager,
                    RebirthManager);
            }

            CurrencyManager.BroadcastAll();
            StageManager.BroadcastCurrentState();
        }

        private void OnDestroy()
        {
            if (uiRoot != null)
                uiRoot.DisposeControllers();
            PassiveManager?.Dispose();
            CurrencyManager?.Dispose();
            VfxController?.Dispose();
            StageManager?.ClearCurrentMonsters();
            FormationManager?.ClearAllCompanions();
            ObjectPool?.Dispose();
            AtlasPool?.Dispose();
            AudioController?.Dispose();
            AudioManager?.Dispose();
            AudioPool?.Dispose();
            _tickablePoolHook?.ClearCache();
            TickManager?.Clear();
            _resourcePool?.Dispose();
        }
    }
}
