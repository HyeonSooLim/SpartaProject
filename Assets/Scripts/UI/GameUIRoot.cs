using SpartaGame.Formation;
using SpartaGame.Progression;
using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// 씬 내 모든 MVC UI 뷰(기본 HUD, 동료 강화/영입, 3x3 진형, 환생, 동료 패시브)와 컨트롤러의 생성·연결·해제를 총괄하는 루트 컴포넌트.
    /// </summary>
    public sealed class GameUIRoot : MonoBehaviour
    {
        [SerializeField] private HUDView hudView;
        [SerializeField] private UpgradeView upgradeView;
        [SerializeField] private CompanionPickView companionPickView;
        [SerializeField] private FormationView formationView;
        [SerializeField] private RebirthView rebirthView;
        [SerializeField] private CompanionPassiveView companionPassiveView;

        private HUDController _hudController;
        private UpgradeController _upgradeController;
        private CompanionPickController _companionPickController;
        private FormationController _formationController;
        private RebirthController _rebirthController;
        private CompanionPassiveController _companionPassiveController;

        public void Initialize(
            FormationManager formationManager,
            UpgradeManager upgradeManager,
            PassiveManager passiveManager,
            RebirthManager rebirthManager)
        {
            DisposeControllers();

            _companionPickController = new CompanionPickController(companionPickView, upgradeManager);
            _formationController = new FormationController(formationView, formationManager);
            _companionPassiveController = new CompanionPassiveController(companionPassiveView, passiveManager);
            _rebirthController = new RebirthController(
                rebirthView,
                rebirthManager,
                passiveManager,
                openCompanionPassiveAction: () => _companionPassiveController.OpenGrid());
            _upgradeController = new UpgradeController(
                upgradeView,
                upgradeManager,
                openRecruitAction: () => _companionPickController.Open());
            _hudController = new HUDController(
                hudView,
                openFormationAction: () => _formationController.Open(),
                openRebirthAction: () => _rebirthController.Open());
        }

        private void Update()
        {
            _upgradeController?.RefreshCooldowns();
        }

        public void DisposeControllers()
        {
            _hudController?.Dispose();
            _upgradeController?.Dispose();
            _companionPickController?.Dispose();
            _formationController?.Dispose();
            _rebirthController?.Dispose();
            _companionPassiveController?.Dispose();

            _hudController = null;
            _upgradeController = null;
            _companionPickController = null;
            _formationController = null;
            _rebirthController = null;
            _companionPassiveController = null;
        }

        private void OnDestroy()
        {
            DisposeControllers();
        }
    }
}
