using UnityEngine;

namespace SpartaGame.Combat
{
    /// <summary>
    /// pixelfx에서 추출한 스프라이트 시트 프레임 배열을 재생 구간 트림, 속도 배율, 끝 페이드아웃과 함께 GC 할당 없이 재생하는 컴포넌트.
    /// </summary>
    public sealed class SpriteSheetEffectPlayer : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float[] frameDurations;
        [SerializeField] private bool loop;
        [SerializeField] private float defaultFps = 24f;
        [SerializeField, Min(0.05f)] private float playbackSpeed = 1f;

        [Header("구간 및 소멸 연출")]
        [SerializeField, Min(0)] private int startFrame;
        [SerializeField] private int endFrame = -1;
        [SerializeField, Min(0)] private int fadeOutFrames = 2;

        private int _currentIndex;
        private float _frameElapsed;
        private bool _isFinished;
        private float _runtimeSpeedMultiplier = 1f;
        private Color _baseColor = Color.white;
        private bool _hasBaseColor;

        private float EffectiveSpeed => Mathf.Max(0.05f, playbackSpeed) * Mathf.Max(0.05f, _runtimeSpeedMultiplier);

        private int EffectiveStartFrame =>
            frames == null || frames.Length == 0 ? 0 : Mathf.Clamp(startFrame, 0, frames.Length - 1);

        private int EffectiveEndFrame =>
            frames == null || frames.Length == 0
                ? -1
                : (endFrame >= 0 ? Mathf.Clamp(endFrame, EffectiveStartFrame, frames.Length - 1) : frames.Length - 1);

        /// <summary>
        /// 보유한 유효 프레임 수를 반환함.
        /// </summary>
        public int FrameCount => frames != null ? frames.Length : 0;

        /// <summary>
        /// 재생 구간 트림과 속도 배율을 반영해 1회 재생하는 데 걸리는 총 시간(초)을 반환함.
        /// </summary>
        public float TotalDuration
        {
            get
            {
                if (frames == null || frames.Length == 0) return 0f;

                int startIdx = EffectiveStartFrame;
                int endIdx = EffectiveEndFrame;
                if (endIdx < startIdx) return 0f;

                float total = 0f;
                float fallbackStep = defaultFps > 0.01f ? 1f / defaultFps : 1f / 24f;
                for (int i = startIdx; i <= endIdx; i++)
                {
                    float dur = (frameDurations != null && i < frameDurations.Length && frameDurations[i] > 0f)
                        ? frameDurations[i]
                        : fallbackStep;
                    total += dur;
                }
                return total / EffectiveSpeed;
            }
        }

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (spriteRenderer != null && !_hasBaseColor)
            {
                _baseColor = spriteRenderer.color;
                _hasBaseColor = true;
            }
        }

        /// <summary>
        /// 에디터 임포터에서 스프라이트 프레임, 지속 시간 및 루프 여부를 설정함.
        /// </summary>
        public void Configure(SpriteRenderer targetRenderer, Sprite[] newFrames, float[] newDurations, bool isLoop, float fps)
        {
            spriteRenderer = targetRenderer;
            frames = newFrames;
            frameDurations = newDurations;
            loop = isLoop;
            defaultFps = fps > 0.01f ? fps : 24f;

            if (frames != null && endFrame >= frames.Length)
                endFrame = -1;

            if (spriteRenderer != null)
            {
                _baseColor = spriteRenderer.color;
                _hasBaseColor = true;
            }
        }

        /// <summary>
        /// 런타임 배속 배율을 적용하고 애니메이션을 시작 프레임 상태로 초기화함.
        /// </summary>
        public void ResetAnimation(float runtimeSpeedMultiplier = 1f)
        {
            _frameElapsed = 0f;
            _isFinished = false;
            _runtimeSpeedMultiplier = Mathf.Max(0.05f, runtimeSpeedMultiplier);

            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();

            if (spriteRenderer != null && !_hasBaseColor)
            {
                _baseColor = spriteRenderer.color;
                _hasBaseColor = true;
            }

            if (frames == null || frames.Length == 0)
                return;

            _currentIndex = EffectiveStartFrame;
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.color = _baseColor;
                spriteRenderer.sprite = frames[_currentIndex];
            }
        }

        /// <summary>
        /// 재생 속도 배율·프레임 트림·페이드아웃을 반영해 다음 프레임으로 진행함. 완료 시 true를 반환함.
        /// </summary>
        public bool Step(float deltaTime)
        {
            if (_isFinished || frames == null || frames.Length == 0)
                return _isFinished;

            int startIdx = EffectiveStartFrame;
            int endIdx = EffectiveEndFrame;

            _frameElapsed += deltaTime * EffectiveSpeed;
            float stepDuration = GetFrameDuration(_currentIndex);

            while (_frameElapsed >= stepDuration)
            {
                _frameElapsed -= stepDuration;
                _currentIndex++;

                if (_currentIndex > endIdx)
                {
                    if (loop)
                    {
                        _currentIndex = startIdx;
                    }
                    else
                    {
                        _currentIndex = endIdx;
                        _isFinished = true;
                        if (spriteRenderer != null)
                        {
                            spriteRenderer.color = _baseColor;
                            spriteRenderer.enabled = false;
                        }
                        return true;
                    }
                }

                if (spriteRenderer != null)
                    spriteRenderer.sprite = frames[_currentIndex];

                stepDuration = GetFrameDuration(_currentIndex);
            }

            ApplyFadeOutIfNeeded(startIdx, endIdx, stepDuration);
            return false;
        }

        private void ApplyFadeOutIfNeeded(int startIdx, int endIdx, float stepDuration)
        {
            if (loop || fadeOutFrames <= 0 || spriteRenderer == null)
                return;

            int fadeStart = Mathf.Max(startIdx, endIdx - fadeOutFrames + 1);
            if (_currentIndex < fadeStart)
                return;

            float frameFraction = stepDuration > 0.0001f ? Mathf.Clamp01(_frameElapsed / stepDuration) : 0f;
            float fadeSpan = Mathf.Max(1, endIdx - fadeStart + 1);
            float tFade = Mathf.Clamp01(((_currentIndex - fadeStart) + frameFraction) / fadeSpan);

            Color c = _baseColor;
            c.a = _baseColor.a * (1f - tFade);
            spriteRenderer.color = c;
        }

        private float GetFrameDuration(int index)
        {
            if (frameDurations != null && index >= 0 && index < frameDurations.Length && frameDurations[index] > 0f)
                return frameDurations[index];

            return defaultFps > 0.01f ? 1f / defaultFps : 1f / 24f;
        }
    }
}
