using System;
using System.Collections.Generic;
using GameArch.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 레퍼런스 환생 화면(좌측 상단 환생 포인트, 환생 실행 + 확인 팝업, 중앙 RecycledScrollView 플레이어 패시브,
    /// 하단 잠금 해제 & 동료 강화) View.
    /// </summary>
    public sealed class RebirthView : MonoBehaviour
    {
        public struct PlayerPassiveDisplayData
        {
            public int PassiveId;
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
        [SerializeField] private TMP_Text rebirthPointText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private Button openConfirmRebirthButton;
        [SerializeField] private TMP_Text openConfirmRebirthLabel;
        [SerializeField] private RecycledScrollView passiveScrollView;
        [SerializeField] private Button unlockPassiveButton;
        [SerializeField] private TMP_Text unlockPassiveCostText;
        [SerializeField] private Button companionUpgradeButton;
        [SerializeField] private Button closeButton;

        [Header("Confirm Sub-Popup")]
        [SerializeField] private GameObject confirmModalRoot;
        [SerializeField] private TMP_Text confirmSummaryText;
        [SerializeField] private Button confirmExecuteButton;
        [SerializeField] private Button confirmCancelButton;

        private readonly List<PlayerPassiveDisplayData> _unlockedPassivesBuffer = new(8);
        private Action<int, GameObject> _cachedBindAction;

        public RecycledScrollView PassiveScrollView => passiveScrollView;
        public bool IsConfirmOpen => confirmModalRoot != null && confirmModalRoot.activeSelf;

        public event Action OnRequestRebirthConfirm;
        public event Action OnConfirmRebirthExecute;
        public event Action OnCancelRebirthConfirm;
        public event Action<int> OnUpgradePlayerPassiveClicked;
        public event Action OnUnlockNextPassiveClicked;
        public event Action OnOpenCompanionUpgradeClicked;
        public event Action OnCloseClicked;

        private void Awake()
        {
            _cachedBindAction = BindPassiveCell;
            if (passiveScrollView != null)
                passiveScrollView.Initialize(_cachedBindAction);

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
        }

        public void Show()
        {
            if (modalRoot != null)
            {
                if (!modalRoot.activeSelf)
                    modalRoot.SetActive(true);
            }
            else if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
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

            _unlockedPassivesBuffer.Clear();
            if (passives != null)
            {
                for (int i = 0; i < passives.Count; i++)
                {
                    if (passives[i].IsUnlocked)
                        _unlockedPassivesBuffer.Add(passives[i]);
                }
            }

            if (passiveScrollView != null)
            {
                passiveScrollView.SetItemCount(_unlockedPassivesBuffer.Count, resetScrollPosition: false);
                passiveScrollView.RefreshVisible();
            }

            if (unlockPassiveButton != null)
                unlockPassiveButton.interactable = hasLockedPassive && canAffordUnlock;
            if (unlockPassiveCostText != null)
                unlockPassiveCostText.text = hasLockedPassive ? $"잠금 해제\n{nextUnlockCost:N0}" : "모두 해금됨";
        }

        private void BindPassiveCell(int index, GameObject cellGo)
        {
            if (index < 0 || index >= _unlockedPassivesBuffer.Count) return;
            var item = cellGo.GetComponent<PlayerPassiveRowItem>();
            if (item != null)
                item.Bind(_unlockedPassivesBuffer[index], HandleUpgradeClick);
        }

        private void HandleUpgradeClick(int passiveId) => OnUpgradePlayerPassiveClicked?.Invoke(passiveId);
    }
}
