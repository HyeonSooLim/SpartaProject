using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GameArch.Utilities
{
    /// <summary>
    /// Runtime PlayerPrefs wrapper using string keys (or any Enum via generic overloads).
    /// Editor tool settings are intentionally separated into EditorPrefsStore.
    /// </summary>
    public static class DeviceRepository
    {
        private static readonly Dictionary<string, List<long>> s_LongListCache = new();
        private static readonly Dictionary<string, List<int>> s_IntListCache = new();
        private static readonly HashSet<string> s_RegisteredKeys = new();
        private static readonly HashSet<string> s_IgnoredOnClear = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ClearCache();
        }

        public static void IgnoreOnClear(string key)
        {
            if (!string.IsNullOrEmpty(key))
                s_IgnoredOnClear.Add(key);
        }

        public static void IgnoreOnClear<TKey>(TKey key) where TKey : struct, Enum
            => IgnoreOnClear(key.ToString());

        public static void ClearCache()
        {
            s_LongListCache.Clear();
            s_IntListCache.Clear();
        }

        /// <summary>
        /// Deletes all keys registered during this session (or keys of a specific Enum type),
        /// excluding keys marked with IgnoreOnClear.
        /// </summary>
        public static void ClearRegisteredKeys()
        {
            foreach (var key in s_RegisteredKeys)
            {
                if (s_IgnoredOnClear.Contains(key))
                    continue;
                PlayerPrefs.DeleteKey(key);
            }
            ClearCache();
        }

        public static void ClearKeys<TKey>() where TKey : struct, Enum
        {
            foreach (var enumItem in Enum.GetValues(typeof(TKey)))
            {
                string key = enumItem.ToString();
                if (s_IgnoredOnClear.Contains(key))
                    continue;
                PlayerPrefs.DeleteKey(key);
            }
            ClearCache();
        }

        #region Primitive Save / Load

        public static void SaveBool(string key, bool value)
        {
            s_RegisteredKeys.Add(key);
            PlayerPrefs.SetInt(key, value ? 1 : 0);
        }

        public static void SaveBool<TKey>(TKey key, bool value) where TKey : struct, Enum
            => SaveBool(key.ToString(), value);

        public static bool LoadBool(string key, bool defaultValue = false)
        {
            s_RegisteredKeys.Add(key);
            if (!PlayerPrefs.HasKey(key))
                SaveBool(key, defaultValue);
            return PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) == 1;
        }

        public static bool LoadBool<TKey>(TKey key, bool defaultValue = false) where TKey : struct, Enum
            => LoadBool(key.ToString(), defaultValue);

        public static bool LoadAndSaveBool(string key, bool defaultValue, bool newValue)
        {
            bool previous = LoadBool(key, defaultValue);
            SaveBool(key, newValue);
            return previous;
        }

        public static void SaveInt(string key, int value)
        {
            s_RegisteredKeys.Add(key);
            PlayerPrefs.SetInt(key, value);
        }

        public static void SaveInt<TKey>(TKey key, int value) where TKey : struct, Enum
            => SaveInt(key.ToString(), value);

        public static int LoadInt(string key, int defaultValue = 0)
        {
            s_RegisteredKeys.Add(key);
            if (!PlayerPrefs.HasKey(key))
                SaveInt(key, defaultValue);
            return PlayerPrefs.GetInt(key, defaultValue);
        }

        public static int LoadInt<TKey>(TKey key, int defaultValue = 0) where TKey : struct, Enum
            => LoadInt(key.ToString(), defaultValue);

        public static void SaveFloat(string key, float value)
        {
            s_RegisteredKeys.Add(key);
            PlayerPrefs.SetFloat(key, value);
        }

        public static void SaveFloat<TKey>(TKey key, float value) where TKey : struct, Enum
            => SaveFloat(key.ToString(), value);

        public static float LoadFloat(string key, float defaultValue = 0f)
        {
            s_RegisteredKeys.Add(key);
            if (!PlayerPrefs.HasKey(key))
                SaveFloat(key, defaultValue);
            // Fixed: previously called PlayerPrefs.GetInt instead of GetFloat
            return PlayerPrefs.GetFloat(key, defaultValue);
        }

        public static float LoadFloat<TKey>(TKey key, float defaultValue = 0f) where TKey : struct, Enum
            => LoadFloat(key.ToString(), defaultValue);

        public static void SaveString(string key, string value)
        {
            s_RegisteredKeys.Add(key);
            PlayerPrefs.SetString(key, value ?? string.Empty);
        }

        public static void SaveString<TKey>(TKey key, string value) where TKey : struct, Enum
            => SaveString(key.ToString(), value);

        public static string LoadString(string key, string defaultValue = "")
        {
            s_RegisteredKeys.Add(key);
            if (!PlayerPrefs.HasKey(key))
                SaveString(key, defaultValue);
            return PlayerPrefs.GetString(key, defaultValue);
        }

        public static string LoadString<TKey>(TKey key, string defaultValue = "") where TKey : struct, Enum
            => LoadString(key.ToString(), defaultValue);

        #endregion

        #region Long List

        public static void SaveLongList(string key, IReadOnlyList<long> dataSet = null)
        {
            s_RegisteredKeys.Add(key);
            string serialized = (dataSet != null && dataSet.Count > 0)
                ? string.Join(",", dataSet)
                : string.Empty;
            PlayerPrefs.SetString(key, serialized);
        }

        public static List<long> LoadLongList(string key)
        {
            s_RegisteredKeys.Add(key);
            if (s_LongListCache.TryGetValue(key, out var cached))
                return cached;

            var list = new List<long>();
            if (!PlayerPrefs.HasKey(key))
            {
                SaveLongList(key, list);
            }
            else
            {
                string raw = PlayerPrefs.GetString(key, string.Empty);
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] tokens = raw.Split(',');
                    for (int i = 0; i < tokens.Length; i++)
                    {
                        if (long.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out long val))
                            list.Add(val);
                    }
                }
            }

            s_LongListCache[key] = list;
            return list;
        }

        public static void ClearLongList(string key)
        {
            if (s_LongListCache.TryGetValue(key, out var list))
                list.Clear();
            PlayerPrefs.DeleteKey(key);
        }

        public static void AddToLongList(string key, long value, bool saveImmediately = true)
        {
            var list = LoadLongList(key);
            list.Add(value);
            if (saveImmediately)
                SaveLongList(key, list);
        }

        public static bool RemoveFromLongList(string key, long value, bool saveImmediately = true)
        {
            var list = LoadLongList(key);
            bool removed = list.Remove(value);
            if (removed && saveImmediately)
                SaveLongList(key, list);
            return removed;
        }

        public static bool ContainsInLongList(string key, long value)
            => LoadLongList(key).Contains(value);

        #endregion

        #region Int List

        public static void SaveIntList(string key, IReadOnlyList<int> dataSet = null)
        {
            s_RegisteredKeys.Add(key);
            string serialized = (dataSet != null && dataSet.Count > 0)
                ? string.Join(",", dataSet)
                : string.Empty;
            PlayerPrefs.SetString(key, serialized);
        }

        public static List<int> LoadIntList(string key)
        {
            s_RegisteredKeys.Add(key);
            if (s_IntListCache.TryGetValue(key, out var cached))
                return cached;

            var list = new List<int>();
            if (!PlayerPrefs.HasKey(key))
            {
                SaveIntList(key, list);
            }
            else
            {
                string raw = PlayerPrefs.GetString(key, string.Empty);
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] tokens = raw.Split(',');
                    for (int i = 0; i < tokens.Length; i++)
                    {
                        if (int.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
                            list.Add(val);
                    }
                }
            }

            s_IntListCache[key] = list;
            return list;
        }

        public static void ClearIntList(string key)
        {
            if (s_IntListCache.TryGetValue(key, out var list))
                list.Clear();
            PlayerPrefs.DeleteKey(key);
        }

        public static void AddToIntList(string key, int value, bool saveImmediately = true)
        {
            var list = LoadIntList(key);
            list.Add(value);
            if (saveImmediately)
                SaveIntList(key, list);
        }

        public static bool RemoveFromIntList(string key, int value, bool saveImmediately = true)
        {
            var list = LoadIntList(key);
            bool removed = list.Remove(value);
            if (removed && saveImmediately)
                SaveIntList(key, list);
            return removed;
        }

        public static bool ContainsInIntList(string key, int value)
            => LoadIntList(key).Contains(value);

        public static int CountInIntList(string key)
            => LoadIntList(key).Count;

        #endregion
    }
}
