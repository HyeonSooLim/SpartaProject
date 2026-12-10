using System;
using System.Collections.Generic;
using GameArch.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// RecycledScrollView를 사용해 동료 강화 3열 그리드 및 개별 동료 패시브 순차 해금/강화 리스트를 표시하는 View.
    /// </summary>
    public sealed class CompanionPassiveView : MonoBehaviour
    {
        public struct GridCellDisplayData
        {
            public bool IsUnlocked;
            public string Name;
            public int TotalPassiveLevel;
            public Sprite Icon;
        }

        /// <summary>
        /// 동료 패시브 상세 행에 바인딩할 표시 데이터.
        /// </summary>
        public struct PassiveRowDisplayData
        {
            public string TypeTitle;
            public string Description;
            public string ProgressText;
            public bool IsCompleted;
            public bool CanPurchaseNow;
            public bool IsUnlockOnly;
            public double Cost;
            public bool CanAfford;
        }

        [Header("Grid Modal (Screen 3)")]
        [SerializeField] private GameObject gridModalRoot;
        [SerializeField] private TMP_Text gridRebirthPointText;
        [SerializeField] private RecycledScrollView gridScrollView;
        [SerializeField] private Button unlockNextCompanionButton;
        [SerializeField] private TMP_Text unlockNextCompanionCostText;
        [SerializeField] private Button closeGridButton;

        [Header("Detail Modal (Companion Passives)")]
        [SerializeField] private GameObject detailModalRoot;
        [SerializeField] private TMP_Text detailHeaderText;
        [SerializeField] private TMP_Text detailRebirthPointText;
        [SerializeField] private RecycledScrollView detailScrollView;
        [SerializeField] private Button closeDetailButton;

        private readonly List<GridCellDisplayData> _gridCellsBuffer = new(16);
        private readonly List<PassiveRowDisplayData> _detailRowsBuffer = new(8);
        private Action<int, GameObject> _cachedGridBind;
        private Action<int, GameObject> _cachedDetailBind;

        public RecycledScrollView GridScrollView => gridScrollView;
        public RecycledScrollView DetailScrollView => detailScrollView;

        public event Action<int> OnGridCellClicked;
        public event Action OnUnlockNextCompanionClicked;
        public event Action OnCloseGridClicked;
        public event Action<int> OnPassiveRowActionClicked;
        public event Action OnCloseDetailClicked;

        private void Awake()
        {
            _cachedGridBind = BindGridCell;
            _cachedDetailBind = BindDetailRow;

            if (gridScrollView != null)
                gridScrollView.Initialize(_cachedGridBind);
            if (detailScrollView != null)
                detailScrollView.Initialize(_cachedDetailBind);

            if (unlockNextCompanionButton != null)
                unlockNextCompanionButton.onClick.AddListener(() => OnUnlockNextCompanionClicked?.Invoke());
            if (closeGridButton != null)
                closeGridButton.onClick.AddListener(() => OnCloseGridClicked?.Invoke());
            if (closeDetailButton != null)
                closeDetailButton.onClick.AddListener(() => OnCloseDetailClicked?.Invoke());
        }

        public void ShowGrid()
        {
            if (gridModalRoot != null)
            {
                if (!gridModalRoot.activeSelf)
                    gridModalRoot.SetActive(true);
            }
            else if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            HideDetail();
        }

        public void HideAll()
        {
            HideDetail();
            if (gridModalRoot != null) gridModalRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        public void ShowDetail()
        {
            if (detailModalRoot != null)
                detailModalRoot.SetActive(true);
        }

        public void HideDetail()
        {
            if (detailModalRoot != null)
                detailModalRoot.SetActive(false);
        }

        public void RenderGrid(
            double rebirthPoints,
            IReadOnlyList<GridCellDisplayData> cells,
            bool hasNextLocked,
            double unlockCost,
            bool canAffordUnlock)
        {
            if (gridRebirthPointText != null)
                gridRebirthPointText.text = $"환생 포인트: {rebirthPoints:N0}";

            _gridCellsBuffer.Clear();
            if (cells != null)
            {
                for (int i = 0; i < cells.Count; i++)
                    _gridCellsBuffer.Add(cells[i]);
            }

            if (gridScrollView != null)
            {
                gridScrollView.SetItemCount(_gridCellsBuffer.Count, resetScrollPosition: false);
                gridScrollView.RefreshVisible();
            }

            if (unlockNextCompanionButton != null)
                unlockNextCompanionButton.interactable = hasNextLocked && canAffordUnlock;
            if (unlockNextCompanionCostText != null)
                unlockNextCompanionCostText.text = hasNextLocked ? $"잠금 해제\n{unlockCost:N0}" : "모두 해금됨";
        }

        public void RenderDetail(string companionName, double rebirthPoints, IReadOnlyList<PassiveRowDisplayData> rows)
        {
            if (detailHeaderText != null)
                detailHeaderText.text = $"{companionName} 패시브 강화";
            if (detailRebirthPointText != null)
                detailRebirthPointText.text = $"환생 포인트: {rebirthPoints:N0}";

            _detailRowsBuffer.Clear();
            if (rows != null)
            {
                for (int i = 0; i < rows.Count; i++)
                    _detailRowsBuffer.Add(rows[i]);
            }

            if (detailScrollView != null)
            {
                detailScrollView.SetItemCount(_detailRowsBuffer.Count, resetScrollPosition: false);
                detailScrollView.RefreshVisible();
            }
        }

        private void BindGridCell(int index, GameObject cellGo)
        {
            if (index < 0 || index >= _gridCellsBuffer.Count) return;
            var item = cellGo.GetComponent<CompanionGridCellItem>();
            if (item != null)
                item.Bind(index, _gridCellsBuffer[index], HandleGridCellClick);
        }

        private void BindDetailRow(int index, GameObject cellGo)
        {
            if (index < 0 || index >= _detailRowsBuffer.Count) return;
            var item = cellGo.GetComponent<CompanionPassiveRowItem>();
            if (item != null)
                item.Bind(index, _detailRowsBuffer[index], HandlePassiveRowAction);
        }

        private void HandleGridCellClick(int index) => OnGridCellClicked?.Invoke(index);
        private void HandlePassiveRowAction(int index) => OnPassiveRowActionClicked?.Invoke(index);
    }
}
