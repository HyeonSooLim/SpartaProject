using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 중앙 플레이어 고정 3x3 진형 그리드 배치 팝업 View.
    /// </summary>
    public sealed class FormationView : MonoBehaviour
    {
        public struct CellDisplayData
        {
            public bool IsFixedCenter;
            public bool IsSelected;
            public bool HasCompanion;
            public string Label;
            public Sprite Icon;
        }

        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Button[] cellButtons; // 9칸 (row * 3 + col)
        [SerializeField] private TMP_Text[] cellLabels;
        [SerializeField] private Image[] cellBackgrounds;
        [SerializeField] private Image[] cellIcons;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private Button closeButton;

        private static readonly Color s_ColorFixed = new(0.95f, 0.78f, 0.25f, 1f);
        private static readonly Color s_ColorSelected = new(0.35f, 0.88f, 0.45f, 1f);
        private static readonly Color s_ColorOccupied = new(0.35f, 0.68f, 0.96f, 1f);
        private static readonly Color s_ColorEmpty = new(0.75f, 0.78f, 0.82f, 1f);

        public event Action<int, int> OnCellClicked;
        public event Action OnCloseClicked;

        private void Awake()
        {
            if (cellButtons != null)
            {
                for (int i = 0; i < cellButtons.Length; i++)
                {
                    int row = i / 3;
                    int col = i % 3;
                    if (cellButtons[i] != null)
                        cellButtons[i].onClick.AddListener(() => OnCellClicked?.Invoke(row, col));
                }
            }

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
        }

        public void Hide()
        {
            if (modalRoot != null)
                modalRoot.SetActive(false);
            else
                gameObject.SetActive(false);
        }

        public void Render(IReadOnlyList<CellDisplayData> cells, string statusHint)
        {
            if (hintText != null)
                hintText.text = statusHint;

            if (cellLabels == null || cells == null) return;
            int count = Mathf.Min(9, cells.Count);
            for (int i = 0; i < count; i++)
            {
                var d = cells[i];
                if (i < cellLabels.Length && cellLabels[i] != null)
                    cellLabels[i].text = d.Label;

                if (cellBackgrounds != null && i < cellBackgrounds.Length && cellBackgrounds[i] != null)
                {
                    if (d.IsFixedCenter)
                        cellBackgrounds[i].color = s_ColorFixed;
                    else if (d.IsSelected)
                        cellBackgrounds[i].color = s_ColorSelected;
                    else if (d.HasCompanion)
                        cellBackgrounds[i].color = s_ColorOccupied;
                    else
                        cellBackgrounds[i].color = s_ColorEmpty;
                }

                if (cellIcons != null && i < cellIcons.Length && cellIcons[i] != null)
                {
                    bool showIcon = d.HasCompanion && d.Icon != null;
                    cellIcons[i].enabled = showIcon;
                    if (showIcon)
                    {
                        cellIcons[i].sprite = d.Icon;
                        cellIcons[i].preserveAspect = true;
                        cellIcons[i].color = Color.white;
                    }
                }
            }
        }
    }
}
