using System;
using System.Collections.Generic;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 영입 팝업(2택1)을 열고 선택 결과를 UpgradeManager로 전달하는 MVC 컨트롤러.
    /// </summary>
    public sealed class CompanionPickController : IDisposable
    {
        private readonly CompanionPickView _view;
        private readonly UpgradeManager _upgradeManager;
        private readonly Func<string, Sprite> _loadSprite;
        private readonly List<CompanionData> _currentOffers = new(2);
        private readonly List<CompanionPickView.OfferDisplayData> _displayBuffer = new(2);
        private bool _isOpen;
        private bool _disposed;

        public CompanionPickController(
            CompanionPickView view,
            UpgradeManager upgradeManager,
            Func<string, Sprite> loadSprite = null)
        {
            _view = view;
            _upgradeManager = upgradeManager;
            _loadSprite = loadSprite;

            if (_view != null)
            {
                _view.OnOfferSelected += HandleOfferSelected;
                _view.OnCancelClicked += Close;
                _view.Hide();
            }
        }

        public void Open()
        {
            if (_disposed || _view == null || _upgradeManager == null) return;
            if (!_upgradeManager.CanAffordRecruit()) return;

            _currentOffers.Clear();
            _currentOffers.AddRange(_upgradeManager.GenerateRecruitOffers());
            if (_currentOffers.Count == 0) return;

            _displayBuffer.Clear();
            for (int i = 0; i < _currentOffers.Count; i++)
            {
                var c = _currentOffers[i];
                _displayBuffer.Add(new CompanionPickView.OfferDisplayData
                {
                    Name = c.Name,
                    RoleText = c.Role.ToString(),
                    Damage = c.BaseDamage,
                    Cooldown = c.Cooldown,
                    Range = c.AttackRange,
                    AoeRadius = c.AoeRadius,
                    Icon = _loadSprite?.Invoke(c.IconAddress)
                });
            }

            _view.Show(_displayBuffer);
            _isOpen = true;
            GameEventDispatcher.PublishUiSfx(UiSfxType.Open);
        }

        public void Close()
        {
            if (_isOpen)
                GameEventDispatcher.PublishUiSfx(UiSfxType.Close);
            HideInternal();
        }

        private void HideInternal()
        {
            _isOpen = false;
            if (_view != null)
                _view.Hide();
            _currentOffers.Clear();
        }

        private void HandleOfferSelected(int index)
        {
            if (index < 0 || index >= _currentOffers.Count) return;

            var chosen = _currentOffers[index];
            bool recruited = _upgradeManager.TryRecruitCompanion(chosen.Id, out _);
            GameEventDispatcher.PublishUiSfx(recruited ? UiSfxType.Confirm : UiSfxType.Error);
            HideInternal();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_view != null)
            {
                _view.OnOfferSelected -= HandleOfferSelected;
                _view.OnCancelClicked -= Close;
            }
        }
    }
}
