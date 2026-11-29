using System.Collections.Generic;
using SpartaGame.Data;

namespace SpartaGame.Combat
{
    /// <summary>
    /// 동료 역할(CompanionRole)에 대응하는 무상태 공격 전략 싱글턴을 제공하는 팩토리.
    /// </summary>
    public static class CompanionAttackStrategyFactory
    {
        private static readonly ICompanionAttackStrategy s_Default = new DefaultAttackStrategy();
        private static readonly Dictionary<CompanionRole, ICompanionAttackStrategy> s_Strategies = new()
        {
            { CompanionRole.Hero, new HeroAttackStrategy() },
            { CompanionRole.Warrior, new WarriorAttackStrategy() },
            { CompanionRole.Archer, new ArcherAttackStrategy() },
            { CompanionRole.Mage, new MageAttackStrategy() },
            { CompanionRole.Lancer, new LancerAttackStrategy() }
        };

        /// <summary>
        /// 지정한 역할에 매핑된 공격 전략 인스턴스를 반환하며, 미등록 역할은 기본 전략을 반환함.
        /// </summary>
        public static ICompanionAttackStrategy Get(CompanionRole role)
            => s_Strategies.TryGetValue(role, out var strategy) ? strategy : s_Default;
    }
}
