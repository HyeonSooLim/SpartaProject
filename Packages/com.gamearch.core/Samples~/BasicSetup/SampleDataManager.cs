#if GAMEARCH_ADDRESSABLES && GAMEARCH_UNITASK
using Cysharp.Threading.Tasks;
using GameArch.Data;

namespace GameArch.Samples
{
    /// <summary>
    /// Example project-specific DataManager inheriting from BaseDataManager.
    /// </summary>
    public class SampleDataManager : BaseDataManager
    {
        public SingleData<int, DummyData> Dummy { get; private set; } = new();
        public SingleData<int, int, long, DummyCompositeData> DummyComposite { get; private set; }
            = new(DummyCompositeData.CalculateKey);

        protected override void RegisterTables()
        {
            RegisterTable("Dummy",
#if GAMEARCH_MESSAGEPACK
                bytes => Dummy.ReadDataAsync(bytes),
#else
                null,
#endif
#if GAMEARCH_NEWTONSOFT_JSON
                json => Dummy.ReadDataAsync(json)
#else
                null
#endif
            );

            RegisterTable("DummyComposite",
#if GAMEARCH_MESSAGEPACK
                bytes => DummyComposite.ReadDataAsync(bytes),
#else
                null,
#endif
#if GAMEARCH_NEWTONSOFT_JSON
                json => DummyComposite.ReadDataAsync(json)
#else
                null
#endif
            );
        }

        protected override UniTask PostLoadDataAsync()
        {
            // Build derived / wrapped data tables here after raw tables are loaded.
            return UniTask.CompletedTask;
        }
    }
}
#endif
