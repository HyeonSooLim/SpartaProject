using System;
using System.Collections.Generic;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Formation;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 3x3 진형 UI 터치 입력(빈칸↔동료 이동, 동료↔동료 교체, 중앙 고정 칸 제한)을 제어하는 MVC 컨트롤러.
    /// </summary>
    public sealed class FormationController : IDisposable
    {
        private readonly FormationView _view;
        private readonly FormationManager _formationManager;
        private readonly Func<string, Sprite> _loadSprite;
        private readonly List<FormationView.CellDisplayData> _cellBuffer = new(9);

        private int _selectedRow = -1;
        private int _selectedCol = -1;
        private string _statusHint = "칸을 터치해 동료를 이동하거나 교체하세요 (중앙 용사 고정)";
        private bool _isOpen;
        private bool _disposed;

        public FormationController(
            FormationView view,
            FormationManager formationManager,
            Func<string, Sprite> loadSprite = null)
        {
            _view = view;
            _formationManager = formationManager;
            _loadSprite = loadSprite;

            if (_view != null)
            {
                _view.OnCellClicked += HandleCellClicked;
                _view.OnCloseClicked += Close;
                _view.Hide();
            }

            EventManager.AddListener<FormationChangedEvent>(OnFormationOrPartyChanged);
            EventManager.AddListener<CompanionRecruitedEvent>(OnFormationOrPartyChanged);
            EventManager.AddListener<CompanionLevelUpEvent>(OnFormationOrPartyChanged);
        }

        public void Open()
        {
            if (_disposed || _view == null) return;
            ClearSelection();
            _statusHint = "빈칸→동료, 동료→빈칸, 동료→동료 터치로 배치 변경 (중앙 고정)";
            _isOpen = true;
            _view.Show();
            Refresh();
            GameEventDispatcher.PublishUiSfx(UiSfxType.Open);
        }

        public void Close()
        {
            ClearSelection();
            if (_isOpen)
            {
                _isOpen = false;
                GameEventDispatcher.PublishUiSfx(UiSfxType.Close);
            }
            if (_view != null)
                _view.Hide();
        }

        public void Refresh()
        {
            if (_disposed || _view == null || _formationManager == null) return;

            _cellBuffer.Clear();
            var grid = _formationManager.Grid;
            for (int r = 0; r < FormationGrid.GridSize; r++)
            {
                for (int c = 0; c < FormationGrid.GridSize; c++)
                {
                    bool isFixed = grid.IsPlayerFixedCell(r, c);
                    var actor = grid.GetAt(r, c);
                    bool isSelected = r == _selectedRow && c == _selectedCol;

                    string label;
                    if (isFixed)
                        label = actor?.Data != null ? $"[고정]\n{actor.Data.Name}" : "[고정]\n용사";
                    else if (actor?.Data != null)
                        label = $"{actor.Data.Name}\nLv.{actor.Level}";
                    else
                        label = "빈칸";

                    _cellBuffer.Add(new FormationView.CellDisplayData
                    {
                        IsFixedCenter = isFixed,
                        IsSelected = isSelected,
                        HasCompanion = actor != null,
                        Label = label,
                        Icon = actor?.Data != null ? _loadSprite?.Invoke(actor.Data.IconAddress) : null
                    });
                }
            }

            _view.Render(_cellBuffer, _statusHint);
        }

        private void HandleCellClicked(int row, int col)
        {
            var grid = _formationManager.Grid;
            if (!grid.IsValidCell(row, col)) return;

            if (grid.IsPlayerFixedCell(row, col))
            {
                _statusHint = "중앙(1,1) 용사는 고정 위치이므로 이동할 수 없습니다.";
                GameEventDispatcher.PublishUiSfx(UiSfxType.Error);
                Refresh();
                return;
            }

            if (_selectedRow < 0)
            {
                _selectedRow = row;
                _selectedCol = col;
                var firstActor = grid.GetAt(row, col);
                _statusHint = firstActor?.Data != null
                    ? $"'{firstActor.Data.Name}' 선택됨 → 이동할 빈칸 또는 교체할 동료를 터치하세요."
                    : "빈칸 선택됨 → 이동시킬 동료를 터치하세요.";
                GameEventDispatcher.PublishUiSfx(UiSfxType.Click);
                Refresh();
                return;
            }

            if (_selectedRow == row && _selectedCol == col)
            {
                ClearSelection();
                _statusHint = "선택이 취소되었습니다.";
                GameEventDispatcher.PublishUiSfx(UiSfxType.Click);
                Refresh();
                return;
            }

            bool moved = _formationManager.TryMoveOrSwap(_selectedRow, _selectedCol, row, col);
            ClearSelection();
            _statusHint = moved
                ? "진형이 변경되었습니다."
                : "빈칸끼리는 이동할 수 없습니다. 동료를 포함한 칸을 선택하세요.";
            GameEventDispatcher.PublishUiSfx(moved ? UiSfxType.Confirm : UiSfxType.Error);
            Refresh();
        }

        private void ClearSelection()
        {
            _selectedRow = -1;
            _selectedCol = -1;
        }

        private void OnFormationOrPartyChanged(FormationChangedEvent evt) => Refresh();
        private void OnFormationOrPartyChanged(CompanionRecruitedEvent evt) => Refresh();
        private void OnFormationOrPartyChanged(CompanionLevelUpEvent evt) => Refresh();

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_view != null)
            {
                _view.OnCellClicked -= HandleCellClicked;
                _view.OnCloseClicked -= Close;
            }

            EventManager.RemoveListener<FormationChangedEvent>(OnFormationOrPartyChanged);
            EventManager.RemoveListener<CompanionRecruitedEvent>(OnFormationOrPartyChanged);
            EventManager.RemoveListener<CompanionLevelUpEvent>(OnFormationOrPartyChanged);
        }
    }
}
