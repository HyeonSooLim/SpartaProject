using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 상세 패시브 재활용 스크롤 뷰에서 단일 패시브 행 템플릿으로 사용되는 아이템.
    /// </summary>
    public sealed class CompanionPassiveRowItem : MonoBehaviour
    {
        [SerializeField] private Text typeTitleText;
        [SerializeField] private Text descriptionText;
        [SerializeField] private Text levelText;
        [SerializeField] private Button actionButton;
        [SerializeField] private Text actionButtonText;

        private int _boundIndex;
        private Action<int> _onActionClicked;

        private void Awake()
        {
            if (actionButton != null)
                actionButton.onClick.AddListener(() => _onActionClicked?.Invoke(_boundIndex));
        }

        public void Bind(int index, CompanionPassiveView.PassiveRowDisplayData data, Action<int> onActionClicked)
        {
            _boundIndex = index;
            _onActionClicked = onActionClicked;

            if (typeTitleText != null) typeTitleText.text = data.TypeTitle;
            if (descriptionText != null) descriptionText.text = data.Description;

            if (!data.IsUnlocked)
            {
                if (levelText != null) levelText.text = data.CanUnlockNow ? "개방 가능" : "상위 개방 필요";
                if (actionButtonText != null) actionButtonText.text = $"개방\n{data.Cost:N0}";
                if (actionButton != null) actionButton.interactable = data.CanUnlockNow && data.CanAfford;
            }
            else
            {
                bool isMax = data.Level >= data.MaxLevel;
                if (levelText != null) levelText.text = $"Lv. {data.Level} / {data.MaxLevel}";
                if (actionButtonText != null) actionButtonText.text = isMax ? "MAX" : $"강화\n{data.Cost:N0}";
                if (actionButton != null) actionButton.interactable = !isMax && data.CanAfford;
            }
        }
    }
}
