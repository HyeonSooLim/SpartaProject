using System;
using System.Collections.Generic;
using SpartaGame.Pool;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if UNITY_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SpartaGame.UI
{
    /// <summary>
    /// 레이어별 서브 Canvas 격리, Lazy 팝업 생성/Open/Close 통합, 빈 레이어 GraphicRaycaster 자동 토글,
    /// LIFO 팝업 스택 및 뒤로가기/ESC 키 처리를 담당하는 범용 UI 매니저.
    /// </summary>
    public sealed class UIManager : IDisposable
    {
        /// <summary>
        /// 등록된 팝업 1종의 생성 레시피(Factory)와 런타임 인스턴스·뷰 캐싱 상태를 보관하는 내부 엔트리.
        /// </summary>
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

        // 씬 수명주기 동안 유지되는 팝업 설계도 목록 (컨트롤러 Type → PopupEntry)
        private readonly Dictionary<Type, PopupEntry> _popupEntries = new(8);

        // 현재 메모리에 생성되어 살아있는 팝업 역조회표 (Close(this) 시 O(1) 엔트리 조회용)
        private readonly Dictionary<IUIPopup, PopupEntry> _entryByInstance = new(8);

        // 현재 화면에 열려있는 팝업들의 LIFO 스택 (releaseOnClose 여부와 무관하게 열리면 Push, 닫히면 Remove)
        private readonly List<IUIPopup> _popupStack = new(8);

        private bool _disposed;

        public int OpenPopupCount => _popupStack.Count;
        public bool HasOpenPopup => _popupStack.Count > 0;
        public IUIPopup TopPopup => _popupStack.Count > 0 ? _popupStack[_popupStack.Count - 1] : null;
        public bool HandleBackKeyInput { get; set; } = true;

        public event Action<IUIPopup> OnPopupOpened;
        public event Action<IUIPopup> OnPopupClosed;

        /// <summary>
        /// 지정한 루트 Transform 아래에 5단계 UI 레이어 서브 Canvas 컨테이너를 생성하고 UIManager를 초기화함.
        /// </summary>
        public UIManager(Transform rootParent, GameObjectPool objectPool)
        {
            _rootParent = rootParent != null ? rootParent : throw new ArgumentNullException(nameof(rootParent));
            _objectPool = objectPool ?? throw new ArgumentNullException(nameof(objectPool));

            CreateLayerContainers();
        }

        /// <summary>
        /// 지정한 UILayer에 해당하는 레이어 컨테이너 RectTransform을 반환함.
        /// </summary>
        public Transform GetLayerRoot(UILayer layer)
        {
            int idx = (int)layer;
            if (idx < 0 || idx >= LayerCount)
                return _rootParent;

            return _layerRoots[idx] != null ? _layerRoots[idx] : _rootParent;
        }

        /// <summary>
        /// HUD처럼 씬 전체 수명주기를 함께하는 상시 컨트롤러를 등록해 Dispose() 시 자동 해제되게 함.
        /// </summary>
        public T RegisterPersistent<T>(T controller) where T : IDisposable
        {
            if (_disposed)
                return controller;

            if (controller != null && !_persistentControllers.Contains(controller))
                _persistentControllers.Add(controller);

            return controller;
        }

        /// <summary>
        /// 팝업 컨트롤러와 프리팹 생성 레시피만 미리 등록해 두고, 실제 뷰/컨트롤러 생성은 최초 Open&lt;TPopup&gt; 시점으로 지연(Lazy)함.
        /// </summary>
        /// <param name="releaseOnClose">
        /// false면 루트에 서브 Canvas를 붙여 Canvas.enabled 토글로 캐싱하고,
        /// true면 닫힐 때 컨트롤러 Dispose 및 뷰를 GameObjectPool로 즉시 반납함.
        /// </param>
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

                // 캐싱 모드(releaseOnClose == false)에서는 SetActive 재구축 스파이크를 막기 위해 팝업 자체 서브 Canvas/Raycaster를 토글함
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

        /// <summary>
        /// 상시 표시 뷰(HUD 등)를 지정한 레이어에 즉시 생성하고 해당 레이어의 GraphicRaycaster를 활성화함.
        /// </summary>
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

        /// <summary>
        /// 생성된 뷰 컴포넌트의 GameObject를 풀로 반납함.
        /// </summary>
        public void ReleaseView(Component view)
        {
            if (view != null)
                ReleaseView(view.gameObject);
        }

        /// <summary>
        /// 추적 목록에서 제거한 뒤 GameObjectPool로 반납하거나, 풀이 없으면 Destroy함.
        /// </summary>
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

        /// <summary>
        /// 등록된 팝업을 열어 스택 최상단에 올림. 최초 호출 시 Factory를 실행해 Lazy 생성하며 CanOpen() 실패 시 즉시 롤백함.
        /// </summary>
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

            // 오픈 조건 미충족 시 방금 생성한 releaseOnClose 팝업은 풀로 되돌리고, 캐시 팝업은 숨김 상태로 정리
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

            // OnOpen() 도중 내부 조건(예: 후보 0개)으로 스스로 닫힌 경우 스택·뷰·레이캐스터를 정리하고 false 반환
            if (!popup.IsOpen)
            {
                Close(popup);
                return false;
            }

            // popup.IsOpen == true가 확정된 뒤 레이어 Raycaster를 켜야 HasOpenPopupOnLayer가 정확히 true를 반환함
            UpdatePopupLayerRaycasters();

            if (!wasOpen)
                OnPopupOpened?.Invoke(popup);

            return true;
        }

        /// <summary>
        /// 타입으로 현재 열려있는 팝업을 찾아 닫음.
        /// </summary>
        public void Close<TPopup>() where TPopup : class, IUIPopup
        {
            if (_popupEntries.TryGetValue(typeof(TPopup), out var entry) && entry.Instance != null)
                Close(entry.Instance);
        }

        /// <summary>
        /// 팝업 인스턴스를 스택에서 내리고 닫은 뒤, releaseOnClose 옵션에 따라 풀 반납(Dispose) 또는 Canvas 비활성화 처리함.
        /// </summary>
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

        /// <summary>
        /// 지정한 타입의 팝업이 현재 열려 있는지 여부를 반환함.
        /// </summary>
        public bool IsPopupOpen<TPopup>() where TPopup : class, IUIPopup
        {
            return _popupEntries.TryGetValue(typeof(TPopup), out var entry)
                && entry.Instance != null
                && entry.Instance.IsOpen;
        }

        /// <summary>
        /// 스택 최상단의 열린 팝업에 뒤로가기/ESC 입력을 위임해 한 단계 닫음.
        /// </summary>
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

        /// <summary>
        /// 스택에 남아있는 모든 팝업을 최상단부터 LIFO 순서로 모두 닫음.
        /// </summary>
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

                // Close()를 무시하는 커스텀 팝업으로 인한 무한 루프 방지
                if (_popupStack.Count > 0 && ReferenceEquals(_popupStack[_popupStack.Count - 1], popup))
                    _popupStack.RemoveAt(_popupStack.Count - 1);
            }
        }

        /// <summary>
        /// 매 프레임 Update에서 호출되어 ESC/Android 뒤로가기 입력 시 최상단 팝업을 닫음.
        /// </summary>
        public void TickBackKey()
        {
            if (_disposed || !HandleBackKeyInput || !HasOpenPopup)
                return;

            if (WasBackKeyPressedThisFrame())
                CloseTopPopup();
        }

        /// <summary>
        /// 모든 열린 팝업·상시 컨트롤러·등록된 팝업 인스턴스를 해제하고 대여한 뷰와 레이어 컨테이너를 일괄 정리함.
        /// </summary>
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

        /// <summary>
        /// GameObjectPool.RentUI로 지정 레이어 아래에 뷰를 생성하고 _spawnedViews 추적 목록에 기록함.
        /// </summary>
        private T SpawnViewInternal<T>(string address, UILayer layer) where T : Component
        {
            if (_disposed || string.IsNullOrEmpty(address))
                return null;

            var view = _objectPool.RentUI<T>(address, GetLayerRoot(layer));
            if (view != null)
                _spawnedViews.Add(view.gameObject);
            return view;
        }

        /// <summary>
        /// releaseOnClose 팝업의 컨트롤러를 Dispose하고 뷰 GameObject를 풀로 반납하며 엔트리 인스턴스 참조를 비움.
        /// </summary>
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

        /// <summary>
        /// 캐싱된 팝업의 서브 Canvas·GraphicRaycaster 활성 상태를 전환하고 표시 시 레이어 최상단 sibling으로 올림.
        /// </summary>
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

        /// <summary>
        /// Popup/Modal/Overlay 레이어에 열린 팝업이나 단독 뷰가 하나도 없으면 GraphicRaycaster를 꺼서 불필요한 레이캐스트를 막음.
        /// </summary>
        private void UpdatePopupLayerRaycasters()
        {
            for (int i = (int)UILayer.Popup; i < LayerCount; i++)
            {
                if (_layerRaycasters[i] == null)
                    continue;

                _layerRaycasters[i].enabled = _layerHasStandaloneView[i] || HasOpenPopupOnLayer((UILayer)i);
            }
        }

        /// <summary>
        /// 지정한 레이어에 현재 열려있는 팝업이 존재하는지 확인함.
        /// </summary>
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

        /// <summary>
        /// 갱신 주기·계층별 5개의 Layer_* 오브젝트와 격리용 서브 Canvas·GraphicRaycaster를 생성함.
        /// </summary>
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

                // overrideSorting은 꺼 두어 LoadingCanvas(sortingOrder=100) 아래 계층을 유지하면서 Canvas Dirty 전파만 격리함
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

        /// <summary>
        /// 이번 프레임에 ESC/Android 뒤로가기 키가 눌렸는지 입력 매니저 설정에 맞게 판별함.
        /// </summary>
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
