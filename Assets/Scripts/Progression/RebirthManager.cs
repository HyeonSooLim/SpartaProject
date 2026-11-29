using System;
using GameArch.EventBus;
using SpartaGame.Core;
using SpartaGame.Data;
using SpartaGame.Formation;

namespace SpartaGame.Progression
{
    /// <summary>
    /// 환생 조건 검증, 누적 골드 기반 환생 포인트 지급, 런 상태 초기화를 담당하는 매니저.
    /// </summary>
    public sealed class RebirthManager
    {
        private readonly GameDataManager _dataManager;
        private readonly GameBalanceConfigSO _balanceConfig;
        private readonly CurrencyManager _currencyManager;
        private readonly FormationManager _formationManager;
        private readonly PassiveManager _passiveManager;
        private readonly Func<int> _getCurrentStageId;
        private readonly Action<int> _loadStage;

        public int RebirthCount { get; private set; }
        public int UnlockStageId => _balanceConfig != null ? _balanceConfig.rebirthUnlockStageId : 103;

        public RebirthManager(
            GameDataManager dataManager,
            GameBalanceConfigSO balanceConfig,
            CurrencyManager currencyManager,
            FormationManager formationManager,
            PassiveManager passiveManager,
            Func<int> getCurrentStageId,
            Action<int> loadStage)
        {
            _dataManager = dataManager;
            _balanceConfig = balanceConfig;
            _currencyManager = currencyManager;
            _formationManager = formationManager;
            _passiveManager = passiveManager;
            _getCurrentStageId = getCurrentStageId;
            _loadStage = loadStage;
        }

        public bool CanRebirth()
        {
            int currentStageId = _getCurrentStageId != null ? _getCurrentStageId() : 101;
            return currentStageId >= UnlockStageId;
        }

        public double GetExpectedRebirthPoints()
        {
            if (_balanceConfig == null || _currencyManager == null)
                return 0.0;

            double raw = _balanceConfig.CalculateRebirthPoints(_currencyManager.TotalEarnedGoldThisRun);
            if (raw <= 0.0 && _currencyManager.TotalEarnedGoldThisRun > 0.0 && CanRebirth())
                return 1.0;

            return raw;
        }

        public bool TryExecuteRebirth()
        {
            if (!CanRebirth())
                return false;

            double earned = GetExpectedRebirthPoints();
            if (earned > 0.0)
                _currencyManager.AddRebirthPoints(earned);

            _currencyManager.ResetRunCurrenciesForRebirth();
            _formationManager.ClearAllCompanions();
            int defaultCompanionId = _balanceConfig != null ? _balanceConfig.defaultCompanionId : 1001;
            if (_dataManager.Companions.TryGet(defaultCompanionId, out var defaultCompanion))
                _formationManager.SpawnDefaultCompanion(defaultCompanion, level: 1);
            _passiveManager.ApplyAllPassives();

            int startStageId = _balanceConfig != null ? _balanceConfig.startStageId : 101;
            _loadStage?.Invoke(startStageId);

            RebirthCount++;

            var evt = EventPool<RebirthExecutedEvent>.GetEvent();
            evt.EarnedRebirthPoints = earned;
            evt.TotalRebirthCount = RebirthCount;
            EventManager.Broadcast(evt);
            EventPool<RebirthExecutedEvent>.ReturnEvent(evt);

            return true;
        }
    }
}
