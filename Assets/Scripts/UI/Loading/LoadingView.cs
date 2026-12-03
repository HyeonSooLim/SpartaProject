using TMPro;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 게임 첫 진입 시 Addressables 비동기 로딩이 완료될 때까지 표시되는 내장형(비-Addressable) 로딩 화면 View.
    /// 프로그레스 바 보간, 상태 문구, 랜덤 게임 팁, 엠블럼 연출 및 페이드아웃 알파 제어를 담당함.
    /// </summary>
    public sealed class LoadingView : MonoBehaviour
    {
        [Header("Root")]
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Progress")]
        [SerializeField] private RectTransform progressFillRect;
        [SerializeField] private UnityEngine.UI.Image progressFillImage;
        [SerializeField] private float fillSmoothSpeed = 4.5f;
        [SerializeField] private Color normalFillColor = new Color(0.20f, 0.85f, 1.00f, 1f);
        [SerializeField] private Color errorFillColor = new Color(0.95f, 0.36f, 0.36f, 1f);

        [Header("Texts")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text percentText;
        [SerializeField] private TMP_Text tipText;

        [Header("Emblem Animation")]
        [SerializeField] private RectTransform emblemIconRect;
        [SerializeField] private RectTransform emblemGlowRect;

        [Header("Tips")]
        [SerializeField] private string[] loadingTips =
        {
            "3×3 진형에서 동료 위치를 바꾸면 사거리 효율이 달라집니다.",
            "스테이지 1-3에 도달하면 환생하여 영구 패시브를 강화할 수 있습니다.",
            "동료 레벨업을 반복해 강화 등급이 오르면 공격력이 2배가 됩니다.",
            "화염 마법사는 쿨타임이 길지만 넓은 범위의 적을 한 번에 공격합니다."
        };

        private float _targetProgress;
        private float _visualProgress;
        private string _baseStatusMessage = "게임을 준비하는 중";
        private bool _isError;
        private int _lastDotCount = -1;
        private Vector2 _emblemBasePos;
        private bool _hasEmblemBasePos;

        private bool _isFadingOut;
        private float _fadeDuration;
        private float _fadeElapsed;
        private float _catchUpElapsed;
        private float _holdElapsed;

        private const float MaxCatchUpWaitSeconds = 0.35f;
        private const float CompleteHoldSeconds = 0.10f;

        public float TargetProgress => _targetProgress;
        public float VisualProgress => _visualProgress;
        public bool IsVisible => gameObject.activeSelf;

        private void Awake()
        {
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (emblemIconRect != null)
            {
                _emblemBasePos = emblemIconRect.anchoredPosition;
                _hasEmblemBasePos = true;
            }

            ApplyRandomTip();
            ApplyVisualProgress(0f);
            RefreshStatusText(force: true);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            if (!Mathf.Approximately(_visualProgress, _targetProgress))
            {
                float next = Mathf.MoveTowards(_visualProgress, _targetProgress, fillSmoothSpeed * dt);
                ApplyVisualProgress(next);
            }

            if (emblemIconRect != null)
            {
                if (!_hasEmblemBasePos)
                {
                    _emblemBasePos = emblemIconRect.anchoredPosition;
                    _hasEmblemBasePos = true;
                }

                float bobOffset = Mathf.Sin(t * 2.6f) * 8f;
                emblemIconRect.anchoredPosition = _emblemBasePos + new Vector2(0f, bobOffset);
            }

            if (emblemGlowRect != null)
            {
                emblemGlowRect.Rotate(0f, 0f, -18f * dt);
                float pulse = 1f + Mathf.Sin(t * 2.0f) * 0.05f;
                emblemGlowRect.localScale = new Vector3(pulse, pulse, 1f);
            }

            RefreshStatusText(force: false);
            UpdateFadeOut(dt);
        }

        /// <summary>
        /// 로딩 화면을 즉시 표시하고 초기 진행률과 랜덤 팁을 설정함.
        /// </summary>
        public void Show(string statusMessage = null, float initialProgress = 0f)
        {
            _isFadingOut = false;

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }

            _isError = false;
            if (progressFillImage != null)
                progressFillImage.color = normalFillColor;
            if (statusText != null)
                statusText.color = new Color(0.91f, 0.94f, 0.99f, 1f);

            float clamped = Mathf.Clamp01(initialProgress);
            _targetProgress = clamped;
            _visualProgress = clamped;

            if (!string.IsNullOrEmpty(statusMessage))
                _baseStatusMessage = statusMessage;

            ApplyRandomTip();
            ApplyVisualProgress(clamped);
            RefreshStatusText(force: true);
        }

        /// <summary>
        /// 목표 진행률과 상태 문구를 갱신함. immediate=true면 즉시 바를 해당 비율로 맞춤.
        /// </summary>
        public void SetProgress(float progress, string statusMessage = null, bool immediate = false)
        {
            float clamped = Mathf.Clamp01(progress);
            _isError = false;

            if (progressFillImage != null)
                progressFillImage.color = normalFillColor;
            if (statusText != null)
                statusText.color = new Color(0.91f, 0.94f, 0.99f, 1f);

            _targetProgress = immediate ? clamped : Mathf.Max(_targetProgress, clamped);
            if (immediate)
                _visualProgress = clamped;

            if (!string.IsNullOrEmpty(statusMessage))
                _baseStatusMessage = statusMessage;

            ApplyVisualProgress(_visualProgress);
            RefreshStatusText(force: true);
        }

        /// <summary>
        /// 초기화 실패 등 오류 상태를 표시하고 터치를 차단한 채 화면을 유지함.
        /// </summary>
        public void ShowError(string errorMessage)
        {
            _isFadingOut = false;

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            _isError = true;
            _baseStatusMessage = string.IsNullOrEmpty(errorMessage)
                ? "리소스를 불러오지 못했습니다."
                : errorMessage;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }

            if (progressFillImage != null)
                progressFillImage.color = errorFillColor;

            if (statusText != null)
            {
                statusText.color = errorFillColor;
                statusText.text = _baseStatusMessage;
            }
        }

        /// <summary>
        /// 진행률이 100%에 도달한 뒤 짧은 홀드와 페이드아웃을 거쳐 화면을 자동으로 숨김.
        /// </summary>
        public void BeginFadeOut(float duration)
        {
            if (!gameObject.activeSelf) return;

            _isFadingOut = true;
            _fadeDuration = Mathf.Max(0f, duration);
            _fadeElapsed = 0f;
            _catchUpElapsed = 0f;
            _holdElapsed = 0f;
        }

        /// <summary>
        /// 페이드아웃 연출용 루트 알파 값을 설정함.
        /// </summary>
        public void SetAlpha(float alpha)
        {
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) return;

            float clamped = Mathf.Clamp01(alpha);
            canvasGroup.alpha = clamped;
            canvasGroup.blocksRaycasts = clamped > 0.01f;
        }

        /// <summary>
        /// 로딩 화면을 비활성화해 렌더링·업데이트·레이캐스트 비용을 제거함.
        /// </summary>
        public void Hide()
        {
            _isFadingOut = false;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }

            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void UpdateFadeOut(float dt)
        {
            if (!_isFadingOut) return;

            if (_visualProgress < 0.995f && _catchUpElapsed < MaxCatchUpWaitSeconds)
            {
                _catchUpElapsed += dt;
                return;
            }

            if (_holdElapsed < CompleteHoldSeconds)
            {
                _holdElapsed += dt;
                return;
            }

            if (_fadeDuration <= 0f)
            {
                Hide();
                return;
            }

            _fadeElapsed += dt;
            float t = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
            SetAlpha(1f - t);

            if (t >= 1f)
                Hide();
        }

        private void ApplyVisualProgress(float progress)
        {
            _visualProgress = Mathf.Clamp01(progress);

            if (progressFillRect != null)
            {
                Vector2 anchorMax = progressFillRect.anchorMax;
                anchorMax.x = _visualProgress;
                progressFillRect.anchorMax = anchorMax;
            }

            if (percentText != null)
                percentText.text = $"{Mathf.RoundToInt(_visualProgress * 100f)}%";
        }

        private void RefreshStatusText(bool force)
        {
            if (statusText == null) return;

            if (_isError || _targetProgress >= 1f)
            {
                if (force || statusText.text != _baseStatusMessage)
                    statusText.text = _baseStatusMessage;
                return;
            }

            int dotCount = Mathf.FloorToInt(Time.unscaledTime / 0.35f) % 4;
            if (!force && dotCount == _lastDotCount) return;

            _lastDotCount = dotCount;
            string dots = dotCount switch
            {
                1 => ".",
                2 => "..",
                3 => "...",
                _ => string.Empty
            };
            statusText.text = $"{_baseStatusMessage}{dots}";
        }

        private void ApplyRandomTip()
        {
            if (tipText == null || loadingTips == null || loadingTips.Length == 0)
                return;

            int idx = Random.Range(0, loadingTips.Length);
            tipText.text = loadingTips[idx];
        }
    }
}
