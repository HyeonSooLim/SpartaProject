// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:PREBUILD]
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

#if UNITY_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
#endif

namespace SpartaGame.Editor
{
    /// <summary>
    /// 빌드 전처리 단계에서 UI 프리팹 참조 스프라이트(UI_Common)와 아이콘(UI_Icons)을
    /// SpriteAtlas V2 에셋으로 자동 생성·갱신하고 Addressables 그룹에 등록하는 제너레이터.
    /// </summary>
    public sealed class SpriteAtlasPrebuildGenerator : IPreprocessBuildWithReport
    {
        private const string UiPrefabsFolder = "Assets/AddressableResources/Prefabs/UI";
        private const string IconsFolder = "Assets/AddressableResources/Icons";
        private const string UiCommonAtlasPath = "Assets/AddressableResources/Atlases/UI_Common.spriteatlasv2";
        private const string UiIconsAtlasPath = "Assets/AddressableResources/Atlases/UI_Icons.spriteatlasv2";
        private const string UiGroupName = "UI";
        private const string AtlasGroupName = "Atlases";
        private const string IconsGroupName = "Icons";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            GenerateAllAtlases();
        }

        public static void GenerateAllAtlases()
        {
            Debug.Log("[SpriteAtlas] Generating SpriteAtlas V2 assets for Addressables...");

            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            var generatedTargets = new List<(string atlasPath, string groupName)>(2);

            var uiSprites = CollectUiPrefabSprites();
            if (CreateOrUpdateAtlas(
                UiCommonAtlasPath,
                uiSprites,
                includeInBuild: false,
                FilterMode.Bilinear,
                padding: 4,
                enableAlphaDilation: true,
                androidFormat: TextureImporterFormat.ASTC_6x6,
                iosFormat: TextureImporterFormat.ASTC_4x4,
                maxTextureSize: 2048))
            {
                generatedTargets.Add((UiCommonAtlasPath, UiGroupName));
            }

            var iconSprites = CollectFolderSprites(IconsFolder);
            if (CreateOrUpdateAtlas(
                UiIconsAtlasPath,
                iconSprites,
                includeInBuild: false,
                FilterMode.Point,
                padding: 2,
                enableAlphaDilation: false,
                androidFormat: TextureImporterFormat.ASTC_4x4,
                iosFormat: TextureImporterFormat.ASTC_4x4,
                maxTextureSize: 1024))
            {
                generatedTargets.Add((UiIconsAtlasPath, AtlasGroupName));
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SetupAddressables(generatedTargets);
        }

        private static Object[] CollectUiPrefabSprites()
        {
            var prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { UiPrefabsFolder });
            var seenPaths = new HashSet<string>(StringComparer.Ordinal);
            var spritePaths = new List<string>();

            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                if (string.IsNullOrEmpty(prefabPath)) continue;

                string[] deps = AssetDatabase.GetDependencies(prefabPath, true);
                for (int j = 0; j < deps.Length; j++)
                {
                    string depPath = deps[j];
                    if (!IsValidProjectSprite(depPath)) continue;
                    if (depPath.StartsWith(IconsFolder + "/", StringComparison.Ordinal)) continue;
                    if (seenPaths.Add(depPath))
                        spritePaths.Add(depPath);
                }
            }

            spritePaths.Sort(StringComparer.Ordinal);
            return LoadSpritesFromPaths(spritePaths);
        }

        private static Object[] CollectFolderSprites(string folder)
        {
            var guids = AssetDatabase.FindAssets("t:Sprite", new[] { folder });
            var seenPaths = new HashSet<string>(StringComparer.Ordinal);
            var spritePaths = new List<string>(guids.Length);

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (IsValidProjectSprite(path) && seenPaths.Add(path))
                    spritePaths.Add(path);
            }

            spritePaths.Sort(StringComparer.Ordinal);
            return LoadSpritesFromPaths(spritePaths);
        }

        private static Object[] LoadSpritesFromPaths(List<string> paths)
        {
            var result = new List<Object>(paths.Count);
            for (int i = 0; i < paths.Count; i++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(paths[i]);
                if (sprite != null)
                    result.Add(sprite);
            }
            return result.ToArray();
        }

        private static bool IsValidProjectSprite(string assetPath)
        {
            return !string.IsNullOrEmpty(assetPath) &&
                   assetPath.StartsWith("Assets/", StringComparison.Ordinal) &&
                   !assetPath.Contains("/Packages/", StringComparison.Ordinal);
        }

        private static bool CreateOrUpdateAtlas(
            string atlasPath,
            Object[] sprites,
            bool includeInBuild,
            FilterMode filterMode,
            int padding,
            bool enableAlphaDilation,
            TextureImporterFormat androidFormat,
            TextureImporterFormat iosFormat,
            int maxTextureSize)
        {
            if (sprites == null || sprites.Length == 0)
            {
                Debug.LogWarning($"[SpriteAtlas] No sprites found for {atlasPath}");
                return false;
            }

            SpriteAtlasAsset atlasAsset;
            if (File.Exists(atlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath);
                if (atlasAsset == null)
                    atlasAsset = new SpriteAtlasAsset();

                var runtimeAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                if (runtimeAtlas != null)
                {
                    var existing = runtimeAtlas.GetPackables();
                    if (existing != null && existing.Length > 0)
                        atlasAsset.Remove(existing);
                }
            }
            else
            {
                atlasAsset = new SpriteAtlasAsset();
                string dir = Path.GetDirectoryName(atlasPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
            }

            atlasAsset.Add(sprites);
            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath);

            ConfigureAtlasImporter(
                atlasPath,
                includeInBuild,
                filterMode,
                padding,
                enableAlphaDilation,
                androidFormat,
                iosFormat,
                maxTextureSize);

            Debug.Log($"[SpriteAtlas] Generated {atlasPath} with {sprites.Length} sprites (includeInBuild={includeInBuild})");
            return true;
        }

        private static void ConfigureAtlasImporter(
            string atlasPath,
            bool includeInBuild,
            FilterMode filterMode,
            int padding,
            bool enableAlphaDilation,
            TextureImporterFormat androidFormat,
            TextureImporterFormat iosFormat,
            int maxTextureSize)
        {
            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer == null)
                return;

            var textureSettings = importer.textureSettings;
            textureSettings.filterMode = filterMode;
            textureSettings.generateMipMaps = false;
            textureSettings.sRGB = true;
            textureSettings.readable = false;
            importer.textureSettings = textureSettings;

            var packingSettings = importer.packingSettings;
            packingSettings.padding = padding;
            packingSettings.enableTightPacking = false;
            packingSettings.enableRotation = false;
            packingSettings.enableAlphaDilation = enableAlphaDilation;
            importer.packingSettings = packingSettings;

            SetPlatformSettings(importer, "Android", androidFormat, maxTextureSize);
            SetPlatformSettings(importer, "iOS", iosFormat, maxTextureSize);

            importer.includeInBuild = includeInBuild;
            importer.SaveAndReimport();
        }

        private static void SetPlatformSettings(
            SpriteAtlasImporter importer,
            string platformName,
            TextureImporterFormat format,
            int maxTextureSize)
        {
            var settings = new TextureImporterPlatformSettings
            {
                name = platformName,
                overridden = true,
                maxTextureSize = maxTextureSize,
                format = format
            };
            importer.SetPlatformSettings(settings);
        }

        private static void SetupAddressables(List<(string atlasPath, string groupName)> targets)
        {
#if UNITY_ADDRESSABLES
            if (targets == null || targets.Count == 0)
                return;

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                Debug.LogError("[SpriteAtlas] Addressables settings not found.");
                return;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                string atlasPath = targets[i].atlasPath;
                string preferredGroup = targets[i].groupName;

                var group = ResolveTargetGroup(settings, preferredGroup);
                if (group == null)
                {
                    Debug.LogError($"[SpriteAtlas] Failed to find or create Addressables group '{preferredGroup}'.");
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(atlasPath);
                if (string.IsNullOrEmpty(guid))
                {
                    Debug.LogWarning($"[SpriteAtlas] Could not find GUID for {atlasPath}");
                    continue;
                }

                var entry = settings.CreateOrMoveEntry(guid, group, false, false);
                string atlasName = Path.GetFileNameWithoutExtension(atlasPath);
                entry.address = atlasName;
                Debug.Log($"[SpriteAtlas] Registered Addressable atlas: {atlasName} -> Group '{group.Name}' ({atlasPath})");
            }

            CleanupRedundantIconEntries(settings);

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true);
            AssetDatabase.SaveAssets();
#else
            Debug.LogError("[SpriteAtlas] Addressables package is not installed.");
#endif
        }

#if UNITY_ADDRESSABLES
        private static AddressableAssetGroup ResolveTargetGroup(AddressableAssetSettings settings, string preferredGroupName)
        {
            var group = !string.IsNullOrEmpty(preferredGroupName)
                ? settings.FindGroup(preferredGroupName)
                : null;

            if (group != null)
            {
                if (string.Equals(group.Name, AtlasGroupName, StringComparison.Ordinal))
                {
                    var existingSchema = group.GetSchema<BundledAssetGroupSchema>();
                    if (existingSchema != null &&
                        existingSchema.BundleMode != BundledAssetGroupSchema.BundlePackingMode.PackSeparately)
                    {
                        existingSchema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
                    }
                }
                return group;
            }

            string groupToCreate = string.Equals(preferredGroupName, UiGroupName, StringComparison.Ordinal)
                ? AtlasGroupName
                : preferredGroupName;

            var fallbackGroup = settings.FindGroup(groupToCreate);
            if (fallbackGroup != null)
                return fallbackGroup;

            var created = settings.CreateGroup(
                groupToCreate,
                false,
                false,
                false,
                settings.DefaultGroup != null ? settings.DefaultGroup.Schemas : null);

            if (created != null)
            {
                if (!created.HasSchema<BundledAssetGroupSchema>())
                    created.AddSchema<BundledAssetGroupSchema>();
                if (!created.HasSchema<ContentUpdateGroupSchema>())
                    created.AddSchema<ContentUpdateGroupSchema>();

                var bundledSchema = created.GetSchema<BundledAssetGroupSchema>();
                if (bundledSchema != null && string.Equals(groupToCreate, AtlasGroupName, StringComparison.Ordinal))
                    bundledSchema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
            }

            return created;
        }

        private static void CleanupRedundantIconEntries(AddressableAssetSettings settings)
        {
            var iconsGroup = settings.FindGroup(IconsGroupName);
            if (iconsGroup == null)
                return;

            var guidsToRemove = new List<string>();
            foreach (var entry in iconsGroup.entries)
            {
                if (entry != null &&
                    !string.IsNullOrEmpty(entry.AssetPath) &&
                    entry.AssetPath.StartsWith(IconsFolder + "/", StringComparison.Ordinal))
                {
                    guidsToRemove.Add(entry.guid);
                }
            }

            for (int i = 0; i < guidsToRemove.Count; i++)
                settings.RemoveAssetEntry(guidsToRemove[i], false);

            if (iconsGroup.entries.Count == 0)
            {
                settings.RemoveGroup(iconsGroup);
                Debug.Log($"[SpriteAtlas] Removed redundant Addressables group '{IconsGroupName}' after packing into UI_Icons.");
            }
            else if (guidsToRemove.Count > 0)
            {
                Debug.Log($"[SpriteAtlas] Removed {guidsToRemove.Count} redundant icon entries from '{IconsGroupName}'.");
            }
        }
#endif
    }
}
