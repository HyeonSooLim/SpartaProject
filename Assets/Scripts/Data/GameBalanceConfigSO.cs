using System;
using UnityEngine;

namespace SpartaGame.Data
{
    [CreateAssetMenu(fileName = "GameBalanceConfigSO", menuName = "SpartaGame/Config/Game Balance Config")]
    public sealed class GameBalanceConfigSO : ScriptableObject
    {
        [Header("Formation & Slots")]
        [Tooltip("게임 시작 및 환생 시 기본 배치되는 영웅 동료 ID (1001 = 초보 용사)")]
        public int defaultCompanionId = 1001;

        [Tooltip("초기 해금 가능한 동료 슬롯 수")]
        public int initialMaxCompanionSlots = 3;

        [Tooltip("3x3 진형에서 플레이어(중앙 고정)를 제외한 최대 동료 슬롯 수")]
        public int maxGridCompanionSlots = 8;

        [Tooltip("플레이어 고정 진형 좌표 (3x3 중앙 = 1,1)")]
        public Vector2Int playerFixedGridPos = new(1, 1);

        [Tooltip("동료 추가 영입 시 랜덤 제시 수")]
        public int recruitOfferCount = 2;

        [Header("Stage & Rebirth")]
        [Tooltip("게임 시작 및 환생 초기화 스테이지 ID (101 = 1-1)")]
        public int startStageId = 101;

        [Tooltip("환생 해금 스테이지 ID (103 = 1-3)")]
        public int rebirthUnlockStageId = 103;

        [Tooltip("환생 포인트 산출 기준 골드 (포인트 = floor(sqrt(누적골드 / divisor) * multiplier))")]
        public double rebirthGoldDivisor = 100.0;

        public double rebirthPointMultiplier = 1.0;

        [Header("Companion Level Up")]
        public double companionLevelUpBaseCost = 10.0;
        public double companionLevelUpCostGrowth = 1.35;
        public float minAttackCooldown = 0.15f;

        [Tooltip("1강화(하늘색 네모 1칸, DPS 2배)까지 필요한 강화 경험치 횟수")]
        public int upgradeExpPerTier = 10;

        [Tooltip("최대 강화 등급(하늘색 네모 칸 수)")]
        public int maxUpgradeTier = 5;

        [Header("Combat")]
        [Tooltip("사거리 밖 몬스터를 공격할 때 적용되는 피해량 배율 (0.5 = 50% 피해)")]
        [Range(0.1f, 1.0f)]
        public float outOfRangeDamageMultiplier = 0.5f;

        [Tooltip("창술사 관통 공격의 기본 최대 관통 대상 수")]
        public int basePierceTargetCount = 2;

        [Header("Offline Reward")]
        [Tooltip("오프라인 보상 최대 누적 시간(초) - 기본 4시간 (14400초)")]
        public long offlineMaxSeconds = 14400;

        [Tooltip("직접 플레이 대비 오프라인 보상 효율 계수 (0.5 = 50%)")]
        [Range(0.05f, 1.0f)]
        public float offlineEfficiencyRatio = 0.5f;

        [Tooltip("파티 DPS 1당 초당 기대 골드 환산 계수")]
        public double offlineGoldPerDpsPerSecond = 0.25;

        public double CalculateCompanionLevelUpCost(int currentLevel)
        {
            int levelIndex = Math.Max(0, currentLevel - 1);
            return Math.Ceiling(companionLevelUpBaseCost * Math.Pow(companionLevelUpCostGrowth, levelIndex));
        }

        public double CalculateRebirthPoints(double totalEarnedGoldThisRun)
        {
            if (totalEarnedGoldThisRun <= 0.0 || rebirthGoldDivisor <= 0.0)
                return 0.0;

            return Math.Floor(Math.Sqrt(totalEarnedGoldThisRun / rebirthGoldDivisor) * rebirthPointMultiplier);
        }

        public double CalculateOfflineGold(double partyTotalDps, long elapsedSeconds)
        {
            if (partyTotalDps <= 0.0 || elapsedSeconds <= 0)
                return 0.0;

            long clampedSeconds = Math.Min(elapsedSeconds, offlineMaxSeconds);
            return Math.Floor(clampedSeconds * partyTotalDps * offlineGoldPerDpsPerSecond * offlineEfficiencyRatio);
        }
    }
}
