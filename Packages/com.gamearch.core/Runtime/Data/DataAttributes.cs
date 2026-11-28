using System;

namespace GameArch.Data
{
    /// <summary>
    /// Marks a record/class as a tabular data entity (lightweight replacement for MasterMemory.MemoryTableAttribute).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class DataTableAttribute : Attribute
    {
        public string TableName { get; }

        public DataTableAttribute(string tableName)
        {
            TableName = tableName;
        }
    }

    /// <summary>
    /// Marks a property as a primary key for Excel row validation (lightweight replacement for MasterMemory.PrimaryKeyAttribute).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = false)]
    public sealed class TablePrimaryKeyAttribute : Attribute
    {
        public int KeyOrder { get; }

        public TablePrimaryKeyAttribute(int keyOrder = 0)
        {
            KeyOrder = keyOrder;
        }
    }

    /// <summary>
    /// Exposes the dictionary key used by SingleData and GroupedData containers.
    /// </summary>
    public interface IDataKey<out TKey>
    {
        TKey Key { get; }
    }
}
