using GameArch.Data;
using SpartaGame.Data;

namespace SpartaGame.Core
{
    /// <summary>
    /// GameArch.Data.BaseDataManager 기반의 프로젝트 마스터 데이터 매니저.
    /// Addressables 라벨("JsonData" / "MessagePackData")로 익스포트된 TextAsset을 메모리에 적재함.
    /// </summary>
    public sealed class GameDataManager : BaseDataManager
    {
        public static bool IsJsonLoaded = true;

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
            if (IsJsonLoaded)
            {
                RegisterTable("CompanionData", null, json => Companions.ReadDataAsync(json));
                RegisterTable("MonsterData", null, json => Monsters.ReadDataAsync(json));
                RegisterTable("StageData", null, json => Stages.ReadDataAsync(json));
                RegisterTable("StagePatternData", null, json => StagePatterns.ReadDataAsync(json));
                RegisterTable("CompanionPassiveData", null, json => CompanionPassives.ReadDataAsync(json));
                RegisterTable("PlayerPassiveData", null, json => PlayerPassives.ReadDataAsync(json));
                RegisterTable("SlotUnlockCostData", null, json => SlotUnlockCosts.ReadDataAsync(json));
                RegisterTable("SoundData", null, json => Sounds.ReadDataAsync(json));
            }
            else 
            {
                RegisterTable("CompanionData", messagePack => Companions.ReadDataAsync(messagePack));
                RegisterTable("MonsterData", messagePack => Monsters.ReadDataAsync(messagePack));
                RegisterTable("StageData", messagePack => Stages.ReadDataAsync(messagePack));
                RegisterTable("StagePatternData", messagePack => StagePatterns.ReadDataAsync(messagePack));
                RegisterTable("CompanionPassiveData", messagePack => CompanionPassives.ReadDataAsync(messagePack));
                RegisterTable("PlayerPassiveData", messagePack => PlayerPassives.ReadDataAsync(messagePack));
                RegisterTable("SlotUnlockCostData", messagePack => SlotUnlockCosts.ReadDataAsync(messagePack));
                RegisterTable("SoundData", messagePack => Sounds.ReadDataAsync(messagePack));
            }
        }
    }
}
