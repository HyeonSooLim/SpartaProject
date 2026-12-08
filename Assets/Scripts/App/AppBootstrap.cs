using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameArch.Pool;
using SpartaGame.Audio;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Pool;
using UnityEngine;

namespace SpartaGame.App
{
    /// <summary>
    /// BaseScene에 상주하며 전역 서비스(데이터·오디오·공용 아틀라스·로딩·씬 전환)를 초기화하고
    /// 첫 Additive 씬(TitleScene)으로 진입하는 앱 부트스트래퍼.
    /// </summary>
    public sealed class AppBootstrap : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private GameBalanceConfigSO balanceConfig;
        [SerializeField] private AudioSettingsConfigSO audioSettingsConfig;

        [Header("Scene Flow")]
        [SerializeField] private string initialSceneName = SceneNames.Title;
        [SerializeField] private float loadingFadeOutDuration = 0.3f;

        [Header("Data")]
        [SerializeField] private bool useJsonData = true;

        [Header("Global Sprite Atlases")]
        [SerializeField] private string[] globalAtlasKeys = { "UI_Common" };

        private ResourcePool _globalResourcePool;
        private SpriteAtlasPool _globalAtlasPool;
        private AudioSourcePool _audioPool;
        private CancellationToken _destroyToken;

        public static AppBootstrap Instance { get; private set; }
        public AppContext Context { get; private set; }
        public bool IsBooted { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            BootAsync().Forget();
        }

        private async UniTaskVoid BootAsync()
        {
            _destroyToken = this.GetCancellationTokenOnDestroy();

            try
            {
                _globalResourcePool = new ResourcePool();
                _globalAtlasPool = new SpriteAtlasPool(_globalResourcePool);
                _audioPool = new AudioSourcePool(_globalResourcePool);

                var dataManager = new GameDataManager();
                var loadingService = new LoadingService
                {
                    FadeOutDuration = loadingFadeOutDuration
                };

                Context = new AppContext(
                    _globalResourcePool,
                    _globalAtlasPool,
                    _audioPool,
                    dataManager,
                    loadingService,
                    balanceConfig,
                    audioSettingsConfig,
                    _destroyToken);

                bool booted = await Context.SceneTransition.TransitionToAsync(
                    initialSceneName,
                    ct: _destroyToken,
                    beforeSceneTasks: loading =>
                    {
                        loading.Enqueue("게임 데이터를 불러오는 중", LoadMasterDataAndAudioAsync, weight: 2f);
                        loading.Enqueue("공용 아틀라스를 준비하는 중", PreloadGlobalAtlasesAsync, weight: 1.5f);
                        loading.Enqueue("공용 사운드를 준비하는 중", PreloadGlobalAudioAsync, weight: 1f);
                    },
                    startMessage: "게임을 준비하는 중",
                    completeMessage: "모험을 시작합니다!");

                if (booted)
                {
                    IsBooted = true;
                    Debug.Log($"[AppBootstrap] 부팅 완료! InitialScene={Context.SceneTransition.CurrentSceneName}");
                }
            }
            catch (OperationCanceledException)
            {
                // 앱 종료 시 정상 취소
            }
        }

        private async UniTask LoadMasterDataAndAudioAsync()
        {
            GameDataManager.IsJsonLoaded = useJsonData;
            await Context.DataManager.ReadDataAsync(GameDataManager.IsJsonLoaded);
            _destroyToken.ThrowIfCancellationRequested();

            if (!Context.DataManager.IsLoaded)
                throw new InvalidOperationException("게임 데이터를 불러오지 못했습니다.");

            var audioManager = new AudioManager(Context.AudioPool, Context.DataManager.Sounds, audioSettingsConfig);
            Context.SetAudioManager(audioManager);

            var audioController = new GameAudioController(
                audioManager,
                companionId => Context.DataManager.Companions.TryGet(companionId, out var c) ? c.AttackSoundKey : null);
            Context.SetAudioController(audioController);
        }

        private UniTask PreloadGlobalAtlasesAsync()
        {
            return _globalAtlasPool != null
                ? _globalAtlasPool.PreloadAtlasesAsync(globalAtlasKeys, _destroyToken)
                : UniTask.CompletedTask;
        }

        private UniTask PreloadGlobalAudioAsync()
        {
            if (Context?.AudioManager == null)
                return UniTask.CompletedTask;

            var keys = new List<string>(8);
            var uiKeys = AudioManager.AllUiSoundKeys;
            for (int i = 0; i < uiKeys.Count; i++)
                keys.Add(uiKeys[i]);

            string defaultBgmKey = audioSettingsConfig != null ? audioSettingsConfig.defaultBgmSoundKey : "BGM_World1";
            if (!string.IsNullOrEmpty(defaultBgmKey))
                keys.Add(defaultBgmKey);

            return Context.AudioManager.PreloadSoundKeysAsync(keys, _destroyToken);
        }

        private void OnDestroy()
        {
            Context?.AudioController?.Dispose();
            Context?.AudioManager?.Dispose();
            _audioPool?.Dispose();
            _globalAtlasPool?.Dispose();
            _globalResourcePool?.Dispose();

            Context = null;
            _audioPool = null;
            _globalAtlasPool = null;
            _globalResourcePool = null;

            if (Instance == this)
                Instance = null;
        }
    }
}
