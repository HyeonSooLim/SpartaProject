using GameArch.Audio;
using GameArch.Data;
#if GAMEARCH_MESSAGEPACK
using MessagePack;
#endif
using Newtonsoft.Json;

namespace SpartaGame.Data
{
    [DataTable("CompanionData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record CompanionData(
        int Id,
        string Name,
        CompanionRole Role,
        string PrefabAddress,
        string IconAddress,
        string EffectAddress,
        string AttackAnimationTrigger,
        double BaseDamage,
        double DamagePerLevel,
        float Cooldown,
        float AttackRange,
        float AoeRadius,
        AttackType AttackType,
        int UniquePassiveId,
        bool IsDefault,
        string AttackSoundKey = "") : IDataKey<int>
    {
        [TablePrimaryKey]
        public int Id { get; } = Id;

        [JsonIgnore]
        public int Key => Id;
    }

    [DataTable("MonsterData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record MonsterData(
        int Id,
        string Name,
        string PrefabAddress,
        double BaseHp,
        double GoldReward,
        float Scale) : IDataKey<int>
    {
        [TablePrimaryKey]
        public int Id { get; } = Id;

        [JsonIgnore]
        public int Key => Id;
    }

    [DataTable("StageData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record StageData(
        int StageId,
        int WorldIndex,
        int StageIndex,
        int PatternId,
        int MonsterId,
        double HpMultiplier,
        double GoldMultiplier,
        int NextStageId,
        string BgmSoundKey = "") : IDataKey<int>
    {
        [TablePrimaryKey]
        public int StageId { get; } = StageId;

        [JsonIgnore]
        public int Key => StageId;

        [JsonIgnore]
        public string DisplayName => $"{WorldIndex}-{StageIndex}";
    }

    [DataTable("StagePatternData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record StagePatternData(
        int PatternId,
        int SlotIndex,
        float OffsetX,
        float OffsetY,
        int MonsterOverrideId) : IDataKey<int>
    {
        [TablePrimaryKey(0)]
        public int PatternId { get; } = PatternId;

        [TablePrimaryKey(1)]
        public int SlotIndex { get; } = SlotIndex;

        [JsonIgnore]
        public int Key => PatternId;
    }

    /// <summary>
    /// 시트 행 순서대로 1회씩 순차 개방·강화하는 동료 패시브 노드 마스터 데이터.
    /// </summary>
    [DataTable("CompanionPassiveData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record CompanionPassiveData(
        int PassiveId,
        int CompanionId,
        CompanionPassiveType PassiveType,
        double Cost,
        double EffectValue,
        bool IsUnlockOnly,
        string IconAddress,
        string Description) : IDataKey<int>
    {
        [TablePrimaryKey]
        public int PassiveId { get; } = PassiveId;

        [JsonIgnore]
        public int Key => CompanionId;
    }

    [DataTable("PlayerPassiveData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record PlayerPassiveData(
        int PassiveId,
        PlayerPassiveType PassiveType,
        double UnlockCost,
        double BaseLevelCost,
        double CostGrowth,
        double ValuePerLevel,
        int MaxLevel,
        string IconAddress,
        string Description) : IDataKey<int>
    {
        [TablePrimaryKey]
        public int PassiveId { get; } = PassiveId;

        [JsonIgnore]
        public int Key => PassiveId;
    }

    [DataTable("SlotUnlockCostData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record SlotUnlockCostData(
        int SlotNumber,
        double GoldCost) : IDataKey<int>
    {
        [TablePrimaryKey]
        public int SlotNumber { get; } = SlotNumber;

        [JsonIgnore]
        public int Key => SlotNumber;
    }

    /// <summary>
    /// Addressables 오디오 클립 경로와 재생 파라미터를 SoundKey 단위로 묶어 관리하는 사운드 마스터 데이터.
    /// 동일 SoundKey에 VariationIndex를 달리해 여러 행을 두면 무작위 베리에이션으로 재생됨.
    /// </summary>
    [DataTable("SoundData")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record SoundData(
        string SoundKey,
        int VariationIndex,
        AudioChannel Channel,
        string ClipAddress,
        float Volume,
        float MinPitch,
        float MaxPitch,
        float MinInterval) : IDataKey<string>, ISoundData
    {
        [TablePrimaryKey(0)]
        public string SoundKey { get; } = SoundKey;

        [TablePrimaryKey(1)]
        public int VariationIndex { get; } = VariationIndex;

        [JsonIgnore]
        public string Key => SoundKey;
    }
}
