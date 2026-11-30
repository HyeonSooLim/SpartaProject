using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// UpgradePanel 재활용 스크롤 뷰에서 단일 슬롯 템플릿으로 사용되는 동료 강화/영입/잠금 안내 행 아이템.
    /// </summary>
    public sealed class CompanionRowItem : MonoBehaviour
    {
        public enum RowKind
        {
            Companion = 0,
            RecruitGold = 1,
            LockedRebirth = 2
        }

        [Header("Mode Roots")]
        [SerializeField] private GameObject companionModeRoot;
        [SerializeField] private GameObject recruitModeRoot;
        [SerializeField] private GameObject lockedModeRoot;

        [Header("Companion Mode")]
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image cooldownFillImage;
        [SerializeField] private TMP_Text dpsText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Image[] tierSquares;
        [SerializeField] private Image expFillBar;
        [SerializeField] private Button levelUpButton;
        [SerializeField] private TMP_Text costText;

        [Header("Recruit Mode")]
        [SerializeField] private TMP_Text recruitMessageText;
        [SerializeField] private Button recruitButton;
        [SerializeField] private TMP_Text recruitCostText;

        [Header("Locked Mode")]
        [SerializeField] private TMP_Text lockedNoticeText;

        private static readonly Color s_TierFilledColor = new(0.20f, 0.85f, 1.00f, 1f);
        private static readonly Color s_TierEmptyColor = new(0.15f, 0.19f, 0.28f, 1f);

        private int _boundIndex;
        private Action<int> _onLevelUpClicked;
        private Action _onRecruitClicked;

        private void Awake()
        {
            if (levelUpButton != null)
                levelUpButton.onClick.AddListener(() => _onLevelUpClicked?.Invoke(_boundIndex));
            if (recruitButton != null)
                recruitButton.onClick.AddListener(() => _onRecruitClicked?.Invoke());
        }

        public void BindCompanion(
            int index,
            UpgradeView.RowDisplayData data,
            Action<int> onLevelUpClicked)
        {
            _boundIndex = index;
            _onLevelUpClicked = onLevelUpClicked;
            _onRecruitClicked = null;

            SetActiveMode(RowKind.Companion);

            if (iconImage != null)
            {
                iconImage.sprite = data.Icon;
                iconImage.preserveAspect = true;
                iconImage.color = data.Icon != null ? Color.white : data.RoleColor;
            }
            if (nameText != null) nameText.text = data.Name;
            if (cooldownFillImage != null) cooldownFillImage.fillAmount = data.CooldownProgress;
            if (dpsText != null) dpsText.text = $"DPS {data.Dps:F1}/초";
            if (levelText != null) levelText.text = $"Lv. {data.Level}";

            if (tierSquares != null)
            {
                for (int t = 0; t < tierSquares.Length; t++)
                {
                    if (tierSquares[t] == null) continue;
                    tierSquares[t].gameObject.SetActive(t < data.MaxUpgradeTier);
                    tierSquares[t].color = t < data.UpgradeTier ? s_TierFilledColor : s_TierEmptyColor;
                }
            }

            if (expFillBar != null)
                expFillBar.fillAmount = Mathf.Clamp01(data.ExpProgress);
            if (costText != null)
                costText.text = $"강화\n{data.LevelUpCost:N0}G";
            if (levelUpButton != null)
                levelUpButton.interactable = data.CanAfford;
        }

        public void BindRecruit(double recruitCost, bool canAfford, Action onRecruitClicked)
        {
            _boundIndex = -1;
            _onLevelUpClicked = null;
            _onRecruitClicked = onRecruitClicked;

            SetActiveMode(RowKind.RecruitGold);

            if (recruitMessageText != null)
                recruitMessageText.text = $"{recruitCost:N0}의 골드가 필요합니다.";
            if (recruitButton != null)
                recruitButton.interactable = canAfford;
            if (recruitCostText != null)
                recruitCostText.text = $"영입\n{recruitCost:N0}G";
        }

        public void BindLockedNotice()
        {
            _boundIndex = -1;
            _onLevelUpClicked = null;
            _onRecruitClicked = null;

            SetActiveMode(RowKind.LockedRebirth);

            if (lockedNoticeText != null)
                lockedNoticeText.text = "환생으로 슬롯 추가 잠금 해제";
        }

        public void SetCooldownFill(float progress)
        {
            if (cooldownFillImage != null && companionModeRoot != null && companionModeRoot.activeSelf)
                cooldownFillImage.fillAmount = progress;
        }

        private void SetActiveMode(RowKind kind)
        {
            if (companionModeRoot != null) companionModeRoot.SetActive(kind == RowKind.Companion);
            if (recruitModeRoot != null) recruitModeRoot.SetActive(kind == RowKind.RecruitGold);
            if (lockedModeRoot != null) lockedModeRoot.SetActive(kind == RowKind.LockedRebirth);
        }
    }
}
