using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 레퍼런스 환생 화면(좌측 상단 환생 포인트, 환생 실행 + 확인 팝업, 중앙 플레이어 패시브, 하단 잠금 해제 & 동료 강화) View.
    /// </summary>
    public sealed class RebirthView : MonoBehaviour
    {
        [Serializable]
        public sealed class PlayerPassiveCardSlot
        {
            public GameObject Root;
            public Text TitleText;
            public Text DescriptionText;
            public Text ValueChangeText;
            public Text LevelText;
            public Button UpgradeButton;
            public Text CostText;
        }

        public struct PlayerPassiveDisplayData
        {
            public bool IsUnlocked;
            public string Title;
            public string Description;
            public string ValueChange;
            public int Level;
            public int MaxLevel;
            public double UpgradeCost;
            public bool CanAfford;
        }

        [Header("Main Modal")]
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Text rebirthPointText;
        [SerializeField] private Text infoText;
        [SerializeField] private Button openConfirmRebirthButton;
        [SerializeField] private Text openConfirmRebirthLabel;
        [SerializeField] private PlayerPassiveCardSlot[] passiveSlots;
        [SerializeField] private Button unlockPassiveButton;
        [SerializeField] private Text unlockPassiveCostText;
        [SerializeField] private Button companionUpgradeButton;
        [SerializeField] private Button closeButton;

        [Header("Confirm Sub-Popup")]
        [SerializeField] private GameObject confirmModalRoot;
        [SerializeField] private Text confirmSummaryText;
        [SerializeField] private Button confirmExecuteButton;
        [SerializeField] private Button confirmCancelButton;

        public event Action OnRequestRebirthConfirm;
        public event Action OnConfirmRebirthExecute;
        public event Action OnCancelRebirthConfirm;
        public event Action<int> OnUpgradePlayerPassiveClicked;
        public event Action OnUnlockNextPassiveClicked;
        public event Action OnOpenCompanionUpgradeClicked;
        public event Action OnCloseClicked;

        private void Awake()
        {
            if (openConfirmRebirthButton != null)
                openConfirmRebirthButton.onClick.AddListener(() => OnRequestRebirthConfirm?.Invoke());
            if (confirmExecuteButton != null)
                confirmExecuteButton.onClick.AddListener(() => OnConfirmRebirthExecute?.Invoke());
            if (confirmCancelButton != null)
                confirmCancelButton.onClick.AddListener(() => OnCancelRebirthConfirm?.Invoke());
            if (unlockPassiveButton != null)
                unlockPassiveButton.onClick.AddListener(() => OnUnlockNextPassiveClicked?.Invoke());
            if (companionUpgradeButton != null)
                companionUpgradeButton.onClick.AddListener(() => OnOpenCompanionUpgradeClicked?.Invoke());
            if (closeButton != null)
                closeButton.onClick.AddListener(() => OnCloseClicked?.Invoke());

            if (passiveSlots != null)
            {
                for (int i = 0; i < passiveSlots.Length; i++)
                {
                    int idx = i;
                    if (passiveSlots[i]?.UpgradeButton != null)
                        passiveSlots[i].UpgradeButton.onClick.AddListener(() => OnUpgradePlayerPassiveClicked?.Invoke(idx));
                }
            }
        }

        public void Show()
        {
            if (modalRoot != null) modalRoot.SetActive(true);
            else gameObject.SetActive(true);
            HideConfirm();
        }

        public void Hide()
        {
            HideConfirm();
            if (modalRoot != null) modalRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        public void ShowConfirm(double expectedPoints)
        {
            if (confirmModalRoot != null)
                confirmModalRoot.SetActive(true);
            if (confirmSummaryText != null)
            {
                confirmSummaryText.text =
                    $"지금 환생하면 <color=#38E5FF>+{expectedPoints:N0} 환생 포인트</color>를 획득합니다.\n\n" +
                    "• 초기화: 스테이지(1-1), 골드(0), 동료 레벨(1), 배치 동료(기본 1명)\n" +
                    "• 유지: 환생 포인트, 보석, 개방/강화한 모든 패시브";
            }
        }

        public void HideConfirm()
        {
            if (confirmModalRoot != null)
                confirmModalRoot.SetActive(false);
        }

        public void Render(
            double rebirthPoints,
            bool canRebirth,
            double expectedPoints,
            IReadOnlyList<PlayerPassiveDisplayData> passives,
            bool hasLockedPassive,
            double nextUnlockCost,
            bool canAffordUnlock)
        {
            if (rebirthPointText != null)
                rebirthPointText.text = $"환생 포인트: {rebirthPoints:N0}";

            if (infoText != null)
            {
                infoText.text = canRebirth
                    ? $"환생하여 환생 포인트(+{expectedPoints:N0})를 획득하세요.\n골드, 동료, 스테이지 진행도는 사라지지만\n환생 포인트, 패시브 강화, 보석은 유지됩니다."
                    : "스테이지 1-3 도달 시 환생할 수 있습니다.\n골드, 동료, 스테이지 진행도는 사라지지만\n환생 포인트, 패시브 강화, 보석은 유지됩니다.";
            }

            if (openConfirmRebirthButton != null)
                openConfirmRebirthButton.interactable = canRebirth;
            if (openConfirmRebirthLabel != null)
                openConfirmRebirthLabel.text = canRebirth ? $"환생 (+{expectedPoints:N0})" : "환생 (1-3 해금)";

            if (passiveSlots != null)
            {
                int count = passives != null ? passives.Count : 0;
                for (int i = 0; i < passiveSlots.Length; i++)
                {
                    var slot = passiveSlots[i];
                    if (slot == null || slot.Root == null) continue;

                    if (i >= count || !passives[i].IsUnlocked)
                    {
                        slot.Root.SetActive(false);
                        continue;
                    }

                    var d = passives[i];
                    slot.Root.SetActive(true);
                    if (slot.TitleText != null) slot.TitleText.text = d.Title;
                    if (slot.DescriptionText != null) slot.DescriptionText.text = d.Description;
                    if (slot.ValueChangeText != null) slot.ValueChangeText.text = d.ValueChange;
                    if (slot.LevelText != null) slot.LevelText.text = $"Lv. {d.Level}";
                    if (slot.CostText != null)
                        slot.CostText.text = d.Level >= d.MaxLevel ? "MAX" : $"강화\n{d.UpgradeCost:N0}";
                    if (slot.UpgradeButton != null)
                        slot.UpgradeButton.interactable = d.Level < d.MaxLevel && d.CanAfford;
                }
            }

            if (unlockPassiveButton != null)
                unlockPassiveButton.interactable = hasLockedPassive && canAffordUnlock;
            if (unlockPassiveCostText != null)
                unlockPassiveCostText.text = hasLockedPassive ? $"잠금 해제\n{nextUnlockCost:N0}" : "모두 해금됨";
        }
    }
}
