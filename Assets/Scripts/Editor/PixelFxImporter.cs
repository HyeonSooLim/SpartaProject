using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using SpartaGame.Combat;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SpartaGame.Editor
{
    /// <summary>
    /// pixelfx가 생성한 PNG 스프라이트 시트와 Aseprite 호환 JSON을 읽어
    /// Unity Texture2D 슬라이싱 및 이펙트 프리팹(SpriteSheetEffectPlayer + AttackEffectActor)을 자동 구성하는 임포터.
    /// </summary>
    public static class PixelFxImporter
    {
        private sealed class ParsedSheetMeta
        {
            public readonly List<string> FrameNames = new();
            public readonly List<RectInt> FrameRects = new();
            public readonly List<float> FrameDurations = new();
            public float Fps = 24f;
            public bool Loop;
            public Vector2 NormalizedPivot = new(0.5f, 0.5f);
        }

        /// <summary>
        /// PNG와 JSON 에셋을 기반으로 텍스처를 Point/Uncompressed 다중 스프라이트로 슬라이싱하고 프리팹을 생성·갱신함.
        /// </summary>
        public static GameObject ImportSheetToPrefab(
            string pngAssetPath,
            string jsonAssetPath,
            string targetPrefabPath,
            float pixelsPerUnit = 32f,
            int sortingOrder = 20,
            bool preserveVisualTransform = true)
        {
            if (string.IsNullOrEmpty(pngAssetPath) || !File.Exists(pngAssetPath))
                throw new FileNotFoundException($"PNG file not found: {pngAssetPath}");
            if (string.IsNullOrEmpty(jsonAssetPath) || !File.Exists(jsonAssetPath))
                throw new FileNotFoundException($"JSON file not found: {jsonAssetPath}");

            AssetDatabase.ImportAsset(pngAssetPath, ImportAssetOptions.ForceSynchronousImport);

            var meta = ParseJson(File.ReadAllText(jsonAssetPath));
            if (meta.FrameRects.Count == 0)
                throw new InvalidOperationException($"No frames found in pixelfx JSON: {jsonAssetPath}");

            SliceTexture(pngAssetPath, meta, pixelsPerUnit);
            Sprite[] orderedSprites = LoadOrderedSprites(pngAssetPath, meta.FrameNames);

            return CreateOrUpdatePrefab(targetPrefabPath, orderedSprites, meta, sortingOrder, preserveVisualTransform);
        }

        private static ParsedSheetMeta ParseJson(string jsonText)
        {
            var result = new ParsedSheetMeta();
            var root = JObject.Parse(jsonText);

            var metaObj = root["meta"] as JObject;
            var pixelfxObj = metaObj?["pixelfx"] as JObject;
            if (pixelfxObj != null)
            {
                result.Fps = pixelfxObj["fps"]?.Value<float>() ?? 24f;
                result.Loop = pixelfxObj["loop"]?.Value<bool>() ?? false;

                var frameSize = pixelfxObj["frameSize"] as JArray;
                var pivotArr = pixelfxObj["pivot"] as JArray;
                if (frameSize != null && frameSize.Count >= 2 && pivotArr != null && pivotArr.Count >= 2)
                {
                    float fw = Mathf.Max(1f, frameSize[0].Value<float>());
                    float fh = Mathf.Max(1f, frameSize[1].Value<float>());
                    float px = pivotArr[0].Value<float>();
                    float py = pivotArr[1].Value<float>();
                    result.NormalizedPivot = new Vector2(
                        Mathf.Clamp01(px / fw),
                        Mathf.Clamp01(1f - py / fh));
                }
            }

            var framesToken = root["frames"];
            if (framesToken is JArray framesArr)
            {
                for (int i = 0; i < framesArr.Count; i++)
                {
                    if (framesArr[i] is not JObject item) continue;
                    string name = item["filename"]?.Value<string>() ?? $"frame_{i}";
                    AddFrameEntry(result, name, item);
                }
            }
            else if (framesToken is JObject framesObj)
            {
                foreach (var prop in framesObj.Properties())
                {
                    if (prop.Value is not JObject item) continue;
                    AddFrameEntry(result, prop.Name, item);
                }
            }

            return result;
        }

        private static void AddFrameEntry(ParsedSheetMeta meta, string name, JObject item)
        {
            var f = item["frame"] as JObject;
            if (f == null) return;

            int x = f["x"]?.Value<int>() ?? 0;
            int y = f["y"]?.Value<int>() ?? 0;
            int w = f["w"]?.Value<int>() ?? 0;
            int h = f["h"]?.Value<int>() ?? 0;
            float durationMs = item["duration"]?.Value<float>() ?? (1000f / Mathf.Max(1f, meta.Fps));

            meta.FrameNames.Add(name);
            meta.FrameRects.Add(new RectInt(x, y, w, h));
            meta.FrameDurations.Add(Mathf.Max(0.01f, durationMs / 1000f));
        }

        private static void SliceTexture(string pngAssetPath, ParsedSheetMeta meta, float pixelsPerUnit)
        {
            var importer = AssetImporter.GetAtPath(pngAssetPath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException($"TextureImporter not found for: {pngAssetPath}");

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = Mathf.Max(1f, pixelsPerUnit);
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngAssetPath);
            int texHeight = tex != null ? tex.height : 0;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            var spriteRects = new List<SpriteRect>(meta.FrameRects.Count);
            for (int i = 0; i < meta.FrameRects.Count; i++)
            {
                RectInt r = meta.FrameRects[i];
                float unityY = texHeight > 0 ? texHeight - r.y - r.height : r.y;

                spriteRects.Add(new SpriteRect
                {
                    name = meta.FrameNames[i],
                    spriteID = GUID.Generate(),
                    rect = new Rect(r.x, unityY, r.width, r.height),
                    alignment = SpriteAlignment.Custom,
                    pivot = meta.NormalizedPivot,
                    border = Vector4.zero
                });
            }

            dataProvider.SetSpriteRects(spriteRects.ToArray());

            var nameIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameIdProvider != null)
            {
                var pairs = new List<SpriteNameFileIdPair>(spriteRects.Count);
                for (int i = 0; i < spriteRects.Count; i++)
                    pairs.Add(new SpriteNameFileIdPair(spriteRects[i].name, spriteRects[i].spriteID));
                nameIdProvider.SetNameFileIdPairs(pairs);
            }

            dataProvider.Apply();
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadOrderedSprites(string pngAssetPath, List<string> orderedNames)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(pngAssetPath);
            var byName = new Dictionary<string, Sprite>(orderedNames.Count);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite s)
                    byName[s.name] = s;
            }

            var ordered = new List<Sprite>(orderedNames.Count);
            for (int i = 0; i < orderedNames.Count; i++)
            {
                if (byName.TryGetValue(orderedNames[i], out var sprite))
                    ordered.Add(sprite);
            }
            return ordered.ToArray();
        }

        private static GameObject CreateOrUpdatePrefab(
            string targetPrefabPath,
            Sprite[] frames,
            ParsedSheetMeta meta,
            int sortingOrder,
            bool preserveVisualTransform)
        {
            string dir = Path.GetDirectoryName(targetPrefabPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            bool exists = File.Exists(targetPrefabPath);
            GameObject root = exists
                ? PrefabUtility.LoadPrefabContents(targetPrefabPath)
                : new GameObject(Path.GetFileNameWithoutExtension(targetPrefabPath));

            try
            {
                var effectActor = root.GetComponent<AttackEffectActor>();
                if (effectActor == null)
                    effectActor = root.AddComponent<AttackEffectActor>();

                var player = root.GetComponent<SpriteSheetEffectPlayer>();
                if (player == null)
                    player = root.AddComponent<SpriteSheetEffectPlayer>();

                Transform visualTf = root.transform.Find("Visual");
                bool createdVisual = visualTf == null;
                if (createdVisual)
                {
                    var visualGo = new GameObject("Visual");
                    visualGo.transform.SetParent(root.transform, false);
                    visualTf = visualGo.transform;
                }

                if (createdVisual || !preserveVisualTransform)
                {
                    visualTf.localPosition = Vector3.zero;
                    visualTf.localRotation = Quaternion.identity;
                    visualTf.localScale = Vector3.one;
                }

                var sr = visualTf.GetComponent<SpriteRenderer>();
                if (sr == null)
                    sr = visualTf.gameObject.AddComponent<SpriteRenderer>();

                sr.sprite = frames.Length > 0 ? frames[0] : null;
                sr.color = Color.white;
                sr.sortingOrder = sortingOrder;

                player.Configure(sr, frames, meta.FrameDurations.ToArray(), meta.Loop, meta.Fps);

                var actorSo = new SerializedObject(effectActor);
                var playerProp = actorSo.FindProperty("spriteSheetPlayer");
                if (playerProp != null)
                {
                    playerProp.objectReferenceValue = player;
                    actorSo.ApplyModifiedPropertiesWithoutUndo();
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, targetPrefabPath);
                AssetDatabase.SaveAssets();
                return saved;
            }
            finally
            {
                if (exists)
                    PrefabUtility.UnloadPrefabContents(root);
                else
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
