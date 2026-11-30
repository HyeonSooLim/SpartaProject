using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace SpartaGame.Editor
{
    /// <summary>
    /// Unity 상단 메뉴(Tools/PixelFX)에서 pixelfx 카탈로그 드롭다운 선택, 렌더링, 스프라이트 시트 프리팹 임포트를 실행하는 에디터 창.
    /// </summary>
    public sealed class PixelFxImporterWindow : EditorWindow
    {
        private string _effectId = "melee/sword-slash";
        private string _optsJson = "";
        private string _outputSubFolder = "Assets/AddressableResources/VFX/PixelFX";
        private string _targetPrefabPath = "Assets/AddressableResources/Prefabs/Effects/Slash_Basic.prefab";
        private float _pixelsPerUnit = 32f;
        private int _sortingOrder = 20;
        private bool _preserveVisualTransform = true;

        private string _existingPngPath = "";
        private string _existingJsonPath = "";

        private readonly List<string> _allEffectIds = new();
        private string[] _categories = { "All" };
        private string[] _filteredEffectIds = Array.Empty<string>();
        private string[] _effectPrefabs = Array.Empty<string>();
        private string[] _effectPrefabNames = Array.Empty<string>();

        private int _selectedCategoryIndex;
        private int _selectedEffectIndex;
        private int _selectedPrefabIndex;
        private string _searchQuery = "";

        [MenuItem("Tools/PixelFX/Render & Import Effect...")]
        public static void OpenRenderAndImportWindow()
        {
            var win = GetWindow<PixelFxImporterWindow>("PixelFX Importer");
            win.minSize = new Vector2(480f, 410f);
            win.Show();
        }

        [MenuItem("Tools/PixelFX/Import Existing Sheet (PNG+JSON)...")]
        public static void ImportSelectedOrBrowse()
        {
            string pngPath = "";
            if (Selection.activeObject != null)
            {
                string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
                if (selected.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    pngPath = selected;
            }

            if (string.IsNullOrEmpty(pngPath))
            {
                string picked = EditorUtility.OpenFilePanel("Select pixelfx Sprite Sheet PNG", "Assets/AddressableResources/VFX/PixelFX", "png");
                if (string.IsNullOrEmpty(picked)) return;
                pngPath = ToAssetRelativePath(picked);
            }

            if (string.IsNullOrEmpty(pngPath))
            {
                EditorUtility.DisplayDialog("PixelFX Importer", "프로젝트 Assets 폴더 안의 PNG를 선택해 주세요.", "확인");
                return;
            }

            string jsonPath = Path.ChangeExtension(pngPath, ".json").Replace('\\', '/');
            if (!File.Exists(jsonPath))
            {
                EditorUtility.DisplayDialog("PixelFX Importer", $"짝이 되는 JSON 파일을 찾을 수 없습니다:\n{jsonPath}", "확인");
                return;
            }

            string prefabName = Path.GetFileNameWithoutExtension(pngPath);
            string defaultPrefab = $"Assets/AddressableResources/Prefabs/Effects/{prefabName}.prefab";
            var prefab = PixelFxImporter.ImportSheetToPrefab(pngPath, jsonPath, defaultPrefab);
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[PixelFX] Imported {pngPath} -> {defaultPrefab}");
        }

        private void OnEnable() => RefreshEffectCatalog();

        /// <summary>
        /// Tools/pixelfx/src/fx 및 Assets/AddressableResources/Prefabs/Effects를 스캔해 드롭다운 목록을 갱신함.
        /// </summary>
        private void RefreshEffectCatalog()
        {
            _allEffectIds.Clear();
            var categoryList = new List<string> { "All" };

            string repoRoot = Directory.GetParent(Application.dataPath)!.FullName;
            string fxRoot = Path.Combine(repoRoot, "Tools", "pixelfx", "src", "fx");
            if (Directory.Exists(fxRoot))
            {
                string[] dirs = Directory.GetDirectories(fxRoot);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);

                for (int d = 0; d < dirs.Length; d++)
                {
                    string cat = Path.GetFileName(dirs[d]);
                    if (string.IsNullOrEmpty(cat) || cat.StartsWith("_", StringComparison.Ordinal))
                        continue;

                    string[] files = Directory.GetFiles(dirs[d], "*.js");
                    Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                    bool addedCategory = false;
                    for (int f = 0; f < files.Length; f++)
                    {
                        string fileName = Path.GetFileName(files[f]);
                        if (string.IsNullOrEmpty(fileName) || fileName.StartsWith("_", StringComparison.Ordinal))
                            continue;

                        if (!addedCategory)
                        {
                            categoryList.Add(cat);
                            addedCategory = true;
                        }

                        string shortId = Path.GetFileNameWithoutExtension(fileName);
                        _allEffectIds.Add($"{cat}/{shortId}");
                    }
                }
            }

            _categories = categoryList.ToArray();
            _selectedCategoryIndex = Mathf.Clamp(_selectedCategoryIndex, 0, _categories.Length - 1);
            RebuildFilteredEffects();

            var prefabPaths = new List<string>();
            var prefabNames = new List<string>();
            string effectsDir = Path.Combine(Application.dataPath, "AddressableResources", "Prefabs", "Effects");
            if (Directory.Exists(effectsDir))
            {
                string[] prefabs = Directory.GetFiles(effectsDir, "*.prefab");
                Array.Sort(prefabs, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < prefabs.Length; i++)
                {
                    string rel = ToAssetRelativePath(prefabs[i]);
                    if (string.IsNullOrEmpty(rel)) continue;
                    prefabPaths.Add(rel);
                    prefabNames.Add(Path.GetFileName(rel));
                }
            }

            _effectPrefabs = prefabPaths.ToArray();
            _effectPrefabNames = prefabNames.ToArray();
            _selectedPrefabIndex = Mathf.Max(0, Array.IndexOf(_effectPrefabs, _targetPrefabPath));
        }

        /// <summary>
        /// 선택한 카테고리와 검색어에 맞춰 Effect ID 드롭다운 목록을 필터링함.
        /// </summary>
        private void RebuildFilteredEffects()
        {
            string selectedCat = (_selectedCategoryIndex > 0 && _selectedCategoryIndex < _categories.Length)
                ? _categories[_selectedCategoryIndex] + "/"
                : null;
            string query = _searchQuery != null ? _searchQuery.Trim() : string.Empty;

            var filtered = new List<string>();
            for (int i = 0; i < _allEffectIds.Count; i++)
            {
                string id = _allEffectIds[i];
                if (selectedCat != null && !id.StartsWith(selectedCat, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (query.Length > 0 && id.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                filtered.Add(id);
            }

            _filteredEffectIds = filtered.ToArray();
            int idx = Array.IndexOf(_filteredEffectIds, _effectId);
            if (idx >= 0)
            {
                _selectedEffectIndex = idx;
            }
            else if (_filteredEffectIds.Length > 0)
            {
                _selectedEffectIndex = 0;
            }
            else
            {
                _selectedEffectIndex = -1;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("1. pixelfx 렌더링 → Unity 프리팹 자동 생성", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                int nextCat = EditorGUILayout.Popup("카테고리", _selectedCategoryIndex, _categories);
                if (nextCat != _selectedCategoryIndex)
                {
                    _selectedCategoryIndex = nextCat;
                    RebuildFilteredEffects();
                }

                if (GUILayout.Button("새로고침", GUILayout.Width(72f)))
                    RefreshEffectCatalog();
            }

            string nextQuery = EditorGUILayout.TextField("검색 필터", _searchQuery);
            if (!string.Equals(nextQuery, _searchQuery, StringComparison.Ordinal))
            {
                _searchQuery = nextQuery;
                RebuildFilteredEffects();
            }

            if (_filteredEffectIds.Length > 0)
            {
                int safeIdx = Mathf.Clamp(_selectedEffectIndex, 0, _filteredEffectIds.Length - 1);
                int nextEffectIdx = EditorGUILayout.Popup($"Effect ID 선택 ({_filteredEffectIds.Length}개)", safeIdx, _filteredEffectIds);
                if (nextEffectIdx != _selectedEffectIndex || (_selectedEffectIndex == -1 && _filteredEffectIds.Length > 0))
                {
                    _selectedEffectIndex = nextEffectIdx;
                    _effectId = _filteredEffectIds[nextEffectIdx];
                    GUI.FocusControl(null);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("조건에 일치하는 pixelfx 이펙트가 없습니다.", MessageType.Info);
            }

            _effectId = EditorGUILayout.TextField("Effect ID (직접 입력/확인)", _effectId);
            _optsJson = EditorGUILayout.TextField("Options JSON (선택)", _optsJson);
            _outputSubFolder = EditorGUILayout.TextField("Sheet 저장 폴더", _outputSubFolder);

            if (_effectPrefabs.Length > 0)
            {
                int safePrefabIdx = Mathf.Clamp(_selectedPrefabIndex, 0, _effectPrefabs.Length - 1);
                int nextPrefabIdx = EditorGUILayout.Popup("기존 Prefab 빠른 선택", safePrefabIdx, _effectPrefabNames);
                if (nextPrefabIdx != _selectedPrefabIndex)
                {
                    _selectedPrefabIndex = nextPrefabIdx;
                    _targetPrefabPath = _effectPrefabs[nextPrefabIdx];
                    GUI.FocusControl(null);
                }
            }

            _targetPrefabPath = EditorGUILayout.TextField("대상 Prefab 경로", _targetPrefabPath);
            _pixelsPerUnit = EditorGUILayout.FloatField("Pixels Per Unit", _pixelsPerUnit);
            _sortingOrder = EditorGUILayout.IntField("Sorting Order", _sortingOrder);
            _preserveVisualTransform = EditorGUILayout.Toggle("재임포트 시 Visual 위치·크기 유지", _preserveVisualTransform);

            EditorGUILayout.Space(6f);
            if (GUILayout.Button("Render PNG+JSON & Import to Prefab", GUILayout.Height(30f)))
                RunRenderAndImport();

            EditorGUILayout.Space(14f);
            EditorGUILayout.LabelField("2. 기존 PNG + JSON 수동 임포트", EditorStyles.boldLabel);
            _existingPngPath = EditorGUILayout.TextField("PNG Asset 경로", _existingPngPath);
            _existingJsonPath = EditorGUILayout.TextField("JSON Asset 경로", _existingJsonPath);

            if (GUILayout.Button("Import Existing Sheet to Target Prefab", GUILayout.Height(26f)))
            {
                var prefab = PixelFxImporter.ImportSheetToPrefab(_existingPngPath, _existingJsonPath, _targetPrefabPath, _pixelsPerUnit, _sortingOrder, _preserveVisualTransform);
                EditorGUIUtility.PingObject(prefab);
                Debug.Log($"[PixelFX] Imported {_existingPngPath} -> {_targetPrefabPath}");
            }
        }

        private void RunRenderAndImport()
        {
            string repoRoot = Directory.GetParent(Application.dataPath)!.FullName;
            string scriptPath = Path.Combine(repoRoot, "Tools", "pixelfx-render.ps1");
            if (!File.Exists(scriptPath))
            {
                EditorUtility.DisplayDialog("PixelFX", $"렌더 스크립트를 찾을 수 없습니다:\n{scriptPath}", "확인");
                return;
            }

            string argStr = $"-ExecutionPolicy Bypass -File \"{scriptPath}\" -Effect \"{_effectId}\" -OutDir \"{_outputSubFolder}\"";
            if (!string.IsNullOrWhiteSpace(_optsJson))
            {
                string escaped = _optsJson.Replace("\"", "\\\"");
                argStr += $" -OptsJson \"{escaped}\"";
            }

            var psi = new ProcessStartInfo("powershell", argStr)
            {
                WorkingDirectory = repoRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            string stdout = proc!.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();

            if (proc.ExitCode != 0)
            {
                Debug.LogError($"[PixelFX] Render failed:\n{stderr}\n{stdout}");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string[] parts = _effectId.Trim().Split('/');
            string shortName = parts.Length >= 2 ? parts[^1] : _effectId.Trim();
            string relFolder = _outputSubFolder.Replace('\\', '/').TrimEnd('/');
            string effectFolder = _effectId.Replace('\\', '/').Trim('/');
            string pngAsset = $"{relFolder}/{effectFolder}/{shortName}.png";
            string jsonAsset = $"{relFolder}/{effectFolder}/{shortName}.json";

            var prefab = PixelFxImporter.ImportSheetToPrefab(pngAsset, jsonAsset, _targetPrefabPath, _pixelsPerUnit, _sortingOrder, _preserveVisualTransform);
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[PixelFX] Rendered & imported {_effectId} -> {_targetPrefabPath}");
        }

        private static string ToAssetRelativePath(string fullPath)
        {
            string normFull = fullPath.Replace('\\', '/');
            string normData = Application.dataPath.Replace('\\', '/');
            if (!normFull.StartsWith(normData, StringComparison.OrdinalIgnoreCase))
                return string.Empty;
            return "Assets" + normFull.Substring(normData.Length);
        }
    }
}
