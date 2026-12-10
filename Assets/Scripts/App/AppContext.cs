using System;
using GameArch.Audio;
using GameArch.Core;
using GameArch.Pool;
using SpartaGame.Audio;
using SpartaGame.Core;
using SpartaGame.Data;

namespace SpartaGame.App
{
    /// <summary>
    /// BaseScene에 상주하며 모든 Additive 씬이 공유하는 전역 서비스 컨테이너.
    /// </summary>
    public sealed class AppContext
    {
        public ResourcePool GlobalResourcePool { get; }
        public SpriteAtlasPool GlobalAtlasPool { get; }
        public AudioSourcePool AudioPool { get; }
        public GameDataManager DataManager { get; }
        public LoadingService LoadingService { get; }
        public SceneTransitionService SceneTransition { get; }
        public GameBalanceConfigSO BalanceConfig { get; }
        public AudioSettingsConfigSO AudioSettingsConfig { get; }
        public AudioManager AudioManager { get; private set; }
        public GameAudioController AudioController { get; private set; }

        public AppContext(
            ResourcePool globalResourcePool,
            SpriteAtlasPool globalAtlasPool,
            AudioSourcePool audioPool,
            GameDataManager dataManager,
            LoadingService loadingService,
            GameBalanceConfigSO balanceConfig,
            AudioSettingsConfigSO audioSettingsConfig,
            System.Threading.CancellationToken appDestroyToken)
        {
            GlobalResourcePool = globalResourcePool ?? throw new ArgumentNullException(nameof(globalResourcePool));
            GlobalAtlasPool = globalAtlasPool ?? throw new ArgumentNullException(nameof(globalAtlasPool));
            AudioPool = audioPool ?? throw new ArgumentNullException(nameof(audioPool));
            DataManager = dataManager ?? throw new ArgumentNullException(nameof(dataManager));
            LoadingService = loadingService ?? throw new ArgumentNullException(nameof(loadingService));
            BalanceConfig = balanceConfig;
            AudioSettingsConfig = audioSettingsConfig;
            SceneTransition = new SceneTransitionService(this, appDestroyToken);
        }

        internal void SetAudioManager(AudioManager audioManager)
        {
            AudioManager = audioManager;
        }

        internal void SetAudioController(GameAudioController audioController)
        {
            AudioController = audioController;
        }
    }
}
