using System;
using System.Collections.Generic;

namespace SpartaGame.Data
{
    [Serializable]
    public sealed class OwnedCompanionState
    {
        public int CompanionId;
        public int Level = 1;
        public int GridRow;
        public int GridCol;
    }

    [Serializable]
    public sealed class PassiveUpgradeState
    {
        public int PassiveId;
        public bool IsUnlocked;
        public int Level;
    }

    [Serializable]
    public sealed class RunSaveData
    {
        public int CurrentStageId = 101;
        public double Gold;
        public double TotalEarnedGoldThisRun;
        public List<OwnedCompanionState> OwnedCompanions = new();
    }

    [Serializable]
    public sealed class MetaSaveData
    {
        public double RebirthPoints;
        public double Gems;
        public int RebirthCount;
        public List<PassiveUpgradeState> PlayerPassives = new();
        public List<PassiveUpgradeState> CompanionPassives = new();
    }

    [Serializable]
    public sealed class SystemSaveData
    {
        public long LastSavedUtcTicks;
    }

    [Serializable]
    public sealed class GameSaveData
    {
        public int Version = 1;
        public RunSaveData Run = new();
        public MetaSaveData Meta = new();
        public SystemSaveData System = new();
    }
}
