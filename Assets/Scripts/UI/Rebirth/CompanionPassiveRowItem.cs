using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 상세 패시브 재활용 스크롤 뷰에서 단일 패시브 행 템플릿으로 사용되는 아이템.
    /// </summary>
    public sealed class CompanionPassiveRowItem : MonoBehaviour
    {
        [SerializeField] private TMP_Text typeTitleText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Button actionButton;
        [SerializeField] private TMP_Text actionButtonText;

        private int _boundIndex;
        private Action<int> _onActionClicked;

        private void Awake()
        {
            if (actionButton != null)
                actionButton.onClick.AddListener(() => _onActionClicked?.Invoke(_boundIndex));
        }

        /// <summary>
        /// 순차 강화 노드 데이터를 행 UI(제목, 설명, 변화량, 버튼 상태)에 바인딩함.
        /// </summary>
        public void Bind(int index, CompanionPassiveView.PassiveRowDisplayData data, Action<int> onActionClicked)
        {
            _boundIndex = index;
            _onActionClicked = onActionClicked;

            if (typeTitleText != null) typeTitleText.text = data.TypeTitle;
            if (descriptionText != null) descriptionText.text = data.Description;
            if (levelText != null) levelText.text = data.ProgressText;

            if (data.IsCompleted)
            {
                if (actionButtonText != null)
                    actionButtonText.text = data.IsUnlockOnly ? "개방 완료" : "완료";
                if (actionButton != null)
                    actionButton.interactable = false;
            }
            else if (data.CanPurchaseNow)
            {
                if (actionButtonText != null)
                    actionButtonText.text = data.IsUnlockOnly ? $"개방\n{data.Cost:N0}" : $"강화\n{data.Cost:N0}";
                if (actionButton != null)
                    actionButton.interactable = data.CanAfford;
            }
            else
            {
                if (actionButtonText != null)
                    actionButtonText.text = $"잠금\n{data.Cost:N0}";
                if (actionButton != null)
                    actionButton.interactable = false;
            }
        }
    }
}
