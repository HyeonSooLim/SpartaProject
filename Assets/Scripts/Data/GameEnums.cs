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

    /// <summary>
    /// 동료 패시브 노드 유형 (고유1, 공격 속도, 피해량, 고유2).
    /// </summary>
    public enum CompanionPassiveType
    {
        Unique = 0,
        AttackSpeed = 1,
        Damage = 2,
        Unique2 = 3
    }

    public enum PlayerPassiveType
    {
        CompanionSlot = 0,
        FlatDamage = 1
    }

    public enum AudioChannel
    {
        Master = 0,
        Bgm = 1,
        Sfx = 2,
        Ui = 3
    }

    public enum UiSfxType
    {
        Click = 0,
        Open = 1,
        Close = 2,
        Confirm = 3,
        Error = 4
    }
}
