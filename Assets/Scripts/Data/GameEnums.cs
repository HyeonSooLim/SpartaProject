namespace SpartaGame.Data
{
    public enum CurrencyType
    {
        Gold = 0,
        RebirthPoint = 1,
        Gem = 2
    }

    public enum CompanionRole
    {
        Hero = 0,
        Warrior = 1,
        Archer = 2,
        Mage = 3,
        Lancer = 4,
        Paladin = 5
    }

    public enum AttackType
    {
        Single = 0,
        Projectile = 1,
        AoE = 2,
        Pierce = 3
    }

    public enum CompanionPassiveType
    {
        Unique = 0,
        AttackSpeed = 1,
        Damage = 2
    }

    public enum PlayerPassiveType
    {
        CompanionSlot = 0,
        FlatDamage = 1
    }
}
