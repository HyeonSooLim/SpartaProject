using System;
using System.Collections.Generic;
using GameArch.UI;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// RecycledScrollView를 사용해 화면에 보이는 동료 슬롯 카드만 생성·재사용하는 하단 강화 패널 View.
    /// </summary>
    public sealed class UpgradeView : MonoBehaviour
    {
        public struct RowDisplayData
        {
            public string Name;
            public int Level;
            public int UpgradeTier;
            public int MaxUpgradeTier;
            public float ExpProgress;
            public float CooldownProgress;
            public double Dps;
            public double LevelUpCost;
            public bool CanAfford;
            public Color RoleColor;
            public Sprite Icon;
        }

        [SerializeField] private RecycledScrollView scrollView;

        private readonly List<RowDisplayData> _rowsBuffer = new(8);
        private bool _hasRecruitRow;
        private bool _canAffordRecruit;
        private double _recruitCost;
        private bool _hasLockedNotice;

        private IReadOnlyList<float> _pendingCooldownProgresses;
        private Action<int, GameObject> _cachedBindAction;
        private Action<int, GameObject> _cachedCooldownVisitor;

        public RecycledScrollView ScrollView => scrollView;

        public event Action<int> OnLevelUpRowClicked;
        public event Action OnRecruitButtonClicked;

        private void Awake()
        {
            _cachedBindAction = BindCell;
            _cachedCooldownVisitor = UpdateCellCooldown;

            if (scrollView != null)
                scrollView.Initialize(_cachedBindAction);
        }

        public void Render(
            IReadOnlyList<RowDisplayData> rows,
            bool canRecruitMore,
            bool canAffordRecruit,
            double recruitCost,
            bool showLockedNotice)
        {
            _rowsBuffer.Clear();
            if (rows != null)
            {
                for (int i = 0; i < rows.Count; i++)
                    _rowsBuffer.Add(rows[i]);
            }

            _hasRecruitRow = canRecruitMore;
            _canAffordRecruit = canAffordRecruit;
            _recruitCost = recruitCost;
            _hasLockedNotice = !canRecruitMore && showLockedNotice;

            if (scrollView == null) return;

            int totalCount = _rowsBuffer.Count + (_hasRecruitRow || _hasLockedNotice ? 1 : 0);
            scrollView.SetItemCount(totalCount, resetScrollPosition: false);
            scrollView.RefreshVisible();
        }

        public void UpdateCooldowns(IReadOnlyList<float> progresses)
        {
            if (scrollView == null || progresses == null) return;
            _pendingCooldownProgresses = progresses;
            scrollView.ForEachVisibleCell(_cachedCooldownVisitor);
            _pendingCooldownProgresses = null;
        }

        private void BindCell(int index, GameObject cellGo)
        {
            var item = cellGo.GetComponent<CompanionRowItem>();
            if (item == null) return;

            if (index < _rowsBuffer.Count)
            {
                item.BindCompanion(index, _rowsBuffer[index], HandleLevelUpClick);
                return;
            }

            if (_hasRecruitRow)
                item.BindRecruit(_recruitCost, _canAffordRecruit, HandleRecruitClick);
            else if (_hasLockedNotice)
                item.BindLockedNotice();
        }

        private void UpdateCellCooldown(int index, GameObject cellGo)
        {
            if (_pendingCooldownProgresses == null || index < 0 || index >= _pendingCooldownProgresses.Count)
                return;

            var item = cellGo.GetComponent<CompanionRowItem>();
            if (item != null)
                item.SetCooldownFill(_pendingCooldownProgresses[index]);
        }

        private void HandleLevelUpClick(int index) => OnLevelUpRowClicked?.Invoke(index);
        private void HandleRecruitClick() => OnRecruitButtonClicked?.Invoke();
    }
}
