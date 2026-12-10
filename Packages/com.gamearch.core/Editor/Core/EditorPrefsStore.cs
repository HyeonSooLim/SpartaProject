using UnityEditor;
using UnityEngine;

namespace GameArch.Editor
{
    /// <summary>
    /// Project-scoped EditorPrefs wrapper for Editor tools.
    /// Keeps Editor tool settings isolated from runtime PlayerPrefs.
    /// </summary>
    public static class EditorPrefsStore
    {
        private static string ProjectPrefix => $"GameArch_{Application.productName}_";

        private static string ScopedKey(string key) => ProjectPrefix + key;

        public static bool GetBool(string key, bool defaultValue = false)
            => EditorPrefs.GetBool(ScopedKey(key), defaultValue);

        public static void SetBool(string key, bool value)
            => EditorPrefs.SetBool(ScopedKey(key), value);

        public static int GetInt(string key, int defaultValue = 0)
            => EditorPrefs.GetInt(ScopedKey(key), defaultValue);

        public static void SetInt(string key, int value)
            => EditorPrefs.SetInt(ScopedKey(key), value);

        public static float GetFloat(string key, float defaultValue = 0f)
            => EditorPrefs.GetFloat(ScopedKey(key), defaultValue);

        public static void SetFloat(string key, float value)
            => EditorPrefs.SetFloat(ScopedKey(key), value);

        public static string GetString(string key, string defaultValue = "")
            => EditorPrefs.GetString(ScopedKey(key), defaultValue);

        public static void SetString(string key, string value)
            => EditorPrefs.SetString(ScopedKey(key), value ?? string.Empty);

        public static void DeleteKey(string key)
            => EditorPrefs.DeleteKey(ScopedKey(key));
    }

    public static class EditorToolPrefKeys
    {
        public const string TargetFrameRate = "TargetFrameRate";
        public const string BuildVersion = "Build_Version";
        public const string BuildBundleNumber = "Build_BundleNumber";
        public const string BuildDevMode = "Build_DevMode";
        public const string BuildCleanBuild = "Build_CleanBuild";
        public const string BuildOutputPath = "Build_OutputPath";
        public const string BuildName = "Build_Name";
        public const string BuildAppBundle = "Build_AppBundle";
        public const string BuildMarketType = "Build_MarketType";
        public const string AutoAddressableGrouping = "AutoAddressable_Grouping";
        public const string AutoAddressableAsset = "AutoAddressable_Asset";
        public const string AutoAddressableLabel = "AutoAddressable_Label";
        public const string AutoAddressableSchema = "AutoAddressable_Schema";
        public const string BootSceneEnabled = "BootScene_Enabled";
        public const string BootScenePath = "BootScene_Path";
    }
}
