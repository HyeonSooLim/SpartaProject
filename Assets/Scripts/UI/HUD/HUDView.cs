using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 레퍼런스 기본 화면(상단 보석/골드/미니맵/스테이지/적 카운트, 하단 환생/진형 버튼)을 표시하는 HUD View.
    /// </summary>
    public sealed class HUDView : MonoBehaviour
    {
        [Header("Top Left")]
        [SerializeField] private TMP_Text gemText;
        [SerializeField] private Button formationButton;

        [Header("Top Center")]
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private TMP_Text goldMultiplierText;

        [Header("Top Right (Minimap & Stage)")]
        [SerializeField] private TMP_Text stageText;
        [SerializeField] private TMP_Text monsterProgressText;

        [Header("Bottom Navigation")]
        [SerializeField] private Button rebirthButton;
        [SerializeField] private TMP_Text rebirthButtonText;
        [SerializeField] private Button titleButton;

        public Button TitleButton => titleButton;

        public event Action OnFormationButtonClicked;
        public event Action OnRebirthButtonClicked;
        public event Action OnTitleButtonClicked;

        private void Awake()
        {
            if (formationButton != null)
                formationButton.onClick.AddListener(() => OnFormationButtonClicked?.Invoke());
            if (rebirthButton != null)
                rebirthButton.onClick.AddListener(() => OnRebirthButtonClicked?.Invoke());
            if (titleButton != null)
                titleButton.onClick.AddListener(() => OnTitleButtonClicked?.Invoke());
        }

        public void Render(HUDModel model)
        {
            if (model == null) return;

            if (gemText != null)
                gemText.text = $"{model.Gems:N0}";
            if (goldText != null)
                goldText.text = $"{model.Gold:N0}";
            if (goldMultiplierText != null)
                goldMultiplierText.text = $"x{model.GoldMultiplier:F2}";
            if (stageText != null)
                stageText.text = $"스테이지 {model.StageText}";
            if (monsterProgressText != null)
                monsterProgressText.text = $"{model.DefeatedMonsters} / {model.TotalMonsters}";

            if (rebirthButtonText != null)
                rebirthButtonText.text = model.CanRebirth ? "환생 (가능)" : "환생";
        }
    }
}
