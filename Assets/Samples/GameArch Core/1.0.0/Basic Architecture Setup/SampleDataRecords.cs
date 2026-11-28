using GameArch.Data;
#if GAMEARCH_MESSAGEPACK
using MessagePack;
#endif
#if GAMEARCH_NEWTONSOFT_JSON
using Newtonsoft.Json;
#endif

namespace GameArch.Samples
{
    [DataTable("Dummy")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record DummyData(int Seed, string Value) : IDataKey<int>
    {
        [TablePrimaryKey]
        public int Seed { get; } = Seed;
        public string Value { get; } = Value;

#if GAMEARCH_MESSAGEPACK
        [IgnoreMember]
#endif
#if GAMEARCH_NEWTONSOFT_JSON
        [JsonIgnore]
#endif
        public int Key => Seed;
    }

    [DataTable("DummyComposite")]
#if GAMEARCH_MESSAGEPACK
    [MessagePackObject(true)]
#endif
    public record DummyCompositeData(int Seed, int Seed2, string Value) : IDataKey<long>
    {
        [TablePrimaryKey(0)]
        public int Seed { get; } = Seed;

        [TablePrimaryKey(1)]
        public int Seed2 { get; } = Seed2;

        public string Value { get; } = Value;

#if GAMEARCH_MESSAGEPACK
        [IgnoreMember]
#endif
#if GAMEARCH_NEWTONSOFT_JSON
        [JsonIgnore]
#endif
        public long Key => CalculateKey(Seed, Seed2);

        public static long CalculateKey(int seed, int seed2) => (long)seed + ((long)seed2 << 32);
    }
}
