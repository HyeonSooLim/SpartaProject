using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Assets.PixelFantasy.Common.Scripts.CollectionScripts;
using Assets.PixelFantasy.PixelHeroes.Common.Scripts.CharacterScripts;
using UnityEditor;
using UnityEditor.U2D.Animation;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D.Animation;
using Object = UnityEngine.Object;

namespace SpartaGame.Editor
{
    public enum PrefabBakeStatus
    {
        ReadyToBake,
        AlreadyBaked,
        AlreadyBakedWithBackup,
        Unsupported
    }

    [Serializable]
    public sealed class CharacterPresetData
    {
        public string PrefabGuid;
        public string PrefabPath;
        public string OutputName;
        public string SpriteCollectionGuid;
        public string SavedAtUtc;

        public string Body;
        public string Head;
        public string Ears;
        public string Eyes;
        public string Mouth;
        public string Hair;
        public string Armor;
        public string Helmet;
        public string Weapon;
        public string WeaponSecondary;
        public string Firearm;
        public string Shield;
        public string Cape;
        public string Back;
        public string Mask;
        public string Horns;
        public string Arms;
        public string Legs;
        public bool RebuildOnStart = true;
    }

    public sealed class BakeTargetEntry
    {
        public GameObject Prefab;
        public string PrefabPath;
        public string OutputName;
        public bool Selected;
        public PrefabBakeStatus Status;
        public string BackupPresetPath;
    }

    public sealed class BakeOptions
    {
        public string SpriteLibraryFolder = "Assets/AddressableResources/SpriteLibrary";
        public string TexturesFolder = "Assets/AddressableResources/SpriteLibrary/Textures";
        public string BackupFolder = "Assets/Editor/PixelHeroPresets";
        public bool BackupPresets = true;
        public bool RemoveCharacterBuilder = true;
        public TextureImporterCompression TextureCompression = TextureImporterCompression.Uncompressed;
        public bool IsReadable = false;
        public bool MipmapEnabled = false;
        public float PixelsPerUnit = 16f;
    }

    public readonly struct BakeSummary
    {
        public readonly int BakedCount;
        public readonly int SkippedCount;
        public readonly int FailedCount;
        public readonly int BackupCount;
        public readonly IReadOnlyList<string> Errors;

        public BakeSummary(int bakedCount, int skippedCount, int failedCount, int backupCount, IReadOnlyList<string> errors)
        {
            BakedCount = bakedCount;
            SkippedCount = skippedCount;
            FailedCount = failedCount;
            BackupCount = backupCount;
            Errors = errors ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// PixelHeroes 캐릭터/몬스터 프리팹의 런타임 합성(CharacterBuilder)을
    /// 사전 베이크된 스프라이트 시트 PNG + SpriteLibraryAsset(.spriteLib) 구조로 변환하고,
    /// 재편집을 위한 파츠 조합 JSON 백업 및 CharacterBuilder 복원을 수행하는 에디터 도구.
    /// </summary>
    public static class PixelHeroCharacterBaker
    {
        private const string ExampleTexturePath = "Assets/PixelFantasy/PixelHeroes/Common/Sprites/Example.png";
        private const string DefaultSpriteCollectionPath = "Assets/PixelFantasy/PixelHeroes/FantasyHeroes/EditorResources/SpriteCollection.asset";
        private const string LegacySpriteCollectionPath = "Assets/PixelFantasy/PixelHeroes/FantasyHeroes/Resources/SpriteCollection.asset";

        /// <summary>
        /// 선택한 오브젝트(프리팹 1개·여러 개, 씬 인스턴스, 폴더)에서 중복 없는 프리팹 에셋 경로 목록을 수집함.
        /// </summary>
        public static List<string> CollectPrefabPaths(IEnumerable<Object> objects, bool onlyWithCharacterBuilderForFolders = false)
        {
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (objects == null)
                return new List<string>();

            foreach (var obj in objects)
            {
                if (obj == null) continue;

                string assetPath = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    if (AssetDatabase.IsValidFolder(assetPath))
                    {
                        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { assetPath });
                        for (int i = 0; i < guids.Length; i++)
                        {
                            string prefabPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                            if (string.IsNullOrEmpty(prefabPath)) continue;

                            if (onlyWithCharacterBuilderForFolders)
                            {
                                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                                if (prefab == null || prefab.GetComponentInChildren<CharacterBuilder>(true) == null)
                                    continue;
                            }

                            uniquePaths.Add(prefabPath);
                        }
                    }
                    else if (assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    {
                        uniquePaths.Add(assetPath);
                    }

                    continue;
                }

                if (obj is GameObject go)
                {
                    string instancePrefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                    if (!string.IsNullOrEmpty(instancePrefabPath) && instancePrefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        uniquePaths.Add(instancePrefabPath);
                }
            }

            var result = uniquePaths.ToList();
            result.Sort(StringComparer.OrdinalIgnoreCase);
            return result;
        }

        /// <summary>
        /// 이미 연결된 SpriteLibraryAsset 이름 또는 프리팹 파일명으로부터 기본 출력 파일명을 추론함.
        /// </summary>
        public static string InferDefaultOutputName(string prefabPath)
        {
            if (string.IsNullOrEmpty(prefabPath))
                return string.Empty;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab != null)
            {
                var sl = prefab.GetComponentInChildren<SpriteLibrary>(true);
                if (sl != null && sl.spriteLibraryAsset != null)
                {
                    string libPath = AssetDatabase.GetAssetPath(sl.spriteLibraryAsset);
                    if (!string.IsNullOrEmpty(libPath))
                        return Path.GetFileNameWithoutExtension(libPath);
                }
            }

            return Path.GetFileNameWithoutExtension(prefabPath);
        }

        /// <summary>
        /// 프리팹의 현재 베이크 가능 여부 및 백업 JSON 존재 상태를 판정함.
        /// </summary>
        public static PrefabBakeStatus EvaluateStatus(
            string prefabPath,
            string outputName,
            string backupFolder,
            out string backupPresetPath)
        {
            backupPresetPath = ResolveExistingBackupPath(prefabPath, outputName, backupFolder);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                return PrefabBakeStatus.Unsupported;

            if (prefab.GetComponentInChildren<CharacterBuilder>(true) != null)
                return PrefabBakeStatus.ReadyToBake;

            if (prefab.GetComponentInChildren<SpriteLibrary>(true) != null)
            {
                return !string.IsNullOrEmpty(backupPresetPath)
                    ? PrefabBakeStatus.AlreadyBakedWithBackup
                    : PrefabBakeStatus.AlreadyBaked;
            }

            return PrefabBakeStatus.Unsupported;
        }

        /// <summary>
        /// CharacterBuilder의 SpriteCollection GUID와 18개 파츠 문자열을 JSON 프리셋으로 저장함.
        /// </summary>
        public static string SaveBackupPreset(CharacterBuilder cb, string prefabPath, string outputName, string backupFolder)
        {
            if (cb == null)
                throw new ArgumentNullException(nameof(cb));
            if (string.IsNullOrEmpty(prefabPath))
                throw new ArgumentException("Prefab path is empty.", nameof(prefabPath));
            if (string.IsNullOrEmpty(backupFolder))
                throw new ArgumentException("Backup folder is empty.", nameof(backupFolder));

            string safeName = string.IsNullOrWhiteSpace(outputName)
                ? Path.GetFileNameWithoutExtension(prefabPath)
                : outputName.Trim();

            EnsureDirectory(backupFolder);
            string jsonPath = CombineAssetPath(backupFolder, $"{safeName}.json");

            string collectionGuid = string.Empty;
            if (cb.SpriteCollection != null)
            {
                string collectionPath = AssetDatabase.GetAssetPath(cb.SpriteCollection);
                if (!string.IsNullOrEmpty(collectionPath))
                    collectionGuid = AssetDatabase.AssetPathToGUID(collectionPath);
            }

            var data = new CharacterPresetData
            {
                PrefabGuid = AssetDatabase.AssetPathToGUID(prefabPath),
                PrefabPath = prefabPath,
                OutputName = safeName,
                SpriteCollectionGuid = collectionGuid,
                SavedAtUtc = DateTime.UtcNow.ToString("O"),
                Body = cb.Body,
                Head = cb.Head,
                Ears = cb.Ears,
                Eyes = cb.Eyes,
                Mouth = cb.Mouth,
                Hair = cb.Hair,
                Armor = cb.Armor,
                Helmet = cb.Helmet,
                Weapon = cb.Weapon,
                WeaponSecondary = cb.WeaponSecondary,
                Firearm = cb.Firearm,
                Shield = cb.Shield,
                Cape = cb.Cape,
                Back = cb.Back,
                Mask = cb.Mask,
                Horns = cb.Horns,
                Arms = cb.Arms,
                Legs = cb.Legs,
                RebuildOnStart = cb.RebuildOnStart
            };

            File.WriteAllText(jsonPath, JsonUtility.ToJson(data, true));
            return jsonPath;
        }

        /// <summary>
        /// 선택된 타겟 목록을 일괄 베이크하여 PNG, .spriteLib, 프리팹 갱신 및 JSON 백업을 수행함.
        /// </summary>
        public static BakeSummary BakeTargets(IReadOnlyList<BakeTargetEntry> entries, BakeOptions options)
        {
            if (entries == null || entries.Count == 0)
                return new BakeSummary(0, 0, 0, 0, Array.Empty<string>());

            options ??= new BakeOptions();

            var exampleTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(ExampleTexturePath);
            var exampleImporter = AssetImporter.GetAtPath(ExampleTexturePath) as TextureImporter;
            if (exampleTexture == null || exampleImporter == null)
                throw new FileNotFoundException($"Example texture or importer not found at '{ExampleTexturePath}'.");

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var exampleData = factory.GetSpriteEditorDataProviderFromObject(exampleImporter);
            exampleData.InitSpriteEditorDataProvider();
            SpriteRect[] exampleRects = exampleData.GetSpriteRects();
            if (exampleRects == null || exampleRects.Length == 0)
                throw new InvalidOperationException($"Example texture '{ExampleTexturePath}' has no SpriteRects.");

            EnsureDirectory(options.SpriteLibraryFolder);
            EnsureDirectory(options.TexturesFolder);
            if (options.BackupPresets)
                EnsureDirectory(options.BackupFolder);

            int bakedCount = 0;
            int skippedCount = 0;
            int failedCount = 0;
            int backupCount = 0;
            var errors = new List<string>();

            var selectedEntries = entries.Where(e => e != null && e.Selected && !string.IsNullOrEmpty(e.PrefabPath)).ToList();
            if (selectedEntries.Count == 0)
                return new BakeSummary(0, 0, 0, 0, Array.Empty<string>());

            try
            {
                for (int i = 0; i < selectedEntries.Count; i++)
                {
                    var entry = selectedEntries[i];
                    EditorUtility.DisplayProgressBar(
                        "Baking PixelHero Characters",
                        $"{entry.PrefabPath} ({i + 1}/{selectedEntries.Count})",
                        (float)i / selectedEntries.Count);

                    try
                    {
                        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.PrefabPath);
                        if (prefab == null)
                        {
                            errors.Add($"Prefab not found: {entry.PrefabPath}");
                            failedCount++;
                            continue;
                        }

                        var cbPrefab = prefab.GetComponentInChildren<CharacterBuilder>(true);
                        if (cbPrefab == null)
                        {
                            skippedCount++;
                            continue;
                        }

                        string outputName = string.IsNullOrWhiteSpace(entry.OutputName)
                            ? InferDefaultOutputName(entry.PrefabPath)
                            : entry.OutputName.Trim();
                        entry.OutputName = outputName;

                        if (options.BackupPresets)
                        {
                            string backupPath = SaveBackupPreset(cbPrefab, entry.PrefabPath, outputName, options.BackupFolder);
                            entry.BackupPresetPath = backupPath;
                            backupCount++;
                        }

                        string texturePath = CombineAssetPath(options.TexturesFolder, $"{outputName}.png");
                        string spriteLibPath = CombineAssetPath(options.SpriteLibraryFolder, $"{outputName}.spriteLib");

                        byte[] pngBytes = RenderMergedPng(prefab, entry.PrefabPath);
                        File.WriteAllBytes(texturePath, pngBytes);

                        ConfigureAndSliceTexture(texturePath, exampleTexture, exampleImporter, factory, exampleRects, options);
                        BuildSpriteLibraryAsset(texturePath, spriteLibPath);

                        var bakedLib = AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(spriteLibPath);
                        if (bakedLib == null)
                            throw new InvalidOperationException($"Failed to load SpriteLibraryAsset at '{spriteLibPath}'.");

                        Sprite idle0 = bakedLib.GetSprite("Idle", "0");
                        if (idle0 == null)
                            throw new InvalidOperationException($"Baked SpriteLibraryAsset '{spriteLibPath}' is missing Idle/0 sprite.");

                        UpdatePrefab(entry.PrefabPath, bakedLib, idle0, options.RemoveCharacterBuilder);
                        bakedCount++;
                        Debug.Log($"[PixelHeroCharacterBaker] 베이크 완료: {entry.PrefabPath} -> {spriteLibPath}");
                    }
                    catch (Exception ex)
                    {
                        failedCount++;
                        string msg = $"{entry.PrefabPath}: {ex.Message}";
                        errors.Add(msg);
                        Debug.LogError($"[PixelHeroCharacterBaker] 베이크 실패 ({entry.PrefabPath}): {ex}");
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            return new BakeSummary(bakedCount, skippedCount, failedCount, backupCount, errors);
        }

        /// <summary>
        /// 백업된 JSON 프리셋에서 프리팹의 CharacterBuilder 컴포넌트와 파츠 설정을 복원함.
        /// </summary>
        public static bool RestoreCharacterBuilderFromBackup(string prefabPath, string backupJsonPath)
        {
            if (string.IsNullOrEmpty(prefabPath) || !File.Exists(backupJsonPath))
                return false;

            string json = File.ReadAllText(backupJsonPath);
            var data = JsonUtility.FromJson<CharacterPresetData>(json);
            if (data == null)
                return false;

            var collection = ResolveSpriteCollection(data.SpriteCollectionGuid);
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var cb = root.GetComponentInChildren<CharacterBuilder>(true);
                if (cb == null)
                    cb = root.AddComponent<CharacterBuilder>();

                cb.SpriteCollection = collection;
                cb.Character = root.GetComponent<Character>() ?? root.GetComponentInChildren<Character>(true);
                cb.Body = data.Body ?? string.Empty;
                cb.Head = data.Head ?? string.Empty;
                cb.Ears = data.Ears ?? string.Empty;
                cb.Eyes = data.Eyes ?? string.Empty;
                cb.Mouth = data.Mouth ?? string.Empty;
                cb.Hair = data.Hair ?? string.Empty;
                cb.Armor = data.Armor ?? string.Empty;
                cb.Helmet = data.Helmet ?? string.Empty;
                cb.Weapon = data.Weapon ?? string.Empty;
                cb.WeaponSecondary = data.WeaponSecondary ?? string.Empty;
                cb.Firearm = data.Firearm ?? string.Empty;
                cb.Shield = data.Shield ?? string.Empty;
                cb.Cape = data.Cape ?? string.Empty;
                cb.Back = data.Back ?? string.Empty;
                cb.Mask = data.Mask ?? string.Empty;
                cb.Horns = data.Horns ?? string.Empty;
                cb.Arms = data.Arms ?? string.Empty;
                cb.Legs = data.Legs ?? string.Empty;
                cb.RebuildOnStart = data.RebuildOnStart;

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[PixelHeroCharacterBaker] 백업에서 CharacterBuilder 복원 완료: {prefabPath} <- {backupJsonPath}");
            return true;
        }

        private static string ResolveExistingBackupPath(string prefabPath, string outputName, string backupFolder)
        {
            if (string.IsNullOrEmpty(backupFolder))
                return string.Empty;

            if (!string.IsNullOrWhiteSpace(outputName))
            {
                string byOutput = CombineAssetPath(backupFolder, $"{outputName.Trim()}.json");
                if (File.Exists(byOutput))
                    return byOutput;
            }

            if (!string.IsNullOrEmpty(prefabPath))
            {
                string prefabName = Path.GetFileNameWithoutExtension(prefabPath);
                string byPrefab = CombineAssetPath(backupFolder, $"{prefabName}.json");
                if (File.Exists(byPrefab))
                    return byPrefab;
            }

            return string.Empty;
        }

        private static SpriteCollection ResolveSpriteCollection(string collectionGuid)
        {
            if (!string.IsNullOrEmpty(collectionGuid))
            {
                string path = AssetDatabase.GUIDToAssetPath(collectionGuid);
                if (!string.IsNullOrEmpty(path))
                {
                    var fromGuid = AssetDatabase.LoadAssetAtPath<SpriteCollection>(path);
                    if (fromGuid != null)
                        return fromGuid;
                }
            }

            var defaultCollection = AssetDatabase.LoadAssetAtPath<SpriteCollection>(DefaultSpriteCollectionPath)
                ?? AssetDatabase.LoadAssetAtPath<SpriteCollection>(LegacySpriteCollectionPath);
            if (defaultCollection != null)
                return defaultCollection;

            string[] guids = AssetDatabase.FindAssets("t:SpriteCollection");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                var found = AssetDatabase.LoadAssetAtPath<SpriteCollection>(p);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static byte[] RenderMergedPng(GameObject prefab, string prefabPath)
        {
            GameObject instance = null;
            try
            {
                instance = Object.Instantiate(prefab);
                instance.hideFlags = HideFlags.HideAndDontSave;

                var cb = instance.GetComponentInChildren<CharacterBuilder>(true);
                if (cb == null)
                    throw new InvalidOperationException($"CharacterBuilder missing on '{prefabPath}'.");

                cb.Rebuild(forceMerge: true);
                if (cb.Texture == null)
                    throw new InvalidOperationException($"CharacterBuilder.Texture is null after Rebuild on '{prefabPath}'.");

                return cb.Texture.EncodeToPNG();
            }
            finally
            {
                if (instance != null)
                {
                    var cb = instance.GetComponentInChildren<CharacterBuilder>(true);
                    if (cb != null && cb.Texture != null)
                        Object.DestroyImmediate(cb.Texture);

                    var sl = instance.GetComponentInChildren<SpriteLibrary>(true);
                    if (sl != null && sl.spriteLibraryAsset != null && !AssetDatabase.Contains(sl.spriteLibraryAsset))
                        Object.DestroyImmediate(sl.spriteLibraryAsset);

                    Object.DestroyImmediate(instance);
                }
            }
        }

        private static void ConfigureAndSliceTexture(
            string pngPath,
            Texture2D exampleTexture,
            TextureImporter exampleImporter,
            SpriteDataProviderFactories factory,
            SpriteRect[] exampleRects,
            BakeOptions options)
        {
            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);

            var importedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            if (importedTex == null)
                throw new InvalidOperationException($"Failed to import baked PNG at '{pngPath}'.");

            if (importedTex.width != exampleTexture.width || importedTex.height != exampleTexture.height)
            {
                throw new InvalidOperationException(
                    $"Texture dimensions mismatch at '{pngPath}': {importedTex.width}x{importedTex.height}, expected {exampleTexture.width}x{exampleTexture.height}.");
            }

            var targetImporter = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (targetImporter == null)
                throw new InvalidOperationException($"TextureImporter not found at '{pngPath}'.");

            var settings = new TextureImporterSettings();
            exampleImporter.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Multiple;
            settings.spritePixelsPerUnit = options.PixelsPerUnit;
            settings.filterMode = FilterMode.Point;
            settings.mipmapEnabled = options.MipmapEnabled;
            settings.readable = options.IsReadable;
            targetImporter.SetTextureSettings(settings);

            targetImporter.textureType = TextureImporterType.Sprite;
            targetImporter.spriteImportMode = SpriteImportMode.Multiple;
            targetImporter.spritePixelsPerUnit = options.PixelsPerUnit;
            targetImporter.filterMode = FilterMode.Point;
            targetImporter.mipmapEnabled = options.MipmapEnabled;
            targetImporter.isReadable = options.IsReadable;
            targetImporter.textureCompression = options.TextureCompression;
            targetImporter.maxTextureSize = 2048;

            var targetData = factory.GetSpriteEditorDataProviderFromObject(targetImporter);
            targetData.InitSpriteEditorDataProvider();
            targetData.SetSpriteRects(exampleRects);
            targetData.Apply();

            EditorUtility.SetDirty(targetImporter);
            targetImporter.SaveAndReimport();
        }

        private static void BuildSpriteLibraryAsset(string pngPath, string spriteLibPath)
        {
            var sprites = AssetDatabase.LoadAllAssetsAtPath(pngPath)
                .OfType<Sprite>()
                .ToList();

            if (sprites.Count == 0)
                throw new InvalidOperationException($"No sliced sprites found in '{pngPath}'.");

            var grouped = new Dictionary<string, List<SpriteLibraryLabel>>(StringComparer.Ordinal);
            foreach (var sprite in sprites)
            {
                int sep = sprite.name.IndexOf('_');
                if (sep <= 0 || sep >= sprite.name.Length - 1)
                    continue;

                string category = sprite.name.Substring(0, sep);
                string label = sprite.name.Substring(sep + 1);

                if (!grouped.TryGetValue(category, out var list))
                {
                    list = new List<SpriteLibraryLabel>();
                    grouped.Add(category, list);
                }

                list.Add(new SpriteLibraryLabel(label, sprite));
            }

            var categories = grouped
                .OrderBy(kvp => kvp.Key, StringComparer.Ordinal)
                .Select(kvp => new SpriteLibraryCategory(
                    kvp.Key,
                    kvp.Value.OrderBy(l => ParseLabelOrder(l.name)).ThenBy(l => l.name, StringComparer.Ordinal)))
                .ToList();

            if (categories.Count == 0)
                throw new InvalidOperationException($"No Category_Label sprites found in '{pngPath}'.");

            SpriteLibrarySourceAssetFactory.Create(spriteLibPath, categories);
            AssetDatabase.ImportAsset(spriteLibPath, ImportAssetOptions.ForceUpdate);
        }

        private static int ParseLabelOrder(string label)
        {
            return int.TryParse(label, out int num) ? num : int.MaxValue;
        }

        private static void UpdatePrefab(string prefabPath, SpriteLibraryAsset bakedLib, Sprite idle0, bool removeCharacterBuilder)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var spriteLibrary = root.GetComponentInChildren<SpriteLibrary>(true);
                if (spriteLibrary == null)
                    throw new InvalidOperationException($"SpriteLibrary missing on '{prefabPath}'.");

                spriteLibrary.spriteLibraryAsset = bakedLib;

                var bodyRenderer = spriteLibrary.GetComponent<SpriteRenderer>();
                if (bodyRenderer != null)
                    bodyRenderer.sprite = idle0;

                if (removeCharacterBuilder)
                {
                    var builders = root.GetComponentsInChildren<CharacterBuilder>(true);
                    for (int i = 0; i < builders.Length; i++)
                        Object.DestroyImmediate(builders[i], true);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static string CombineAssetPath(string folder, string fileName)
        {
            string cleanFolder = folder.TrimEnd('/', '\\').Replace('\\', '/');
            return $"{cleanFolder}/{fileName}";
        }

        private static void EnsureDirectory(string assetDir)
        {
            if (!Directory.Exists(assetDir))
                Directory.CreateDirectory(assetDir);
        }
    }
}
