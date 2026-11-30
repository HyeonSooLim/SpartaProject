using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 환생 화면의 플레이어 패시브 재활용 스크롤 뷰에서 단일 패시브 카드 템플릿으로 사용되는 아이템.
    /// </summary>
    public sealed class PlayerPassiveRowItem : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text valueChangeText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private TMP_Text costText;

        private int _boundPassiveId;
        private Action<int> _onUpgradeClicked;

        private void Awake()
        {
            if (upgradeButton != null)
                upgradeButton.onClick.AddListener(() => _onUpgradeClicked?.Invoke(_boundPassiveId));
        }

        public void Bind(RebirthView.PlayerPassiveDisplayData data, Action<int> onUpgradeClicked)
        {
            _boundPassiveId = data.PassiveId;
            _onUpgradeClicked = onUpgradeClicked;

            if (titleText != null) titleText.text = data.Title;
            if (descriptionText != null) descriptionText.text = data.Description;
            if (valueChangeText != null) valueChangeText.text = data.ValueChange;
            if (levelText != null) levelText.text = $"Lv. {data.Level}";

            bool isMax = data.Level >= data.MaxLevel;
            if (costText != null)
                costText.text = isMax ? "MAX" : $"강화\n{data.UpgradeCost:N0}";
            if (upgradeButton != null)
                upgradeButton.interactable = !isMax && data.CanAfford;
        }
    }
}
