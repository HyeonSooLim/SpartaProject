using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 강화 3열 그리드 스크롤 뷰에서 단일 셀 템플릿으로 사용되는 동료 카드 아이템.
    /// </summary>
    public sealed class CompanionGridCellItem : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text levelText;

        private static readonly Color s_ColorUnlocked = new(0.24f, 0.45f, 0.78f, 1f);
        private static readonly Color s_ColorLocked = new(0.16f, 0.18f, 0.24f, 1f);

        private int _boundIndex;
        private Action<int> _onClicked;

        private void Awake()
        {
            if (button != null)
                button.onClick.AddListener(() => _onClicked?.Invoke(_boundIndex));
        }

        public void Bind(int index, CompanionPassiveView.GridCellDisplayData data, Action<int> onClicked)
        {
            _boundIndex = index;
            _onClicked = onClicked;

            if (button != null) button.interactable = data.IsUnlocked;
            if (background != null) background.color = data.IsUnlocked ? s_ColorUnlocked : s_ColorLocked;
            if (nameText != null) nameText.text = data.IsUnlocked ? data.Name : "???";
            if (levelText != null) levelText.text = data.IsUnlocked ? $"패시브 Lv.{data.TotalPassiveLevel}" : "잠김";
        }
    }
}
