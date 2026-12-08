using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 타이틀 화면 UI View. 제목 텍스트와 게임 시작 버튼을 제공함.
    /// </summary>
    public sealed class TitleView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private Button startButton;

        public Button StartButton => startButton;

        public event Action OnStartButtonClicked;

        private void Awake()
        {
            if (startButton != null)
                startButton.onClick.AddListener(() => OnStartButtonClicked?.Invoke());
        }

        public void SetTexts(string title, string subtitle = null)
        {
            if (titleText != null && !string.IsNullOrEmpty(title))
                titleText.text = title;

            if (subtitleText != null && subtitle != null)
                subtitleText.text = subtitle;
        }
    }
}
