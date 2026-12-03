using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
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

        [Header("Scene Anchors")]
        [SerializeField] private Transform partyAnchor;
        [SerializeField] private Transform stageAnchor;
        [SerializeField] private float formationCellSpacing = 1.15f;

        [Header("UI")]
        [SerializeField] private GameUIRoot uiRoot;

        private ResourcePool _resourcePool;
        private TickablePoolHook _tickablePoolHook;

        public GameBalanceConfigSO BalanceConfig => balanceConfig;
        public TickManager TickManager { get; private set; }
        public GameObjectPool ObjectPool { get; private set; }
        public AudioSourcePool AudioPool { get; private set; }
        public CombatVfxController VfxController { get; private set; }
        public GameDataManager DataManager { get; private set; }
        public CurrencyManager CurrencyManager { get; private set; }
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
            TickManager?.Tick(Time.deltaTime);
        }

        private async UniTaskVoid InitializeAsync()
        {
            _resourcePool = new ResourcePool();
            TickManager = new TickManager();
            _tickablePoolHook = new TickablePoolHook(TickManager);
            ObjectPool = new GameObjectPool(_resourcePool, lifecycleHook: _tickablePoolHook);
            AudioPool = new AudioSourcePool(_resourcePool);
            VfxController = new CombatVfxController(ObjectPool);

            DataManager = new GameDataManager();
            CurrencyManager = new CurrencyManager();

            await DataManager.ReadDataAsync(useJson: true);

            if (!DataManager.IsLoaded)
            {
                Debug.LogError("[GameBootstrap] 마스터 데이터 테이블 로드에 실패했습니다.");
                return;
            }

            int rebirthStageId = balanceConfig != null ? balanceConfig.rebirthUnlockStageId : 103;
            int baseSlots = balanceConfig != null ? balanceConfig.initialMaxCompanionSlots : 3;
            int defaultCompanionId = balanceConfig != null ? balanceConfig.defaultCompanionId : 1001;

            StageManager = new StageManager(DataManager, ObjectPool, stageAnchor, rebirthStageId);
            FormationManager = new FormationManager(
                balanceConfig,
                ObjectPool,
                partyAnchor,
                formationCellSpacing,
                () => StageManager?.ActiveMonsters);
            UpgradeManager = new UpgradeManager(DataManager, balanceConfig, CurrencyManager, FormationManager);
            PassiveManager = new PassiveManager(DataManager, CurrencyManager, FormationManager, UpgradeManager, baseSlots, defaultCompanionId);
            RebirthManager = new RebirthManager(
                DataManager,
                balanceConfig,
                CurrencyManager,
                FormationManager,
                PassiveManager,
                () => StageManager != null ? StageManager.CurrentStageId : 101,
                stageId => StageManager?.LoadStage(stageId));

            if (DataManager.Companions.TryGet(defaultCompanionId, out var defaultCompanion))
                FormationManager.SpawnDefaultCompanion(defaultCompanion, level: 1);
            PassiveManager.ApplyAllPassives();

            int startStageId = balanceConfig != null ? balanceConfig.startStageId : 101;
            StageManager.LoadStage(startStageId);

            if (uiRoot != null)
            {
                uiRoot.Initialize(
                    ObjectPool,
                    FormationManager,
                    UpgradeManager,
                    PassiveManager,
                    RebirthManager);
            }

            CurrencyManager.BroadcastAll();
            StageManager.BroadcastCurrentState();

            IsInitialized = true;
            Debug.Log($"[GameBootstrap] 초기화 완료! Stage={StageManager.CurrentStageDisplayName}, Companions={FormationManager.ActiveCompanions.Count}");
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
            AudioPool?.Dispose();
            _tickablePoolHook?.ClearCache();
            TickManager?.Clear();
            _resourcePool?.Dispose();
        }
    }
}
