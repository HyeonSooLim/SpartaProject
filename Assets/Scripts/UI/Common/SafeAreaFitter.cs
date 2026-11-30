using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 모바일 노치·펀치홀·하단 네비게이션 바를 피해 RectTransform 앵커를 Screen.safeArea 영역으로 자동 보정하는 컴포넌트.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        [SerializeField] private bool conformTop = true;
        [SerializeField] private bool conformBottom = true;
        [SerializeField] private bool conformLeft = true;
        [SerializeField] private bool conformRight = true;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private ScreenOrientation _lastOrientation;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            ApplySafeArea(force: true);
        }

        private void OnEnable()
        {
            ApplySafeArea(force: true);
        }

        private void Update()
        {
            ApplySafeArea(force: false);
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplySafeArea(force: false);
        }

        /// <summary>
        /// 현재 해상도와 안전 영역(SafeArea)을 기준으로 RectTransform 앵커를 갱신함.
        /// </summary>
        public void ApplySafeArea(bool force = false)
        {
            if (_rectTransform == null)
                _rectTransform = GetComponent<RectTransform>();

            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            Rect safeArea = Screen.safeArea;
            if (!force
                && safeArea == _lastSafeArea
                && Screen.width == _lastScreenWidth
                && Screen.height == _lastScreenHeight
                && Screen.orientation == _lastOrientation)
            {
                return;
            }

            _lastSafeArea = safeArea;
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            _lastOrientation = Screen.orientation;

            float minX = conformLeft ? Mathf.Clamp01(safeArea.xMin / Screen.width) : 0f;
            float minY = conformBottom ? Mathf.Clamp01(safeArea.yMin / Screen.height) : 0f;
            float maxX = conformRight ? Mathf.Clamp01(safeArea.xMax / Screen.width) : 1f;
            float maxY = conformTop ? Mathf.Clamp01(safeArea.yMax / Screen.height) : 1f;

            if (maxX <= minX || maxY <= minY)
                return;

            _rectTransform.anchorMin = new Vector2(minX, minY);
            _rectTransform.anchorMax = new Vector2(maxX, maxY);
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
