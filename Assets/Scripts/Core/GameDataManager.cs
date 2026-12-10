using GameArch.Data;
using SpartaGame.Data;

namespace SpartaGame.Core
{
    /// <summary>
    /// GameArch.Data.BaseDataManager 기반의 프로젝트 마스터 데이터 매니저.
    /// Addressables 라벨("JsonData" / "MessagePackData")로 익스포트된 TextAsset을
    /// BaseDataManager.UseJsonData 설정에 따라 메모리에 적재함.
    /// </summary>
    public sealed class GameDataManager : BaseDataManager
    {
        public SingleData<int, CompanionData> Companions { get; } = new();
        public SingleData<int, MonsterData> Monsters { get; } = new();
        public SingleData<int, StageData> Stages { get; } = new();
        public GroupedData<int, StagePatternData> StagePatterns { get; } = new();
        public GroupedData<int, CompanionPassiveData> CompanionPassives { get; } = new();
        public SingleData<int, PlayerPassiveData> PlayerPassives { get; } = new();
        public SingleData<int, SlotUnlockCostData> SlotUnlockCosts { get; } = new();
        public GroupedData<string, SoundData> Sounds { get; } = new();

        protected override void RegisterTables()
        {
#if GAMEARCH_MESSAGEPACK
            RegisterTable("CompanionData", mp => Companions.ReadDataAsync(mp), json => Companions.ReadDataAsync(json));
            RegisterTable("MonsterData", mp => Monsters.ReadDataAsync(mp), json => Monsters.ReadDataAsync(json));
            RegisterTable("StageData", mp => Stages.ReadDataAsync(mp), json => Stages.ReadDataAsync(json));
            RegisterTable("StagePatternData", mp => StagePatterns.ReadDataAsync(mp), json => StagePatterns.ReadDataAsync(json));
            RegisterTable("CompanionPassiveData", mp => CompanionPassives.ReadDataAsync(mp), json => CompanionPassives.ReadDataAsync(json));
            RegisterTable("PlayerPassiveData", mp => PlayerPassives.ReadDataAsync(mp), json => PlayerPassives.ReadDataAsync(json));
            RegisterTable("SlotUnlockCostData", mp => SlotUnlockCosts.ReadDataAsync(mp), json => SlotUnlockCosts.ReadDataAsync(json));
            RegisterTable("SoundData", mp => Sounds.ReadDataAsync(mp), json => Sounds.ReadDataAsync(json));
#else
            RegisterTable("CompanionData", null, json => Companions.ReadDataAsync(json));
            RegisterTable("MonsterData", null, json => Monsters.ReadDataAsync(json));
            RegisterTable("StageData", null, json => Stages.ReadDataAsync(json));
            RegisterTable("StagePatternData", null, json => StagePatterns.ReadDataAsync(json));
            RegisterTable("CompanionPassiveData", null, json => CompanionPassives.ReadDataAsync(json));
            RegisterTable("PlayerPassiveData", null, json => PlayerPassives.ReadDataAsync(json));
            RegisterTable("SlotUnlockCostData", null, json => SlotUnlockCosts.ReadDataAsync(json));
            RegisterTable("SoundData", null, json => Sounds.ReadDataAsync(json));
#endif
        }
    }
}
