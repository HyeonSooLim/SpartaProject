#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using System;
using System.Collections.Generic;
using GameArch.Pool;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if UNITY_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GameArch.UI
{
    /// <summary>
    /// 레이어별 서브 Canvas 격리, Lazy 팝업 생성/Open/Close 통합, 빈 레이어 GraphicRaycaster 자동 토글,
    /// LIFO 팝업 스택 및 뒤로가기/ESC 키 처리를 담당하는 범용 UI 매니저.
    /// </summary>
    public sealed class UIManager : IDisposable
    {
        private sealed class PopupEntry
        {
            public Type PopupType;
            public UILayer Layer;
            public bool ReleaseOnClose;
            public Func<PopupEntry, IUIPopup> Factory;
            public IUIPopup Instance;
            public GameObject ViewGameObject;
            public Canvas PopupCanvas;
            public GraphicRaycaster PopupRaycaster;
        }

        private const int LayerCount = 5;

        private readonly Transform _rootParent;
        private readonly GameObjectPool _objectPool;
        private readonly RectTransform[] _layerRoots = new RectTransform[LayerCount];
        private readonly Canvas[] _layerCanvases = new Canvas[LayerCount];
        private readonly GraphicRaycaster[] _layerRaycasters = new GraphicRaycaster[LayerCount];
        private readonly bool[] _layerHasStandaloneView = new bool[LayerCount];
        private readonly List<GameObject> _spawnedViews = new(8);
        private readonly List<IDisposable> _persistentControllers = new(4);
        private readonly Dictionary<Type, PopupEntry> _popupEntries = new(8);
        private readonly Dictionary<IUIPopup, PopupEntry> _entryByInstance = new(8);
        private readonly List<IUIPopup> _popupStack = new(8);
        private bool _disposed;

        public int OpenPopupCount => _popupStack.Count;
        public bool HasOpenPopup => _popupStack.Count > 0;
        public IUIPopup TopPopup => _popupStack.Count > 0 ? _popupStack[_popupStack.Count - 1] : null;
        public bool HandleBackKeyInput { get; set; } = true;

        public event Action<IUIPopup> OnPopupOpened;
        public event Action<IUIPopup> OnPopupClosed;

        public UIManager(Transform rootParent, GameObjectPool objectPool)
        {
            _rootParent = rootParent != null ? rootParent : throw new ArgumentNullException(nameof(rootParent));
            _objectPool = objectPool ?? throw new ArgumentNullException(nameof(objectPool));

            CreateLayerContainers();
        }

        public Transform GetLayerRoot(UILayer layer)
        {
            int idx = (int)layer;
            if (idx < 0 || idx >= LayerCount)
                return _rootParent;

            return _layerRoots[idx] != null ? _layerRoots[idx] : _rootParent;
        }

        public T RegisterPersistent<T>(T controller) where T : IDisposable
        {
            if (_disposed)
                return controller;

            if (controller != null && !_persistentControllers.Contains(controller))
                _persistentControllers.Add(controller);

            return controller;
        }

        public void RegisterPopup<TPopup, TView>(
            string address,
            UILayer layer,
            Func<TView, UIManager, TPopup> factory,
            bool releaseOnClose = false)
            where TPopup : class, IUIPopup
            where TView : Component
        {
            if (_disposed || string.IsNullOrEmpty(address) || factory == null)
                return;

            var entry = new PopupEntry
            {
                PopupType = typeof(TPopup),
                Layer = layer,
                ReleaseOnClose = releaseOnClose
            };

            entry.Factory = targetEntry =>
            {
                var view = SpawnViewInternal<TView>(address, layer);
                if (view == null)
                    return null;

                targetEntry.ViewGameObject = view.gameObject;

                if (!targetEntry.ReleaseOnClose)
                {
                    if (!view.gameObject.TryGetComponent<Canvas>(out var popupCanvas))
                        popupCanvas = view.gameObject.AddComponent<Canvas>();
                    popupCanvas.overrideSorting = false;

                    if (!view.gameObject.TryGetComponent<GraphicRaycaster>(out var popupRaycaster))
                        popupRaycaster = view.gameObject.AddComponent<GraphicRaycaster>();

                    targetEntry.PopupCanvas = popupCanvas;
                    targetEntry.PopupRaycaster = popupRaycaster;
                }

                var popup = factory(view, this);
                targetEntry.Instance = popup;
                if (popup != null)
                    _entryByInstance[popup] = targetEntry;

                return popup;
            };

            _popupEntries[typeof(TPopup)] = entry;
        }

        public T SpawnView<T>(string address, UILayer layer = UILayer.HUDStatic) where T : Component
        {
            var view = SpawnViewInternal<T>(address, layer);
            if (view == null)
                return null;

            int idx = (int)layer;
            if (idx >= 0 && idx < LayerCount)
            {
                _layerHasStandaloneView[idx] = true;
                if (_layerRaycasters[idx] != null)
                    _layerRaycasters[idx].enabled = true;
            }

            return view;
        }

        public void ReleaseView(Component view)
        {
            if (view != null)
                ReleaseView(view.gameObject);
        }

        public void ReleaseView(GameObject go)
        {
            if (go == null)
                return;

            _spawnedViews.Remove(go);
            if (_objectPool != null)
                _objectPool.Return(go);
            else
                Object.Destroy(go);
        }

        public bool Open<TPopup>() where TPopup : class, IUIPopup
        {
            if (_disposed || !_popupEntries.TryGetValue(typeof(TPopup), out var entry))
                return false;

            bool createdNow = false;
            if (entry.Instance == null)
            {
                entry.Factory?.Invoke(entry);
                createdNow = true;
            }

            var popup = entry.Instance;
            if (popup == null)
                return false;

            if (!popup.CanOpen())
            {
                if (createdNow && entry.ReleaseOnClose)
                    DestroyEntryInstance(entry);
                else if (!popup.IsOpen)
                    SetEntryVisible(entry, false);

                return false;
            }

            bool wasOpen = popup.IsOpen;
            _popupStack.Remove(popup);
            _popupStack.Add(popup);

            SetEntryVisible(entry, true);

            popup.Open();

            if (!popup.IsOpen)
            {
                Close(popup);
                return false;
            }

            UpdatePopupLayerRaycasters();

            if (!wasOpen)
                OnPopupOpened?.Invoke(popup);

            return true;
        }

        public void Close<TPopup>() where TPopup : class, IUIPopup
        {
            if (_popupEntries.TryGetValue(typeof(TPopup), out var entry) && entry.Instance != null)
                Close(entry.Instance);
        }

        public void Close(IUIPopup popup)
        {
            if (popup == null)
                return;

            bool wasOpen = popup.IsOpen;
            _popupStack.Remove(popup);

            if (wasOpen)
                popup.Close();

            if (_entryByInstance.TryGetValue(popup, out var entry))
            {
                if (entry.ReleaseOnClose)
                    DestroyEntryInstance(entry);
                else
                    SetEntryVisible(entry, false);
            }

            UpdatePopupLayerRaycasters();

            if (wasOpen)
                OnPopupClosed?.Invoke(popup);
        }

        public bool IsPopupOpen<TPopup>() where TPopup : class, IUIPopup
        {
            return _popupEntries.TryGetValue(typeof(TPopup), out var entry)
                && entry.Instance != null
                && entry.Instance.IsOpen;
        }

        public bool CloseTopPopup()
        {
            if (_disposed)
                return false;

            while (_popupStack.Count > 0)
            {
                int lastIndex = _popupStack.Count - 1;
                var top = _popupStack[lastIndex];
                if (top == null || !top.IsOpen)
                {
                    _popupStack.RemoveAt(lastIndex);
                    continue;
                }

                if (!top.CloseOnBackKey)
                    return false;

                bool handled = top.HandleBackKey();
                if (!top.IsOpen && _popupStack.Contains(top))
                    Close(top);

                return handled;
            }

            return false;
        }

        public void CloseAllPopups()
        {
            while (_popupStack.Count > 0)
            {
                int lastIndex = _popupStack.Count - 1;
                var popup = _popupStack[lastIndex];
                if (popup == null)
                {
                    _popupStack.RemoveAt(lastIndex);
                    continue;
                }

                Close(popup);

                if (_popupStack.Count > 0 && ReferenceEquals(_popupStack[_popupStack.Count - 1], popup))
                    _popupStack.RemoveAt(_popupStack.Count - 1);
            }
        }

        public void TickBackKey()
        {
            if (_disposed || !HandleBackKeyInput || !HasOpenPopup)
                return;

            if (WasBackKeyPressedThisFrame())
                CloseTopPopup();
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;

            CloseAllPopups();

            foreach (var entry in _popupEntries.Values)
            {
                if (entry?.Instance != null)
                {
                    entry.Instance.Dispose();
                    entry.Instance = null;
                }

                if (entry != null)
                {
                    entry.ViewGameObject = null;
                    entry.PopupCanvas = null;
                    entry.PopupRaycaster = null;
                }
            }

            _popupEntries.Clear();
            _entryByInstance.Clear();

            for (int i = _persistentControllers.Count - 1; i >= 0; i--)
                _persistentControllers[i]?.Dispose();
            _persistentControllers.Clear();

            for (int i = _spawnedViews.Count - 1; i >= 0; i--)
            {
                var go = _spawnedViews[i];
                if (go == null) continue;

                if (_objectPool != null)
                    _objectPool.Return(go);
                else
                    Object.Destroy(go);
            }
            _spawnedViews.Clear();

            for (int i = 0; i < LayerCount; i++)
            {
                _layerCanvases[i] = null;
                _layerRaycasters[i] = null;
                _layerHasStandaloneView[i] = false;

                if (_layerRoots[i] != null)
                {
                    Object.Destroy(_layerRoots[i].gameObject);
                    _layerRoots[i] = null;
                }
            }
        }

        private T SpawnViewInternal<T>(string address, UILayer layer) where T : Component
        {
            if (_disposed || string.IsNullOrEmpty(address))
                return null;

            var view = _objectPool.RentUI<T>(address, GetLayerRoot(layer));
            if (view != null)
                _spawnedViews.Add(view.gameObject);
            return view;
        }

        private void DestroyEntryInstance(PopupEntry entry)
        {
            if (entry == null)
                return;

            if (entry.Instance != null)
            {
                _entryByInstance.Remove(entry.Instance);
                entry.Instance.Dispose();
                entry.Instance = null;
            }

            if (entry.ViewGameObject != null)
            {
                ReleaseView(entry.ViewGameObject);
                entry.ViewGameObject = null;
            }

            entry.PopupCanvas = null;
            entry.PopupRaycaster = null;
        }

        private static void SetEntryVisible(PopupEntry entry, bool visible)
        {
            if (entry == null)
                return;

            if (entry.PopupCanvas != null)
                entry.PopupCanvas.enabled = visible;

            if (entry.PopupRaycaster != null)
                entry.PopupRaycaster.enabled = visible;

            if (visible && entry.Instance?.ViewTransform != null)
                entry.Instance.ViewTransform.SetAsLastSibling();
        }

        private void UpdatePopupLayerRaycasters()
        {
            for (int i = (int)UILayer.Popup; i < LayerCount; i++)
            {
                if (_layerRaycasters[i] == null)
                    continue;

                _layerRaycasters[i].enabled = _layerHasStandaloneView[i] || HasOpenPopupOnLayer((UILayer)i);
            }
        }

        private bool HasOpenPopupOnLayer(UILayer layer)
        {
            for (int i = 0; i < _popupStack.Count; i++)
            {
                var popup = _popupStack[i];
                if (popup != null && popup.IsOpen && _entryByInstance.TryGetValue(popup, out var entry) && entry.Layer == layer)
                    return true;
            }

            return false;
        }

        private void CreateLayerContainers()
        {
            for (int i = 0; i < LayerCount; i++)
            {
                var layer = (UILayer)i;
                var go = new GameObject($"Layer_{layer}", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(_rootParent, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                rt.SetSiblingIndex(i);

                var canvas = go.GetComponent<Canvas>();
                canvas.overrideSorting = false;

                var raycaster = go.GetComponent<GraphicRaycaster>();
                raycaster.enabled = layer == UILayer.HUDStatic || layer == UILayer.HUDDynamic;

                _layerRoots[i] = rt;
                _layerCanvases[i] = canvas;
                _layerRaycasters[i] = raycaster;
                _layerHasStandaloneView[i] = false;
            }
        }

        private static bool WasBackKeyPressedThisFrame()
        {
#if UNITY_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
                return true;
#endif
            return false;
        }
    }
}
#endif
