using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 영입 모달의 재활용 스크롤 뷰에서 단일 후보 카드 슬롯으로 사용되는 아이템.
    /// </summary>
    public sealed class CompanionOfferItem : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private Button selectButton;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text statsText;

        private int _boundIndex;
        private Action<int> _onSelected;

        private void Awake()
        {
            if (selectButton != null)
                selectButton.onClick.AddListener(HandleSelectClicked);
        }

        /// <summary>
        /// 후보 동료 데이터와 선택 콜백을 카드 UI에 바인딩함.
        /// </summary>
        public void Bind(int index, CompanionPickView.OfferDisplayData data, Action<int> onSelected)
        {
            _boundIndex = index;
            _onSelected = onSelected;

            if (iconImage != null)
            {
                iconImage.sprite = data.Icon;
                iconImage.preserveAspect = true;
                iconImage.enabled = data.Icon != null;
                iconImage.color = Color.white;
            }

            if (titleText != null)
                titleText.text = $"{data.Name} [{data.RoleText}]";

            if (statsText != null)
            {
                string aoeText = data.AoeRadius > 0f ? $"범위 {data.AoeRadius:F1}" : "단일";
                statsText.text = $"공격력: {data.Damage:N0}\n쿨타임: {data.Cooldown:F1}초\n사거리: {data.Range:F1} ({aoeText})";
            }
        }

        private void HandleSelectClicked() => _onSelected?.Invoke(_boundIndex);
    }
}
