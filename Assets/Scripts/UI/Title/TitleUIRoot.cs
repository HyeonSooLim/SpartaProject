using System;
using System.Collections.Generic;
using GameArch.Pool;
using GameArch.UI;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// TitleScene의 UI 프리팹을 Addressables GameObjectPool에서 대여·연결·반납하는 루트 컴포넌트.
    /// </summary>
    public sealed class TitleUIRoot : MonoBehaviour
    {
        [Header("UI Parent")]
        [SerializeField] private Transform uiParent;

        [Header("Addressable UI Prefab Keys")]
        [SerializeField] private string titlePanelAddress = "Assets/AddressableResources/Prefabs/UI/TitlePanel.prefab";

        private string[] _prefabAddresses;

        public UIManager UIManager { get; private set; }

        public IReadOnlyList<string> GetPrefabAddresses()
        {
            return _prefabAddresses ??= new[] { titlePanelAddress };
        }

        public void Initialize(GameObjectPool objectPool, Action onStartGame)
        {
            DisposeControllers();
            if (objectPool == null) return;

            Transform parent = uiParent != null ? uiParent : transform;
            UIManager = new UIManager(parent, objectPool);

            var view = UIManager.SpawnView<TitleView>(titlePanelAddress, UILayer.HUDStatic);
            UIManager.RegisterPersistent(new TitleController(view, onStartGame));
        }

        private void Update()
        {
            UIManager?.TickBackKey();
        }

        public void DisposeControllers()
        {
            UIManager?.Dispose();
            UIManager = null;
        }

        private void OnDestroy()
        {
            DisposeControllers();
        }
    }
}
