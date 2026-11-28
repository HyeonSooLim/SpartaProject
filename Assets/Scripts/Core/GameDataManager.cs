using System.Collections.Generic;
using Cysharp.Threading.Tasks;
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
        public SingleData<int, CompanionData> Companions { get; } = new();
        public SingleData<int, MonsterData> Monsters { get; } = new();
        public SingleData<int, StageData> Stages { get; } = new();
        public GroupedData<int, StagePatternData> StagePatterns { get; } = new();
        public SingleData<int, CompanionPassiveData> CompanionPassives { get; } = new();
        public SingleData<int, PlayerPassiveData> PlayerPassives { get; } = new();
        public SingleData<int, SlotUnlockCostData> SlotUnlockCosts { get; } = new();

        private readonly Dictionary<int, List<CompanionPassiveData>> _passivesByCompanion = new();
        private CompanionData _defaultCompanion;

        public CompanionData DefaultCompanion => _defaultCompanion;

        public IReadOnlyList<CompanionPassiveData> GetCompanionPassives(int companionId)
        {
            return _passivesByCompanion.TryGetValue(companionId, out var list)
                ? list
                : System.Array.Empty<CompanionPassiveData>();
        }

        protected override void RegisterTables()
        {
            RegisterTable("CompanionData", null, json => Companions.ReadDataAsync(json));
            RegisterTable("MonsterData", null, json => Monsters.ReadDataAsync(json));
            RegisterTable("StageData", null, json => Stages.ReadDataAsync(json));
            RegisterTable("StagePatternData", null, json => StagePatterns.ReadDataAsync(json));
            RegisterTable("CompanionPassiveData", null, json => CompanionPassives.ReadDataAsync(json));
            RegisterTable("PlayerPassiveData", null, json => PlayerPassives.ReadDataAsync(json));
            RegisterTable("SlotUnlockCostData", null, json => SlotUnlockCosts.ReadDataAsync(json));
        }

        protected override UniTask PostLoadDataAsync()
        {
            _passivesByCompanion.Clear();
            _defaultCompanion = null;

            foreach (var companion in Companions.Values)
            {
                if (companion.IsDefault && _defaultCompanion == null)
                    _defaultCompanion = companion;
            }

            foreach (var passive in CompanionPassives.Values)
            {
                if (!_passivesByCompanion.TryGetValue(passive.CompanionId, out var list))
                {
                    list = new List<CompanionPassiveData>(3);
                    _passivesByCompanion[passive.CompanionId] = list;
                }
                list.Add(passive);
            }

            return UniTask.CompletedTask;
        }
    }
}
