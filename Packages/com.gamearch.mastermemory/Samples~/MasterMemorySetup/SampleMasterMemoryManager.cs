using GameArch.MasterMemory;
using UnityEngine;

namespace GameArch.MasterMemory.Samples
{
    /// <summary>
    /// Example implementation once MasterMemory generates your project's MemoryDatabase class.
    /// Replace 'object' with your generated 'MemoryDatabase' type.
    /// </summary>
    public sealed class SampleMasterMemoryManager : MasterMemoryDataService<object>
    {
        protected override string DefaultDatabaseAddress => "MasterDatabase";

        protected override object CreateDatabase(byte[] databaseBytes)
        {
            // Replace with: return new MemoryDatabase(databaseBytes);
            Debug.Log($"[SampleMasterMemoryManager] Received {databaseBytes.Length} bytes.");
            return databaseBytes;
        }

        protected override void ValidateDatabase(object database)
        {
            // Replace with:
            // var result = database.Validate();
            // if (result.IsValidationFailed) Debug.LogError(result.FormatFailedResults());
        }
    }
}
