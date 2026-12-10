using System;
using System.Collections.Generic;
using GameArch.Audio;
using GameArch.Core;
using GameArch.Pool;
using GameArch.UI;
using SpartaGame.Core;
using SpartaGame.Formation;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 씬 내 UI 레이어·상시 HUD 및 Lazy 팝업 팩토리를 UIManager에 등록하고
    /// 공통 팝업 Open/Close SFX 및 수명주기를 연결하는 얇은 조립 루트 컴포넌트.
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

        private string[] _prefabAddresses;

        public UIManager UIManager { get; private set; }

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
        /// 상시 HUD 뷰를 갱신 주기별 서브 Canvas 레이어에 생성하고, 팝업 팩토리를 Lazy 등록함.
        /// </summary>
        public void Initialize(
            GameObjectPool objectPool,
            SpriteAtlasPool atlasPool,
            FormationManager formationManager,
            UpgradeManager upgradeManager,
            PassiveManager passiveManager,
            RebirthManager rebirthManager,
            TickManager tickManager = null,
            Action returnToTitleAction = null)
        {
            DisposeControllers();
            if (objectPool == null) return;

            Transform parent = uiParent != null ? uiParent : transform;
            UIManager = new UIManager(parent, objectPool);
            UIManager.OnPopupOpened += HandlePopupOpened;
            UIManager.OnPopupClosed += HandlePopupClosed;

            Func<string, Sprite> loadSprite = atlasPool != null ? atlasPool.LoadSprite : null;

            var hudView = UIManager.SpawnView<HUDView>(hudAddress, UILayer.HUDStatic);
            var upgradeView = UIManager.SpawnView<UpgradeView>(upgradeAddress, UILayer.HUDDynamic);

            UIManager.RegisterPersistent(new HUDController(hudView, UIManager, returnToTitleAction));
            UIManager.RegisterPersistent(new UpgradeController(upgradeView, upgradeManager, UIManager, tickManager, loadSprite));

            UIManager.RegisterPopup<FormationController, FormationView>(
                formationAddress,
                UILayer.Popup,
                (view, ui) => new FormationController(view, formationManager, loadSprite, ui),
                releaseOnClose: false);

            UIManager.RegisterPopup<RebirthController, RebirthView>(
                rebirthAddress,
                UILayer.Popup,
                (view, ui) => new RebirthController(view, rebirthManager, passiveManager, ui),
                releaseOnClose: false);

            UIManager.RegisterPopup<CompanionPickController, CompanionPickView>(
                companionPickAddress,
                UILayer.Modal,
                (view, ui) => new CompanionPickController(view, upgradeManager, loadSprite, ui),
                releaseOnClose: true);

            UIManager.RegisterPopup<CompanionPassiveController, CompanionPassiveView>(
                companionPassiveAddress,
                UILayer.Modal,
                (view, ui) => new CompanionPassiveController(view, passiveManager, loadSprite, ui),
                releaseOnClose: false);
        }

        private void Update()
        {
            UIManager?.TickBackKey();
        }

        /// <summary>
        /// UIManager와 등록된 모든 상시·팝업 컨트롤러 및 풀링된 뷰를 일괄 해제·반납함.
        /// </summary>
        public void DisposeControllers()
        {
            if (UIManager != null)
            {
                UIManager.OnPopupOpened -= HandlePopupOpened;
                UIManager.OnPopupClosed -= HandlePopupClosed;
                UIManager.Dispose();
                UIManager = null;
            }
        }

        private static void HandlePopupOpened(IUIPopup popup)
            => GameEventDispatcher.PublishUiSfx(UiSfxType.Open);

        private static void HandlePopupClosed(IUIPopup popup)
            => GameEventDispatcher.PublishUiSfx(UiSfxType.Close);

        private void OnDestroy()
        {
            DisposeControllers();
        }
    }
}
