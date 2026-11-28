using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameArch.Editor
{
    [CreateAssetMenu(fileName = "AssetValidationSettings", menuName = "GameArch/Editor/Asset Validation Settings")]
    public class AssetValidationSettings : ScriptableObject
    {
        [Tooltip("Enable automatic Texture isReadable enforcement on import.")]
        public bool enforceNonReadableTextures = true;

        [Tooltip("Asset folder prefixes where TextureImporter.isReadable will be automatically disabled.")]
        public List<string> nonReadableTextureFolderPrefixes = new()
        {
            "Assets/GameSource/UI"
        };

        [Tooltip("Log when an AudioClip or Prefab is imported (disabled by default to avoid console spam).")]
        public bool logImportedAudioAndPrefabs = false;

        private static AssetValidationSettings s_Cached;
        private static bool s_Initialized;

        [InitializeOnLoadMethod]
        private static void InitializeCache()
        {
            EditorApplication.delayCall += RefreshCache;
        }

        public static void RefreshCache()
        {
            if (EditorApplication.isUpdating) return;

            s_Initialized = true;
            string[] guids = AssetDatabase.FindAssets($"t:{nameof(AssetValidationSettings)}");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                s_Cached = AssetDatabase.LoadAssetAtPath<AssetValidationSettings>(path);
            }
            else
            {
                s_Cached = null;
            }
        }

        public static AssetValidationSettings FindOrDefault()
        {
            if (s_Cached != null) return s_Cached;
            if (!s_Initialized && !EditorApplication.isUpdating)
            {
                RefreshCache();
            }
            return s_Cached;
        }
    }

    public class CheckAssetInvalid : AssetPostprocessor
    {
        private void OnPostprocessTexture(Texture2D texture)
        {
            var settings = AssetValidationSettings.FindOrDefault();
            if (settings == null || !settings.enforceNonReadableTextures)
                return;

            if (assetImporter is not TextureImporter textureImporter || !textureImporter.isReadable)
                return;

            foreach (var prefix in settings.nonReadableTextureFolderPrefixes)
            {
                if (!string.IsNullOrEmpty(prefix) && assetPath.StartsWith(prefix))
                {
                    textureImporter.isReadable = false;
                    Debug.LogWarning($"[CheckAssetInvalid] Disabled TextureImporter.isReadable on '{assetPath}'.");
                    break;
                }
            }
        }

        private void OnPostprocessAudio(AudioClip clip)
        {
            var settings = AssetValidationSettings.FindOrDefault();
            if (settings != null && settings.logImportedAudioAndPrefabs)
            {
                Debug.Log($"[CheckAssetInvalid] Imported AudioClip: {assetPath}");
            }
        }

        private void OnPostprocessPrefab(GameObject gameObject)
        {
            var settings = AssetValidationSettings.FindOrDefault();
            if (settings != null && settings.logImportedAudioAndPrefabs)
            {
                Debug.Log($"[CheckAssetInvalid] Imported Prefab: {assetPath} ({gameObject.name})");
            }
        }
    }
}
