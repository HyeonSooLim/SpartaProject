// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:AUTOMATION]
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

#if GAMEARCH_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build.AnalyzeRules;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
#endif

namespace GameArch.Editor
{
    /// <summary>
    /// SpriteAtlasAutomationSetting 레시피를 기반으로 SpriteAtlas V2 에셋을 생성·갱신하고
    /// 지정된 Addressables 그룹에 아틀라스를 등록하는 에디터 자동화 서비스.
    /// </summary>
    public static class SpriteAtlasAutomationService
    {
        public static void GenerateAll(SpriteAtlasAutomationSetting setting)
        {
            if (setting == null)
            {
                Debug.LogWarning("[SpriteAtlasAutomation] Setting asset is null.");
                return;
            }

            if (setting.recipes == null || setting.recipes.Count == 0)
            {
                Debug.LogWarning("[SpriteAtlasAutomation] No recipes configured.");
                return;
            }

            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            var generatedTargets = new List<(string atlasPath, SpriteAtlasAutomationSetting.AtlasRecipe recipe)>(setting.recipes.Count);

            for (int i = 0; i < setting.recipes.Count; i++)
            {
                var recipe = setting.recipes[i];
                if (recipe == null || string.IsNullOrWhiteSpace(recipe.atlasName))
                    continue;

                string atlasPath = GenerateRecipe(recipe);
                if (!string.IsNullOrEmpty(atlasPath))
                    generatedTargets.Add((atlasPath, recipe));
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

#if GAMEARCH_ADDRESSABLES
            RegisterToAddressables(generatedTargets);
#endif

            Debug.Log($"[SpriteAtlasAutomation] Completed generating {generatedTargets.Count} atlas(es).");
        }

        public static string GenerateRecipe(SpriteAtlasAutomationSetting.AtlasRecipe recipe)
        {
            if (recipe == null || string.IsNullOrWhiteSpace(recipe.atlasName))
                return null;

            string outputFolder = string.IsNullOrWhiteSpace(recipe.outputFolder)
                ? "Assets/AddressableResources/Atlases"
                : recipe.outputFolder.Trim().Replace('\\', '/').TrimEnd('/');

            string atlasName = recipe.atlasName.Trim();
            string atlasPath = $"{outputFolder}/{atlasName}.spriteatlasv2";

            var sprites = CollectSprites(recipe);
            if (sprites.Length == 0)
            {
                Debug.LogWarning($"[SpriteAtlasAutomation] No sprites found for recipe '{atlasName}'.");
                return null;
            }

            if (!CreateOrUpdateAtlas(atlasPath, sprites, recipe))
                return null;

            return atlasPath;
        }

        private static Object[] CollectSprites(SpriteAtlasAutomationSetting.AtlasRecipe recipe)
        {
            var excludePrefixes = new List<string>();
            if (recipe.excludeFolders != null)
            {
                for (int i = 0; i < recipe.excludeFolders.Count; i++)
                {
                    var folder = recipe.excludeFolders[i];
                    if (folder == null) continue;
                    string path = AssetDatabase.GetAssetPath(folder).Replace('\\', '/').TrimEnd('/');
                    if (!string.IsNullOrEmpty(path))
                        excludePrefixes.Add(path + "/");
                }
            }

            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            var collected = new List<Object>();

            if (recipe.sources != null)
            {
                for (int i = 0; i < recipe.sources.Count; i++)
                {
                    var source = recipe.sources[i];
                    if (source == null) continue;

                    string assetPath = AssetDatabase.GetAssetPath(source).Replace('\\', '/');
                    if (string.IsNullOrEmpty(assetPath)) continue;

                    if (AssetDatabase.IsValidFolder(assetPath))
                    {
                        CollectFromFolder(assetPath, excludePrefixes, seenKeys, collected);
                    }
                    else if (assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    {
                        CollectFromPrefabDependencies(assetPath, excludePrefixes, seenKeys, collected);
                    }
                    else
                    {
                        CollectFromSingleAsset(source, assetPath, excludePrefixes, seenKeys, collected);
                    }
                }
            }

            return collected.ToArray();
        }

        private static void CollectFromFolder(
            string folderPath,
            List<string> excludePrefixes,
            HashSet<string> seenKeys,
            List<Object> output)
        {
            var guids = AssetDatabase.FindAssets("t:Sprite", new[] { folderPath });
            var paths = new List<string>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');
                if (IsAllowedSpritePath(path, excludePrefixes))
                    paths.Add(path);
            }

            paths.Sort(StringComparer.Ordinal);
            for (int i = 0; i < paths.Count; i++)
                AddAllSpritesAtPath(paths[i], seenKeys, output);
        }

        private static void CollectFromPrefabDependencies(
            string prefabPath,
            List<string> excludePrefixes,
            HashSet<string> seenKeys,
            List<Object> output)
        {
            string[] deps = AssetDatabase.GetDependencies(prefabPath, true);
            Array.Sort(deps, StringComparer.Ordinal);

            for (int i = 0; i < deps.Length; i++)
            {
                string depPath = deps[i].Replace('\\', '/');
                if (!IsAllowedSpritePath(depPath, excludePrefixes))
                    continue;

                AddAllSpritesAtPath(depPath, seenKeys, output);
            }
        }

        private static void CollectFromSingleAsset(
            Object source,
            string assetPath,
            List<string> excludePrefixes,
            HashSet<string> seenKeys,
            List<Object> output)
        {
            if (!IsAllowedSpritePath(assetPath, excludePrefixes))
                return;

            if (source is Sprite directSprite)
            {
                string key = $"{assetPath}:{directSprite.name}";
                if (seenKeys.Add(key))
                    output.Add(directSprite);
                return;
            }

            AddAllSpritesAtPath(assetPath, seenKeys, output);
        }

        private static void AddAllSpritesAtPath(string assetPath, HashSet<string> seenKeys, List<Object> output)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite sprite && sprite != null)
                {
                    string key = $"{assetPath}:{sprite.name}";
                    if (seenKeys.Add(key))
                        output.Add(sprite);
                }
            }
        }

        private static bool IsAllowedSpritePath(string assetPath, List<string> excludePrefixes)
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.StartsWith("Assets/", StringComparison.Ordinal) ||
                assetPath.Contains("/Packages/", StringComparison.Ordinal))
            {
                return false;
            }

            for (int i = 0; i < excludePrefixes.Count; i++)
            {
                if (assetPath.StartsWith(excludePrefixes[i], StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private static bool CreateOrUpdateAtlas(
            string atlasPath,
            Object[] sprites,
            SpriteAtlasAutomationSetting.AtlasRecipe recipe)
        {
            SpriteAtlasAsset atlasAsset;
            if (File.Exists(atlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath) ?? new SpriteAtlasAsset();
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

            ConfigureAtlasImporter(atlasPath, recipe);
            Debug.Log($"[SpriteAtlasAutomation] Generated {atlasPath} with {sprites.Length} sprite(s) (includeInBuild={recipe.includeInBuild}).");
            return true;
        }

        private static void ConfigureAtlasImporter(string atlasPath, SpriteAtlasAutomationSetting.AtlasRecipe recipe)
        {
            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer == null)
                return;

            var textureSettings = importer.textureSettings;
            textureSettings.filterMode = recipe.filterMode;
            textureSettings.generateMipMaps = false;
            textureSettings.sRGB = true;
            textureSettings.readable = false;
            importer.textureSettings = textureSettings;

            var packingSettings = importer.packingSettings;
            packingSettings.padding = Mathf.Max(0, recipe.padding);
            packingSettings.enableTightPacking = false;
            packingSettings.enableRotation = false;
            packingSettings.enableAlphaDilation = recipe.enableAlphaDilation;
            importer.packingSettings = packingSettings;

            int maxSize = Mathf.Max(64, recipe.maxTextureSize);
            var androidFormat = recipe.filterMode == FilterMode.Point
                ? TextureImporterFormat.ASTC_4x4
                : TextureImporterFormat.ASTC_6x6;
            SetPlatformSettings(importer, "Android", androidFormat, maxSize);
            SetPlatformSettings(importer, "iOS", TextureImporterFormat.ASTC_4x4, maxSize);

            importer.includeInBuild = recipe.includeInBuild;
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

#if GAMEARCH_ADDRESSABLES
        private static void RegisterToAddressables(
            List<(string atlasPath, SpriteAtlasAutomationSetting.AtlasRecipe recipe)> targets)
        {
            if (targets == null || targets.Count == 0)
                return;

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                Debug.LogWarning("[SpriteAtlasAutomation] Addressables settings not found.");
                return;
            }

            bool anyMoved = false;
            for (int i = 0; i < targets.Count; i++)
            {
                var (atlasPath, recipe) = targets[i];
                if (string.IsNullOrWhiteSpace(recipe.addressablesGroupName))
                    continue;

                string groupName = recipe.addressablesGroupName.Trim();
                var group = AddressableHelper.GroupExists(groupName)
                    ? AddressableHelper.GetGroup(groupName)
                    : AddressableHelper.CreateGroup(groupName);
                if (group == null)
                    continue;

                if (recipe.packSeparatelyInGroup)
                {
                    var schema = group.GetSchema<BundledAssetGroupSchema>();
                    if (schema != null && schema.BundleMode != BundledAssetGroupSchema.BundlePackingMode.PackSeparately)
                        schema.BundleMode = BundledAssetGroupSchema.BundlePackingMode.PackSeparately;
                }

                string guid = AssetDatabase.AssetPathToGUID(atlasPath);
                if (string.IsNullOrEmpty(guid))
                    continue;

                var entry = settings.CreateOrMoveEntry(guid, group, false, false);
                entry.address = Path.GetFileNameWithoutExtension(atlasPath);
                anyMoved = true;
                Debug.Log($"[SpriteAtlasAutomation] Registered '{entry.address}' -> Group '{group.Name}' ({atlasPath})");
            }

            if (anyMoved)
            {
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, null, true);
                AssetDatabase.SaveAssets();
            }
        }

        public static string RunDuplicateBundleCheck()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
                return "AddressableAssetSettings not found.";

            var rule = new CheckBundleDupeDependencies();
            var results = rule.RefreshAnalysis(settings);

            var sb = new StringBuilder();
            sb.AppendLine($"CheckBundleDupeDependencies: {results.Count} result(s)");
            for (int i = 0; i < results.Count && i < 20; i++)
                sb.AppendLine($"  [{results[i].severity}] {results[i].resultName}");

            string report = sb.ToString();
            Debug.Log($"[SpriteAtlasAutomation] {report}");
            return report;
        }
#endif
    }
}
