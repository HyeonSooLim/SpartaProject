using System;
using System.Collections.Generic;
using SpartaGame.Formation;
using SpartaGame.Pool;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 씬 내 모든 MVC UI 뷰(기본 HUD, 동료 강화/영입, 3x3 진형, 환생, 동료 패시브)를
    /// Addressables 프리팹으로 로드해 생성·연결·해제하는 루트 컴포넌트.
    /// </summary>
    public sealed class GameUIRoot : MonoBehaviour
    {
        [Header("UI Parent")]
        [SerializeField] private Transform uiParent;

        [Header("Addressable UI Prefab Keys")]
        [SerializeField] private string hudAddress = "Assets/AddressableResources/Prefabs/UI/HUDRoot.prefab";
        [SerializeField] private string upgradeAddress = "Assets/AddressableResources/Prefabs/UI/UpgradePanel.prefab";
        [SerializeField] private string companionPickAddress = "Assets/AddressableResources/Prefabs/UI/CompanionPickModal.prefab";
        [SerializeField] private string formationAddress = "Assets/AddressableResources/Prefabs/UI/FormationModal.prefab";
        [SerializeField] private string rebirthAddress = "Assets/AddressableResources/Prefabs/UI/RebirthModal.prefab";
        [SerializeField] private string companionPassiveAddress = "Assets/AddressableResources/Prefabs/UI/CompanionPassiveModal.prefab";

        private GameObjectPool _objectPool;
        private readonly List<GameObject> _spawnedViews = new(6);

        private HUDController _hudController;
        private UpgradeController _upgradeController;
        private CompanionPickController _companionPickController;
        private FormationController _formationController;
        private RebirthController _rebirthController;
        private CompanionPassiveController _companionPassiveController;
        private string[] _prefabAddresses;

        /// <summary>
        /// 부팅 시 비동기 프리로드를 위해 등록된 UI 프리팹 Addressables 키 목록을 반환함.
        /// </summary>
        public IReadOnlyList<string> GetPrefabAddresses()
        {
            return _prefabAddresses ??= new[]
            {
                hudAddress,
                upgradeAddress,
                companionPickAddress,
                formationAddress,
                rebirthAddress,
                companionPassiveAddress
            };
        }

        /// <summary>
        /// Addressables에서 UI 프리팹 6종을 순서대로 로드하고 각 MVC 컨트롤러를 초기화함.
        /// </summary>
        public void Initialize(
            GameObjectPool objectPool,
            SpriteAtlasPool atlasPool,
            FormationManager formationManager,
            UpgradeManager upgradeManager,
            PassiveManager passiveManager,
            RebirthManager rebirthManager)
        {
            DisposeControllers();
            _objectPool = objectPool;
            if (_objectPool == null) return;

            Transform parent = uiParent != null ? uiParent : transform;

            var hudView = RentAndTrack<HUDView>(hudAddress, parent);
            var upgradeView = RentAndTrack<UpgradeView>(upgradeAddress, parent);
            var companionPickView = RentAndTrack<CompanionPickView>(companionPickAddress, parent);
            var formationView = RentAndTrack<FormationView>(formationAddress, parent);
            var rebirthView = RentAndTrack<RebirthView>(rebirthAddress, parent);
            var companionPassiveView = RentAndTrack<CompanionPassiveView>(companionPassiveAddress, parent);

            Func<string, Sprite> loadSprite = atlasPool != null ? atlasPool.LoadSprite : null;

            _companionPickController = new CompanionPickController(companionPickView, upgradeManager, loadSprite);
            _formationController = new FormationController(formationView, formationManager, loadSprite);
            _companionPassiveController = new CompanionPassiveController(companionPassiveView, passiveManager, loadSprite);
            _rebirthController = new RebirthController(
                rebirthView,
                rebirthManager,
                passiveManager,
                openCompanionPassiveAction: () => _companionPassiveController.OpenGrid());
            _upgradeController = new UpgradeController(
                upgradeView,
                upgradeManager,
                openRecruitAction: () => _companionPickController.Open(),
                loadSprite: loadSprite);
            _hudController = new HUDController(
                hudView,
                openFormationAction: () => _formationController.Open(),
                openRebirthAction: () => _rebirthController.Open());
        }

        private T RentAndTrack<T>(string address, Transform parent) where T : Component
        {
            var view = _objectPool.RentUI<T>(address, parent);
            if (view != null)
                _spawnedViews.Add(view.gameObject);
            return view;
        }

        private void Update()
        {
            _upgradeController?.RefreshCooldowns();
        }

        /// <summary>
        /// 모든 UI 컨트롤러를 해제하고 대여한 UI 프리팹 인스턴스를 풀로 반납함.
        /// </summary>
        public void DisposeControllers()
        {
            _hudController?.Dispose();
            _upgradeController?.Dispose();
            _companionPickController?.Dispose();
            _formationController?.Dispose();
            _rebirthController?.Dispose();
            _companionPassiveController?.Dispose();

            _hudController = null;
            _upgradeController = null;
            _companionPickController = null;
            _formationController = null;
            _rebirthController = null;
            _companionPassiveController = null;

            for (int i = _spawnedViews.Count - 1; i >= 0; i--)
            {
                var go = _spawnedViews[i];
                if (go == null) continue;

                if (_objectPool != null)
                    _objectPool.Return(go);
                else
                    Destroy(go);
            }
            _spawnedViews.Clear();
            _objectPool = null;
        }

        private void OnDestroy()
        {
            DisposeControllers();
        }
    }
}
