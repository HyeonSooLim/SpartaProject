using System;
using System.Collections.Generic;
using SpartaGame.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    public enum ScrollLayoutMode
    {
        List = 0,
        Grid = 1
    }

    /// <summary>
    /// 리스트(1열)와 그리드(N열)를 모두 지원하는 가상화 재활용 스크롤 뷰.
    /// 화면에 보이는 슬롯(+버퍼)만 생성·풀링하며 탄성, 감속, 스크롤 속도, 스냅, 양끝 도달 이벤트를 제공함.
    /// </summary>
    public sealed class RecycledScrollView : MonoBehaviour, IBeginDragHandler, IEndDragHandler
    {
        [Header("참조")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform cellTemplate;
        [SerializeField] private GameObject emptyView;

        [Header("배치 규칙")]
        [SerializeField] private ScrollLayoutMode layoutMode = ScrollLayoutMode.List;
        [ShowIf("layoutMode", ScrollLayoutMode.Grid)]
        [SerializeField, Min(1)] private int columns = 3;

        [SerializeField] private bool fitWidthToViewport = true;
        [ShowIf("fitWidthToViewport", false)]
        [SerializeField, Min(20f)] private float cellWidth = 300f;
        [SerializeField, Min(20f)] private float cellHeight = 132f;

        [Header("여백 및 간격")]
        [SerializeField] private float paddingTop = 12f;
        [SerializeField] private float paddingBottom = 12f;
        [SerializeField] private float paddingLeft = 14f;
        [SerializeField] private float paddingRight = 14f;
        [SerializeField] private float spacingX = 12f;
        [SerializeField] private float spacingY = 8f;
        [SerializeField, Min(0)] private int bufferRows = 1;

        [Header("스크롤 탄성 및 속도")]
        [SerializeField] private ScrollRect.MovementType movementType = ScrollRect.MovementType.Elastic;
        [ShowIf("movementType", ScrollRect.MovementType.Elastic)]
        [SerializeField, Range(0.01f, 1f)] private float elasticity = 0.1f;

        [SerializeField] private bool inertia = true;
        [ShowIf("inertia", true)]
        [SerializeField, Range(0.01f, 0.99f)] private float decelerationRate = 0.135f;
        [SerializeField, Min(1f)] private float scrollSensitivity = 25f;

        [Header("스냅 및 끝 도달 반응")]
        [SerializeField] private bool snapToNearest;
        [ShowIf("snapToNearest", true)]
        [SerializeField, Min(1f)] private float snapSpeed = 10f;
        [SerializeField, Min(0f)] private float edgeTriggerThreshold = 20f;
        [SerializeField] private UnityEvent onReachedTop;
        [SerializeField] private UnityEvent onReachedBottom;

        private readonly Dictionary<int, GameObject> _activeCells = new();
        private readonly Stack<GameObject> _inactiveCells = new();
        private readonly List<int> _recycleKeysBuffer = new(16);

        private Action<int, GameObject> _onBindCell;
        private Action<GameObject> _onUnbindCell;
        private int _totalCount;
        private int _firstVisibleIndex = -1;
        private int _lastVisibleIndex = -1;
        private bool _isInitialized;
        private bool _isDragging;
        private bool _wasAtTop = true;
        private bool _wasAtBottom;

        public int TotalItemCount => _totalCount;
        public int VisibleCellCount => _activeCells.Count;
        public int PooledCellCount => _inactiveCells.Count;

        public event Action OnReachedTop;
        public event Action OnReachedBottom;

        private int ActiveColumns => layoutMode == ScrollLayoutMode.Grid ? Mathf.Max(1, columns) : 1;

        private void Awake()
        {
            if (scrollRect == null)
                scrollRect = GetComponent<ScrollRect>();

            if (cellTemplate != null && cellTemplate.gameObject.activeSelf)
                cellTemplate.gameObject.SetActive(false);

            ApplyScrollSettings();
        }

        private void OnEnable()
        {
            if (scrollRect != null)
                scrollRect.onValueChanged.AddListener(HandleScrollValueChanged);
        }

        private void OnDisable()
        {
            if (scrollRect != null)
                scrollRect.onValueChanged.RemoveListener(HandleScrollValueChanged);
        }

        public void Initialize(Action<int, GameObject> onBindCell, Action<GameObject> onUnbindCell = null)
        {
            _onBindCell = onBindCell;
            _onUnbindCell = onUnbindCell;
            _isInitialized = true;
            ApplyScrollSettings();
        }

        public void ApplyScrollSettings()
        {
            if (scrollRect == null) return;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = movementType;
            scrollRect.elasticity = elasticity;
            scrollRect.inertia = inertia;
            scrollRect.decelerationRate = decelerationRate;
            scrollRect.scrollSensitivity = scrollSensitivity;
        }

        /// <summary>
        /// 전체 항목 수를 갱신하고 필요한 경우에만 콘텐츠 크기와 스크롤 위치를 재조정한 뒤 보이는 셀을 바인딩함.
        /// </summary>
        public void SetItemCount(int totalCount, bool resetScrollPosition = false)
        {
            int newCount = Mathf.Max(0, totalCount);
            bool countChanged = newCount != _totalCount;
            _totalCount = newCount;

            if (emptyView != null)
                emptyView.SetActive(_totalCount == 0);

            if (!_isInitialized || scrollRect == null || scrollRect.content == null)
                return;

            if (countChanged || resetScrollPosition || (_totalCount > 0 && _activeCells.Count == 0))
                UpdateContentSize();

            if (resetScrollPosition)
                scrollRect.verticalNormalizedPosition = 1f;
            else if (countChanged && !_isDragging)
                ClampScrollPosition();

            UpdateVisibleCells(forceRebind: true);
            CheckEdgeEvents();
        }

        public void RefreshVisible()
        {
            if (!_isInitialized) return;
            foreach (var kv in _activeCells)
                _onBindCell?.Invoke(kv.Key, kv.Value);
        }

        public void RefreshItem(int index)
        {
            if (!_isInitialized) return;
            if (_activeCells.TryGetValue(index, out var cell))
                _onBindCell?.Invoke(index, cell);
        }

        public void ForEachVisibleCell(Action<int, GameObject> visitor)
        {
            if (visitor == null) return;
            foreach (var kv in _activeCells)
                visitor(kv.Key, kv.Value);
        }

        public void ScrollToIndex(int index)
        {
            if (scrollRect == null || scrollRect.content == null || _totalCount == 0) return;

            int clamped = Mathf.Clamp(index, 0, _totalCount - 1);
            int row = clamped / ActiveColumns;
            float targetY = paddingTop + row * (cellHeight + spacingY);
            float maxScrollY = GetMaxScrollY();

            Vector2 pos = scrollRect.content.anchoredPosition;
            pos.y = Mathf.Clamp(targetY, 0f, maxScrollY);
            scrollRect.content.anchoredPosition = pos;
            UpdateVisibleCells(forceRebind: false);
        }

        public void OnBeginDrag(PointerEventData eventData) => _isDragging = true;
        public void OnEndDrag(PointerEventData eventData) => _isDragging = false;

        private void LateUpdate()
        {
            if (!snapToNearest || _isDragging || scrollRect == null || scrollRect.content == null || _totalCount == 0)
                return;

            if (Mathf.Abs(scrollRect.velocity.y) > 40f)
                return;

            float rowStride = cellHeight + spacingY;
            if (rowStride <= 0.01f) return;

            float currentY = scrollRect.content.anchoredPosition.y;
            float maxScrollY = GetMaxScrollY();
            if (currentY <= 0f || currentY >= maxScrollY) return;

            int nearestRow = Mathf.RoundToInt(Mathf.Max(0f, currentY - paddingTop) / rowStride);
            float targetY = Mathf.Clamp(paddingTop + nearestRow * rowStride, 0f, maxScrollY);
            if (Mathf.Abs(targetY - currentY) < 0.5f) return;

            Vector2 pos = scrollRect.content.anchoredPosition;
            pos.y = Mathf.Lerp(currentY, targetY, Time.unscaledDeltaTime * snapSpeed);
            scrollRect.content.anchoredPosition = pos;
        }

        private void HandleScrollValueChanged(Vector2 _)
        {
            if (!_isInitialized) return;
            UpdateVisibleCells(forceRebind: false);
            CheckEdgeEvents();
        }

        private void UpdateContentSize()
        {
            var content = scrollRect.content;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);

            int cols = ActiveColumns;
            int totalRows = _totalCount > 0 ? Mathf.CeilToInt((float)_totalCount / cols) : 0;
            float totalHeight = totalRows > 0
                ? paddingTop + paddingBottom + totalRows * cellHeight + Mathf.Max(0, totalRows - 1) * spacingY
                : paddingTop + paddingBottom;

            content.sizeDelta = new Vector2(0f, totalHeight);
        }

        private void ClampScrollPosition()
        {
            float maxScrollY = GetMaxScrollY();
            Vector2 pos = scrollRect.content.anchoredPosition;
            if (pos.y > maxScrollY)
            {
                pos.y = maxScrollY;
                scrollRect.content.anchoredPosition = pos;
            }
            else if (pos.y < 0f)
            {
                pos.y = 0f;
                scrollRect.content.anchoredPosition = pos;
            }
        }

        private float GetViewportHeight()
        {
            var vp = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            float h = vp.rect.height;
            return h > 1f ? h : 500f;
        }

        private float GetViewportWidth()
        {
            var vp = scrollRect.viewport != null ? scrollRect.viewport : (RectTransform)scrollRect.transform;
            float w = vp.rect.width;
            return w > 1f ? w : 1000f;
        }

        private float GetMaxScrollY()
        {
            return Mathf.Max(0f, scrollRect.content.sizeDelta.y - GetViewportHeight());
        }

        private float GetResolvedCellWidth()
        {
            if (!fitWidthToViewport)
                return cellWidth;

            int cols = ActiveColumns;
            float available = GetViewportWidth() - paddingLeft - paddingRight - Mathf.Max(0, cols - 1) * spacingX;
            return Mathf.Max(20f, available / cols);
        }

        private void UpdateVisibleCells(bool forceRebind)
        {
            if (_totalCount == 0 || cellTemplate == null)
            {
                RecycleAllActive();
                _firstVisibleIndex = -1;
                _lastVisibleIndex = -1;
                return;
            }

            int cols = ActiveColumns;
            int totalRows = Mathf.CeilToInt((float)_totalCount / cols);
            float rowStride = Mathf.Max(1f, cellHeight + spacingY);

            float scrollY = Mathf.Max(0f, scrollRect.content.anchoredPosition.y);
            float viewportH = GetViewportHeight();

            int firstRow = Mathf.Max(0, Mathf.FloorToInt((scrollY - paddingTop) / rowStride) - bufferRows);
            int lastRow = Mathf.Min(totalRows - 1, Mathf.CeilToInt((scrollY + viewportH - paddingTop) / rowStride) + bufferRows);

            int newFirst = firstRow * cols;
            int newLast = Mathf.Min(_totalCount - 1, (lastRow + 1) * cols - 1);

            if (!forceRebind && newFirst == _firstVisibleIndex && newLast == _lastVisibleIndex)
                return;

            _recycleKeysBuffer.Clear();
            foreach (var kv in _activeCells)
            {
                if (kv.Key < newFirst || kv.Key > newLast)
                    _recycleKeysBuffer.Add(kv.Key);
            }

            for (int i = 0; i < _recycleKeysBuffer.Count; i++)
            {
                int key = _recycleKeysBuffer[i];
                var cell = _activeCells[key];
                _activeCells.Remove(key);
                ReturnCell(cell);
            }

            float resolvedW = GetResolvedCellWidth();
            for (int idx = newFirst; idx <= newLast; idx++)
            {
                if (!_activeCells.TryGetValue(idx, out var cell))
                {
                    cell = RentCell();
                    _activeCells[idx] = cell;
                    PositionCell(cell, idx, cols, resolvedW);
                    _onBindCell?.Invoke(idx, cell);
                }
                else if (forceRebind)
                {
                    PositionCell(cell, idx, cols, resolvedW);
                    _onBindCell?.Invoke(idx, cell);
                }
            }

            _firstVisibleIndex = newFirst;
            _lastVisibleIndex = newLast;
        }

        private void PositionCell(GameObject cell, int index, int cols, float resolvedWidth)
        {
            var rt = (RectTransform)cell.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(resolvedWidth, cellHeight);

            int row = index / cols;
            int col = index % cols;
            float x = paddingLeft + col * (resolvedWidth + spacingX);
            float y = -(paddingTop + row * (cellHeight + spacingY));
            rt.anchoredPosition = new Vector2(x, y);
        }

        private GameObject RentCell()
        {
            GameObject cell = null;
            while (_inactiveCells.Count > 0 && cell == null)
                cell = _inactiveCells.Pop();

            if (cell == null)
            {
                cell = Instantiate(cellTemplate.gameObject, scrollRect.content);
                cell.name = $"{cellTemplate.name}_Pooled";
            }

            cell.SetActive(true);
            return cell;
        }

        private void ReturnCell(GameObject cell)
        {
            if (cell == null) return;
            _onUnbindCell?.Invoke(cell);
            cell.SetActive(false);
            _inactiveCells.Push(cell);
        }

        private void RecycleAllActive()
        {
            _recycleKeysBuffer.Clear();
            foreach (var key in _activeCells.Keys)
                _recycleKeysBuffer.Add(key);

            for (int i = 0; i < _recycleKeysBuffer.Count; i++)
            {
                int key = _recycleKeysBuffer[i];
                var cell = _activeCells[key];
                _activeCells.Remove(key);
                ReturnCell(cell);
            }
        }

        private void CheckEdgeEvents()
        {
            if (scrollRect == null || scrollRect.content == null) return;
            float y = scrollRect.content.anchoredPosition.y;
            float maxY = GetMaxScrollY();

            bool atTop = y <= edgeTriggerThreshold;
            if (atTop && !_wasAtTop)
            {
                onReachedTop?.Invoke();
                OnReachedTop?.Invoke();
            }
            _wasAtTop = atTop;

            bool atBottom = maxY > 0f && y >= maxY - edgeTriggerThreshold;
            if (atBottom && !_wasAtBottom)
            {
                onReachedBottom?.Invoke();
                OnReachedBottom?.Invoke();
            }
            _wasAtBottom = atBottom;
        }
    }
}
