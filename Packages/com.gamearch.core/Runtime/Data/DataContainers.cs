using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameArch.Utilities;
#if GAMEARCH_UNITASK
using Cysharp.Threading.Tasks;
#endif
#if GAMEARCH_NEWTONSOFT_JSON
using Newtonsoft.Json;
#endif
#if GAMEARCH_MESSAGEPACK
using MessagePack;
#endif

namespace GameArch.Data
{
    internal static class DataSerializerHelper
    {
#if GAMEARCH_NEWTONSOFT_JSON
        private static readonly JsonSerializerSettings s_JsonSettings = new()
        {
            TypeNameHandling = TypeNameHandling.None,
            NullValueHandling = NullValueHandling.Include,
            DefaultValueHandling = DefaultValueHandling.Populate,
        };

        public static T[] DeserializeJson<T>(string jsonData)
        {
            if (string.IsNullOrWhiteSpace(jsonData))
                return Array.Empty<T>();

            return JsonConvert.DeserializeObject<T[]>(jsonData, s_JsonSettings) ?? Array.Empty<T>();
        }
#endif

#if GAMEARCH_MESSAGEPACK
        public static T[] DeserializeMessagePack<T>(byte[] msgPackBytes)
        {
            if (msgPackBytes == null || msgPackBytes.Length == 0)
                return Array.Empty<T>();

            return MessagePackSerializer.Deserialize<T[]>(msgPackBytes) ?? Array.Empty<T>();
        }

#if GAMEARCH_UNITASK
        public static async UniTask<T[]> DeserializeMessagePackAsync<T>(byte[] msgPackBytes)
        {
            if (msgPackBytes == null || msgPackBytes.Length == 0)
                return Array.Empty<T>();

            using var memoryStream = new MemoryStream(msgPackBytes);
            return await MessagePackSerializer.DeserializeAsync<T[]>(memoryStream) ?? Array.Empty<T>();
        }
#endif
#endif
    }

    public class DataSet<E>
    {
        private readonly List<E> _data = new();
        public IReadOnlyList<E> Data => _data;

        public void ReadData(IEnumerable<E> items)
        {
            if (items == null) return;
            _data.AddRange(items);
        }

#if GAMEARCH_NEWTONSOFT_JSON
        public void ReadData(string jsonData) => ReadData(DataSerializerHelper.DeserializeJson<E>(jsonData));
#if GAMEARCH_UNITASK
        public UniTask ReadDataAsync(string jsonData)
        {
            ReadData(jsonData);
            return UniTask.CompletedTask;
        }
#endif
#endif

#if GAMEARCH_MESSAGEPACK
        public void ReadData(byte[] msgPackBytes) => ReadData(DataSerializerHelper.DeserializeMessagePack<E>(msgPackBytes));
#if GAMEARCH_UNITASK
        public async UniTask ReadDataAsync(byte[] msgPackBytes)
        {
            var items = await DataSerializerHelper.DeserializeMessagePackAsync<E>(msgPackBytes);
            ReadData(items);
        }
#endif
#endif

        public void Clear() => _data.Clear();
    }

    public class SingleData<K, E> where E : IDataKey<K>
    {
        public readonly E DEFAULT = default;

        protected readonly Dictionary<K, E> _dicData = new();
        public IReadOnlyDictionary<K, E> Dictionary => _dicData;
        public IReadOnlyCollection<E> Values => _dicData.Values;
        public int Count => _dicData.Count;

        public void ReadData(IEnumerable<E> items) => Ingest(items);

#if GAMEARCH_NEWTONSOFT_JSON
        public void ReadData(string jsonData) => Ingest(DataSerializerHelper.DeserializeJson<E>(jsonData));
#if GAMEARCH_UNITASK
        public UniTask ReadDataAsync(string jsonData)
        {
            Ingest(DataSerializerHelper.DeserializeJson<E>(jsonData));
            return UniTask.CompletedTask;
        }
#endif
#endif

#if GAMEARCH_MESSAGEPACK
        public void ReadData(byte[] msgPackBytes) => Ingest(DataSerializerHelper.DeserializeMessagePack<E>(msgPackBytes));
#if GAMEARCH_UNITASK
        public async UniTask ReadDataAsync(byte[] msgPackBytes)
        {
            var items = await DataSerializerHelper.DeserializeMessagePackAsync<E>(msgPackBytes);
            Ingest(items);
        }
#endif
#endif

        public E Get(in K key, bool suppressWarnings = false)
        {
            if (_dicData.TryGetValue(key, out var data))
                return data;

            if (!suppressWarnings)
                CoreLogger.LogError($"[SingleData] Data Not Exist: {typeof(E).Name} '{key}'");
            return default;
        }

        public bool TryGet(in K key, out E data, bool suppressWarnings = true)
        {
            if (_dicData.TryGetValue(key, out data))
                return true;

            data = default;
            if (!suppressWarnings)
                CoreLogger.LogError($"[SingleData] Data Not Exist: {typeof(E).Name} '{key}'");
            return false;
        }

        public void Traverse(Action<E> action)
        {
            if (action == null) return;
            foreach (var value in _dicData.Values)
                action(value);
        }

        public Dictionary<K, E>.Enumerator GetEnumerator() => _dicData.GetEnumerator();

        public void Clear() => _dicData.Clear();

        private void Ingest(IEnumerable<E> items)
        {
            if (items == null) return;
            foreach (var item in items)
            {
                if (!_dicData.TryAdd(item.Key, item))
                {
                    CoreLogger.LogError($"[SingleData] Duplicate key in {typeof(E).Name}, Key: {item.Key}");
                }
            }
        }
    }

    public class SingleData<K1, K2, K, E> : SingleData<K, E> where E : IDataKey<K>
    {
        private readonly Func<K1, K2, K> _onCalculateKey;

        public SingleData(Func<K1, K2, K> onCalculateKey)
        {
            _onCalculateKey = onCalculateKey ?? throw new ArgumentNullException(nameof(onCalculateKey));
        }

        public E Get(in K1 k1, in K2 k2, bool suppressWarnings = false)
        {
            var key = _onCalculateKey(k1, k2);
            if (_dicData.TryGetValue(key, out var data))
                return data;

            if (!suppressWarnings)
                CoreLogger.LogError($"[SingleData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}'");
            return default;
        }

        public bool TryGet(in K1 k1, in K2 k2, out E data, bool suppressWarnings = true)
        {
            var key = _onCalculateKey(k1, k2);
            if (_dicData.TryGetValue(key, out data))
                return true;

            data = default;
            if (!suppressWarnings)
                CoreLogger.LogError($"[SingleData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}'");
            return false;
        }
    }

    public class SingleData<K1, K2, K3, K, E> : SingleData<K, E> where E : IDataKey<K>
    {
        private readonly Func<K1, K2, K3, K> _onCalculateKey;

        public SingleData(Func<K1, K2, K3, K> onCalculateKey)
        {
            _onCalculateKey = onCalculateKey ?? throw new ArgumentNullException(nameof(onCalculateKey));
        }

        public E Get(in K1 k1, in K2 k2, in K3 k3, bool suppressWarnings = false)
        {
            var key = _onCalculateKey(k1, k2, k3);
            if (_dicData.TryGetValue(key, out var data))
                return data;

            if (!suppressWarnings)
                CoreLogger.LogError($"[SingleData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}', '{k3}'");
            return default;
        }

        public bool TryGet(in K1 k1, in K2 k2, in K3 k3, out E data, bool suppressWarnings = true)
        {
            var key = _onCalculateKey(k1, k2, k3);
            if (_dicData.TryGetValue(key, out data))
                return true;

            data = default;
            if (!suppressWarnings)
                CoreLogger.LogError($"[SingleData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}', '{k3}'");
            return false;
        }
    }

    public class GroupedData<K, E> where E : IDataKey<K>
    {
        public readonly E DEFAULT = default;

        protected readonly Dictionary<K, IReadOnlyList<E>> _dicData = new();
        public IReadOnlyDictionary<K, IReadOnlyList<E>> Dictionary => _dicData;
        public int GroupCount => _dicData.Count;

        public void ReadData(IEnumerable<E> items) => Ingest(items);

#if GAMEARCH_NEWTONSOFT_JSON
        public void ReadData(string jsonData) => Ingest(DataSerializerHelper.DeserializeJson<E>(jsonData));
#if GAMEARCH_UNITASK
        public UniTask ReadDataAsync(string jsonData)
        {
            Ingest(DataSerializerHelper.DeserializeJson<E>(jsonData));
            return UniTask.CompletedTask;
        }
#endif
#endif

#if GAMEARCH_MESSAGEPACK
        public void ReadData(byte[] msgPackBytes) => Ingest(DataSerializerHelper.DeserializeMessagePack<E>(msgPackBytes));
#if GAMEARCH_UNITASK
        public async UniTask ReadDataAsync(byte[] msgPackBytes)
        {
            var items = await DataSerializerHelper.DeserializeMessagePackAsync<E>(msgPackBytes);
            Ingest(items);
        }
#endif
#endif

        public IReadOnlyList<E> Get(in K key, bool suppressWarnings = false)
        {
            if (_dicData.TryGetValue(key, out var data))
                return data;

            if (!suppressWarnings)
                CoreLogger.LogError($"[GroupedData] Data Not Exist: {typeof(E).Name} '{key}'");
            return default;
        }

        public bool TryGet(in K key, out IReadOnlyList<E> data, bool suppressWarnings = true)
        {
            if (_dicData.TryGetValue(key, out data))
                return true;

            data = default;
            if (!suppressWarnings)
                CoreLogger.LogError($"[GroupedData] Data Not Exist: {typeof(E).Name} '{key}'");
            return false;
        }

        public void Traverse(Action<E> action)
        {
            if (action == null) return;
            foreach (var group in _dicData.Values)
            {
                for (int i = 0; i < group.Count; i++)
                    action(group[i]);
            }
        }

        public Dictionary<K, IReadOnlyList<E>>.Enumerator GetEnumerator() => _dicData.GetEnumerator();

        public void Clear() => _dicData.Clear();

        private void Ingest(IEnumerable<E> items)
        {
            if (items == null) return;
            foreach (var group in items.GroupBy(d => d.Key))
            {
                if (!_dicData.TryAdd(group.Key, group.ToList()))
                {
                    CoreLogger.LogError($"[GroupedData] Duplicate group key in {typeof(E).Name}, Key: {group.Key}");
                }
            }
        }
    }

    public class GroupedData<K1, K2, K, E> : GroupedData<K, E> where E : IDataKey<K>
    {
        private readonly Func<K1, K2, K> _onCalculateKey;

        public GroupedData(Func<K1, K2, K> onCalculateKey)
        {
            _onCalculateKey = onCalculateKey ?? throw new ArgumentNullException(nameof(onCalculateKey));
        }

        public IReadOnlyList<E> Get(in K1 k1, in K2 k2, bool suppressWarnings = false)
        {
            var key = _onCalculateKey(k1, k2);
            if (_dicData.TryGetValue(key, out var data))
                return data;

            if (!suppressWarnings)
                CoreLogger.LogError($"[GroupedData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}'");
            return default;
        }

        public bool TryGet(in K1 k1, in K2 k2, out IReadOnlyList<E> data, bool suppressWarnings = true)
        {
            var key = _onCalculateKey(k1, k2);
            if (_dicData.TryGetValue(key, out data))
                return true;

            data = default;
            if (!suppressWarnings)
                CoreLogger.LogError($"[GroupedData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}'");
            return false;
        }
    }

    public class GroupedData<K1, K2, K3, K, E> : GroupedData<K, E> where E : IDataKey<K>
    {
        private readonly Func<K1, K2, K3, K> _onCalculateKey;

        public GroupedData(Func<K1, K2, K3, K> onCalculateKey)
        {
            _onCalculateKey = onCalculateKey ?? throw new ArgumentNullException(nameof(onCalculateKey));
        }

        public IReadOnlyList<E> Get(in K1 k1, in K2 k2, in K3 k3, bool suppressWarnings = false)
        {
            var key = _onCalculateKey(k1, k2, k3);
            if (_dicData.TryGetValue(key, out var data))
                return data;

            if (!suppressWarnings)
                CoreLogger.LogError($"[GroupedData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}', '{k3}'");
            return default;
        }

        public bool TryGet(in K1 k1, in K2 k2, in K3 k3, out IReadOnlyList<E> data, bool suppressWarnings = true)
        {
            var key = _onCalculateKey(k1, k2, k3);
            if (_dicData.TryGetValue(key, out data))
                return true;

            data = default;
            if (!suppressWarnings)
                CoreLogger.LogError($"[GroupedData] Data Not Exist: {typeof(E).Name} '{k1}', '{k2}', '{k3}'");
            return false;
        }
    }
}
