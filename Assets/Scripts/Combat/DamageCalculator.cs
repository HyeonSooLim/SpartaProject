using System;
using SpartaGame.Data;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 동료의 레벨, 강화 등급(등급당 DPS 2배), 패시브 및 플레이어 추가 피해를 반영해 공격력·쿨타임·DPS를 계산하는 유틸리티.
    /// </summary>
    public static class DamageCalculator
    {
        public static double CalculateDamage(
            CompanionData data,
            int level,
            double companionDamageBonusRatio = 0.0,
            double playerFlatDamageBonus = 0.0,
            int upgradeTier = 0)
        {
            if (data == null) return 0.0;
            int clampedLevel = Math.Max(1, level);
            double tierMultiplier = Math.Pow(2.0, Math.Max(0, upgradeTier));
            double baseScaled = (data.BaseDamage + (clampedLevel - 1) * data.DamagePerLevel) * tierMultiplier;
            return baseScaled * (1.0 + Math.Max(0.0, companionDamageBonusRatio)) + Math.Max(0.0, playerFlatDamageBonus);
        }

        public static float CalculateCooldown(
            CompanionData data,
            double attackSpeedBonusRatio = 0.0,
            float minCooldown = 0.15f)
        {
            if (data == null) return 1.0f;
            float speedMultiplier = (float)(1.0 + Math.Max(0.0, attackSpeedBonusRatio));
            return Math.Max(minCooldown, data.Cooldown / speedMultiplier);
        }

        /// <summary>
        /// 동료의 공격력, 공격 속도, 역할별 공격 전략의 고유 패시브 기대 배율을 반영한 초당 기대 피해량(DPS)을 계산함.
        /// </summary>
        public static double CalculateDps(
            CompanionData data,
            int level,
            double companionDamageBonusRatio = 0.0,
            double playerFlatDamageBonus = 0.0,
            double attackSpeedBonusRatio = 0.0,
            float minCooldown = 0.15f,
            int upgradeTier = 0,
            double uniquePassiveBonus = 0.0,
            double unique2PassiveBonus = 0.0)
        {
            double damage = CalculateDamage(data, level, companionDamageBonusRatio, playerFlatDamageBonus, upgradeTier);
            if (data != null)
            {
                double expectedMult = CompanionAttackStrategyFactory
                    .Get(data.Role)
                    .GetExpectedDpsMultiplier(uniquePassiveBonus, unique2PassiveBonus);
                damage *= expectedMult;
            }

            float cooldown = CalculateCooldown(data, attackSpeedBonusRatio, minCooldown);
            return cooldown > 0f ? damage / cooldown : 0.0;
        }
    }
}
