using System;
using System.IO;
using Assets.PixelFantasy.PixelHeroes.Common.Scripts.CharacterScripts;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEngine;
using UnityEngine.U2D.Animation;

namespace SpartaGame.Editor
{
    /// <summary>
    /// CompanionData.json에 등록된 동료 프리팹의 Idle 0번 프레임 스프라이트를 추출해
    /// 투명 배경 정사각형 PNG 아이콘으로 저장하고 Sprite 임포트 및 Addressables 등록을 수행하는 에디터 도구.
    /// </summary>
    public static class CompanionIconExporter
    {
        private const string CompanionDataJsonPath = "Assets/AddressableResources/Data/Json/CompanionData.json";
        private const int PaddingPixels = 2;
        private const float PixelsPerUnit = 16f;

        /// <summary>
        /// CompanionData.json의 모든 동료 프리팹에서 Idle 0번 프레임 아이콘을 PNG로 추출함.
        /// </summary>
        [MenuItem("Tools/SpartaGame/Export Companion Idle Icons")]
        public static void ExportAllMenu()
        {
            int count = ExportAllFromCompanionData();
            Debug.Log($"[CompanionIconExporter] 동료 아이콘 {count}종 추출 및 Addressables 등록 완료.");
        }

        /// <summary>
        /// CompanionData.json을 읽어 각 동료 프리팹의 Idle 0번 프레임 아이콘을 생성하고 생성 개수를 반환함.
        /// </summary>
        public static int ExportAllFromCompanionData()
        {
            if (!File.Exists(CompanionDataJsonPath))
                throw new FileNotFoundException($"CompanionData.json not found at {CompanionDataJsonPath}");

            var rows = JArray.Parse(File.ReadAllText(CompanionDataJsonPath));
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var iconsGroup = settings != null ? (settings.FindGroup("Icons") ?? settings.CreateGroup("Icons", false, false, true, settings.DefaultGroup.Schemas)) : null;

            int exported = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] is not JObject row) continue;

                string prefabAddress = (string)row["PrefabAddress"];
                string iconAddress = (string)row["IconAddress"];
                if (string.IsNullOrEmpty(prefabAddress) || string.IsNullOrEmpty(iconAddress))
                    continue;

                if (!ExportSingleCompanionIcon(prefabAddress, iconAddress))
                    continue;

                if (settings != null && iconsGroup != null)
                {
                    string guid = AssetDatabase.AssetPathToGUID(iconAddress);
                    if (!string.IsNullOrEmpty(guid))
                    {
                        var entry = settings.CreateOrMoveEntry(guid, iconsGroup, false, false);
                        entry.address = iconAddress;
                    }
                }

                exported++;
            }

            if (settings != null)
                EditorUtility.SetDirty(settings);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return exported;
        }

        private static bool ExportSingleCompanionIcon(string prefabPath, string outputPngPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[CompanionIconExporter] Prefab not found: {prefabPath}");
                return false;
            }

            GameObject instance = null;
            Texture2D croppedTex = null;
            Texture2D readableTempTex = null;

            try
            {
                instance = UnityEngine.Object.Instantiate(prefab);
                instance.hideFlags = HideFlags.HideAndDontSave;

                var cb = instance.GetComponentInChildren<CharacterBuilder>(true);
                if (cb != null)
                    cb.Rebuild(forceMerge: true);

                var sl = cb != null && cb.Character != null && cb.Character.Body != null
                    ? cb.Character.Body.GetComponent<SpriteLibrary>()
                    : instance.GetComponentInChildren<SpriteLibrary>(true);

                Rect frameRect = new Rect(0, 832, 64, 64);
                Texture2D sourceTex = cb != null ? cb.Texture : null;

                Sprite idle0 = sl != null && sl.spriteLibraryAsset != null
                    ? sl.spriteLibraryAsset.GetSprite("Idle", "0")
                    : null;
                if (idle0 != null)
                {
                    frameRect = idle0.rect;
                    sourceTex = idle0.texture;
                }

                if (sourceTex == null)
                {
                    Debug.LogWarning($"[CompanionIconExporter] Idle_0 source texture is null on {prefabPath}");
                    return false;
                }

                int rx = Mathf.RoundToInt(frameRect.x);
                int ry = Mathf.RoundToInt(frameRect.y);
                int rw = Mathf.RoundToInt(frameRect.width);
                int rh = Mathf.RoundToInt(frameRect.height);

                Color[] srcPixels;
                if (sourceTex.isReadable)
                {
                    srcPixels = sourceTex.GetPixels(rx, ry, rw, rh);
                }
                else
                {
                    readableTempTex = LoadReadableCopy(sourceTex);
                    if (readableTempTex == null)
                    {
                        Debug.LogWarning($"[CompanionIconExporter] Source texture is not readable and could not be copied: {prefabPath}");
                        return false;
                    }
                    srcPixels = readableTempTex.GetPixels(rx, ry, rw, rh);
                }

                if (!TryFindOpaqueBounds(srcPixels, rw, rh, out int minX, out int minY, out int maxX, out int maxY))
                {
                    Debug.LogWarning($"[CompanionIconExporter] Idle_0 frame has no opaque pixels: {prefabPath}");
                    return false;
                }

                int contentW = maxX - minX + 1;
                int contentH = maxY - minY + 1;
                int side = Mathf.Max(contentW, contentH) + PaddingPixels * 2;

                croppedTex = new Texture2D(side, side, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point
                };

                var clearPixels = new Color[side * side];
                croppedTex.SetPixels(clearPixels);

                int offsetX = (side - contentW) / 2;
                int offsetY = (side - contentH) / 2;

                for (int y = 0; y < contentH; y++)
                {
                    for (int x = 0; x < contentW; x++)
                    {
                        Color c = srcPixels[(minY + y) * rw + (minX + x)];
                        croppedTex.SetPixel(offsetX + x, offsetY + y, c);
                    }
                }
                croppedTex.Apply();

                string dir = Path.GetDirectoryName(outputPngPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                File.WriteAllBytes(outputPngPath, croppedTex.EncodeToPNG());
            }
            finally
            {
                if (readableTempTex != null)
                    UnityEngine.Object.DestroyImmediate(readableTempTex);

                if (croppedTex != null)
                    UnityEngine.Object.DestroyImmediate(croppedTex);

                if (instance != null)
                {
                    var cb = instance.GetComponentInChildren<CharacterBuilder>(true);
                    if (cb != null && cb.Texture != null)
                        UnityEngine.Object.DestroyImmediate(cb.Texture);

                    var sl = instance.GetComponentInChildren<SpriteLibrary>(true);
                    if (sl != null && sl.spriteLibraryAsset != null && !AssetDatabase.Contains(sl.spriteLibraryAsset))
                        UnityEngine.Object.DestroyImmediate(sl.spriteLibraryAsset);

                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            ConfigureSpriteImporter(outputPngPath);
            return true;
        }

        private static Texture2D LoadReadableCopy(Texture2D source)
        {
            string assetPath = AssetDatabase.GetAssetPath(source);
            if (!string.IsNullOrEmpty(assetPath) && File.Exists(assetPath))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point
                };
                if (tex.LoadImage(File.ReadAllBytes(assetPath), markNonReadable: false))
                    return tex;
                UnityEngine.Object.DestroyImmediate(tex);
            }

            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var readable = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point
                };
                readable.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                readable.Apply();
                return readable;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static bool TryFindOpaqueBounds(
            Color[] pixels,
            int width,
            int height,
            out int minX,
            out int minY,
            out int maxX,
            out int maxY)
        {
            minX = width;
            minY = height;
            maxX = -1;
            maxY = -1;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * width + x].a <= 0.01f) continue;
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }

            return maxX >= minX && maxY >= minY;
        }

        private static void ConfigureSpriteImporter(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }
    }
}
