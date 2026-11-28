using MasterMemory;
using MessagePack;

namespace GameArch.MasterMemory.Samples
{
    [MemoryTable("Dummy"), MessagePackObject(true)]
    public sealed record SampleDummyTable(int Seed, string Value)
    {
        [PrimaryKey]
        public int Seed { get; } = Seed;
        public string Value { get; } = Value;
    }

    [MemoryTable("DummyComposite"), MessagePackObject(true)]
    public sealed record SampleDummyCompositeTable(int Seed, int Seed2, string Value)
    {
        [PrimaryKey(0)]
        public int Seed { get; } = Seed;

        [PrimaryKey(1)]
        [SecondaryKey(0)]
        public int Seed2 { get; } = Seed2;

        public string Value { get; } = Value;
    }
}
