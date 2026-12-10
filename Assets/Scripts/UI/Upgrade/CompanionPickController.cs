using System;
using System.Collections.Generic;
using GameArch.Audio;
using GameArch.UI;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 동료 영입 팝업(2택1)을 열고 선택 결과를 UpgradeManager로 전달하는 MVC 컨트롤러.
    /// </summary>
    public sealed class CompanionPickController : UIPopupBase<CompanionPickView>
    {
        private readonly UpgradeManager _upgradeManager;
        private readonly Func<string, Sprite> _loadSprite;
        private readonly List<CompanionData> _currentOffers = new(2);
        private readonly List<CompanionPickView.OfferDisplayData> _displayBuffer = new(2);

        public CompanionPickController(
            CompanionPickView view,
            UpgradeManager upgradeManager,
            Func<string, Sprite> loadSprite = null,
            UIManager uiManager = null)
            : base(view, uiManager)
        {
            _upgradeManager = upgradeManager;
            _loadSprite = loadSprite;

            if (View != null)
            {
                View.OnOfferSelected += HandleOfferSelected;
                View.OnCancelClicked += RequestClose;
            }
        }

        public override bool CanOpen()
            => base.CanOpen() && _upgradeManager != null && _upgradeManager.CanAffordRecruit();

        protected override void OnOpen()
        {
            if (_upgradeManager == null)
            {
                RequestClose();
                return;
            }

            _currentOffers.Clear();
            _currentOffers.AddRange(_upgradeManager.GenerateRecruitOffers());
            if (_currentOffers.Count == 0)
            {
                RequestClose();
                return;
            }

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

            View.Show(_displayBuffer);
        }

        protected override void OnClose()
        {
            _currentOffers.Clear();
            if (UIManager == null && View != null)
                View.Hide();
        }

        private void HandleOfferSelected(int index)
        {
            if (index < 0 || index >= _currentOffers.Count)
                return;

            var chosen = _currentOffers[index];
            bool recruited = _upgradeManager.TryRecruitCompanion(chosen.Id, out _);
            GameEventDispatcher.PublishUiSfx(recruited ? UiSfxType.Confirm : UiSfxType.Error);
            RequestClose();
        }

        protected override void OnDispose()
        {
            if (View != null)
            {
                View.OnOfferSelected -= HandleOfferSelected;
                View.OnCancelClicked -= RequestClose;
            }
        }
    }
}
