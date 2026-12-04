using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SpartaGame.Editor
{
    /// <summary>
    /// 프리팹 1개·여러 개 또는 폴더 통째로 드래그 앤 드롭하여
    /// PixelHeroes 캐릭터를 SpriteLibrary로 베이크하고, 파츠 조합 백업/복원을 관리하는 에디터 창.
    /// </summary>
    public sealed class PixelHeroCharacterBakerWindow : EditorWindow
    {
        private readonly BakeOptions _options = new();
        private readonly List<BakeTargetEntry> _entries = new();

        private bool _onlyCharacterBuilderInFolders = true;
        private Vector2 _scrollPos;
        private string _lastResultMessage = string.Empty;
        private MessageType _lastResultType = MessageType.Info;

        private GUIStyle _dropZoneStyle;
        private GUIStyle _statusReadyStyle;
        private GUIStyle _statusBackupStyle;
        private GUIStyle _statusBakedStyle;
        private GUIStyle _statusUnsupportedStyle;

        private Action _pendingAction;

        [MenuItem("Tools/Sparta/PixelHero Character Baker...")]
        public static void OpenWindow()
        {
            var win = GetWindow<PixelHeroCharacterBakerWindow>("PixelHero Baker");
            win.minSize = new Vector2(680f, 520f);
            win.Show();
        }

        private void OnGUI()
        {
            EnsureStyles();
            _pendingAction = null;

            DrawOptionsSection();
            EditorGUILayout.Space(6f);
            DrawInputSection();
            EditorGUILayout.Space(6f);
            DrawTargetListSection();
            EditorGUILayout.Space(6f);
            DrawActionFooter();

            if (_pendingAction != null)
            {
                var action = _pendingAction;
                _pendingAction = null;
                action();
                Repaint();
            }
        }

        private void EnsureStyles()
        {
            if (_dropZoneStyle == null)
            {
                _dropZoneStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    wordWrap = true
                };
            }

            if (_statusReadyStyle == null)
                _statusReadyStyle = CreateStatusStyle(new Color(0.25f, 0.85f, 0.45f));
            if (_statusBackupStyle == null)
                _statusBackupStyle = CreateStatusStyle(new Color(0.35f, 0.75f, 1.0f));
            if (_statusBakedStyle == null)
                _statusBakedStyle = CreateStatusStyle(new Color(0.75f, 0.75f, 0.75f));
            if (_statusUnsupportedStyle == null)
                _statusUnsupportedStyle = CreateStatusStyle(new Color(0.95f, 0.45f, 0.35f));
        }

        private static GUIStyle CreateStatusStyle(Color color)
        {
            return new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                normal = { textColor = color }
            };
        }

        private void DrawOptionsSection()
        {
            EditorGUILayout.LabelField("Output & Bake Options", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawFolderField("SpriteLibrary Folder", ref _options.SpriteLibraryFolder, "Select SpriteLibrary Output Folder");
                DrawFolderField("Textures Folder", ref _options.TexturesFolder, "Select Baked Textures Output Folder");

                EditorGUI.BeginChangeCheck();
                DrawFolderField("Backup Preset Folder", ref _options.BackupFolder, "Select Backup Preset JSON Folder");
                if (EditorGUI.EndChangeCheck())
                    _pendingAction = RefreshAllEntries;

                EditorGUILayout.Space(2f);
                _options.BackupPresets = EditorGUILayout.ToggleLeft("Backup Parts Preset (JSON) Before Bake", _options.BackupPresets);
                _options.RemoveCharacterBuilder = EditorGUILayout.ToggleLeft("Remove CharacterBuilder After Bake (Recommended)", _options.RemoveCharacterBuilder);

                if (!_options.RemoveCharacterBuilder)
                {
                    EditorGUILayout.HelpBox(
                        "CharacterBuilder를 제거하지 않으면 프리팹에 SpriteCollection 참조가 남아 Addressables 중복 의존성이 다시 발생합니다.",
                        MessageType.Warning);
                }

                EditorGUILayout.Space(2f);
                _options.TextureCompression = (TextureImporterCompression)EditorGUILayout.EnumPopup("Texture Compression", _options.TextureCompression);
                using (new EditorGUILayout.HorizontalScope())
                {
                    _options.IsReadable = EditorGUILayout.Toggle("Read/Write Enabled", _options.IsReadable);
                    _options.MipmapEnabled = EditorGUILayout.Toggle("Generate Mip Maps", _options.MipmapEnabled);
                }
            }
        }

        private void DrawFolderField(string label, ref string folderPath, string dialogTitle)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                folderPath = EditorGUILayout.TextField(label, folderPath);
                if (GUILayout.Button("...", GUILayout.Width(30f)))
                {
                    string current = Directory.Exists(folderPath) ? folderPath : "Assets";
                    string picked = EditorUtility.OpenFolderPanel(dialogTitle, current, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        string relative = ToAssetRelativePath(picked);
                        if (!string.IsNullOrEmpty(relative))
                        {
                            folderPath = relative;
                            GUI.FocusControl(null);
                            if (label == "Backup Preset Folder")
                                _pendingAction = RefreshAllEntries;
                        }
                        else
                        {
                            _lastResultMessage = "프로젝트 Assets 폴더 내부 경로만 지정할 수 있습니다.";
                            _lastResultType = MessageType.Warning;
                        }
                    }
                }
            }
        }

        private void DrawInputSection()
        {
            EditorGUILayout.LabelField("Add Targets (Prefab / Multi-Selection / Folder)", EditorStyles.boldLabel);

            Rect dropRect = GUILayoutUtility.GetRect(0f, 52f, GUILayout.ExpandWidth(true));
            GUI.Box(
                dropRect,
                "프리팹(1개 또는 여러 개), 폴더, 씬 캐릭터 오브젝트를 여기에 드래그 앤 드롭하세요",
                _dropZoneStyle);

            HandleDragAndDrop(dropRect);

            using (new EditorGUILayout.HorizontalScope())
            {
                _onlyCharacterBuilderInFolders = EditorGUILayout.ToggleLeft(
                    "Only Add CharacterBuilder When Dropping Folder",
                    _onlyCharacterBuilderInFolders,
                    GUILayout.Width(310f));

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Add From Selection", GUILayout.Height(22f)))
                {
                    var selected = Selection.objects;
                    _pendingAction = () => AddObjects(selected, onlyWithBuilderForFolders: _onlyCharacterBuilderInFolders);
                }

                if (GUILayout.Button("Add Folder...", GUILayout.Height(22f)))
                {
                    _pendingAction = PickAndAddFolder;
                }

                if (GUILayout.Button("Refresh", GUILayout.Height(22f)))
                {
                    _pendingAction = RefreshAllEntries;
                }

                if (GUILayout.Button("Clear", GUILayout.Height(22f)))
                {
                    _pendingAction = () =>
                    {
                        _entries.Clear();
                        _lastResultMessage = string.Empty;
                    };
                }
            }
        }

        private void HandleDragAndDrop(Rect dropRect)
        {
            Event evt = Event.current;
            if (!dropRect.Contains(evt.mousePosition))
                return;

            if (evt.type == EventType.DragUpdated)
            {
                bool hasValid = HasCollectablePrefabObjects(DragAndDrop.objectReferences);
                DragAndDrop.visualMode = hasValid ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                evt.Use();
            }
            else if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                var dropped = DragAndDrop.objectReferences;
                if (dropped != null && dropped.Length > 0)
                {
                    var snapshot = (Object[])dropped.Clone();
                    _pendingAction = () => AddObjects(snapshot, onlyWithBuilderForFolders: _onlyCharacterBuilderInFolders);
                }
                evt.Use();
            }
        }

        private void DrawTargetListSection()
        {
            CountStatuses(out int readyCount, out int backupCount, out int bakedCount, out int unsupportedCount);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Targets ({_entries.Count})", EditorStyles.boldLabel, GUILayout.Width(85f));
                EditorGUILayout.LabelField(
                    $"Ready: {readyCount}  |  Backup: {backupCount}  |  Baked: {bakedCount}  |  Other: {unsupportedCount}",
                    EditorStyles.miniLabel,
                    GUILayout.ExpandWidth(true));

                if (GUILayout.Button("Select Ready", EditorStyles.miniButton, GUILayout.Width(86f)))
                    _pendingAction = () => SetSelectionByFilter(e => e.Status == PrefabBakeStatus.ReadyToBake);

                if (GUILayout.Button("Select All", EditorStyles.miniButton, GUILayout.Width(72f)))
                    _pendingAction = () => SetSelectionByFilter(_ => true);

                if (GUILayout.Button("Deselect All", EditorStyles.miniButton, GUILayout.Width(82f)))
                    _pendingAction = () => SetSelectionByFilter(_ => false);
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Use", EditorStyles.miniBoldLabel, GUILayout.Width(30f));
                GUILayout.Label("Prefab", EditorStyles.miniBoldLabel, GUILayout.Width(200f));
                GUILayout.Label("Output Name", EditorStyles.miniBoldLabel, GUILayout.MinWidth(130f), GUILayout.ExpandWidth(true));
                GUILayout.Label("Status", EditorStyles.miniBoldLabel, GUILayout.Width(105f));
                GUILayout.Label("Backup", EditorStyles.miniBoldLabel, GUILayout.Width(60f));
                GUILayout.Space(24f);
            }

            using (var scroll = new EditorGUILayout.ScrollViewScope(_scrollPos, EditorStyles.helpBox))
            {
                _scrollPos = scroll.scrollPosition;

                if (_entries.Count == 0)
                {
                    EditorGUILayout.LabelField("목록이 비어 있습니다. 프리팹이나 폴더를 드래그해 추가하세요.", EditorStyles.centeredGreyMiniLabel);
                }
                else
                {
                    for (int i = 0; i < _entries.Count; i++)
                    {
                        DrawTargetRow(i, _entries[i]);
                    }
                }
            }
        }

        private void DrawTargetRow(int index, BakeTargetEntry entry)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                entry.Selected = EditorGUILayout.Toggle(entry.Selected, GUILayout.Width(26f));

                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(entry.Prefab, typeof(GameObject), false, GUILayout.Width(200f));
                }

                EditorGUI.BeginChangeCheck();
                string newName = EditorGUILayout.TextField(entry.OutputName, GUILayout.MinWidth(130f));
                if (EditorGUI.EndChangeCheck())
                {
                    entry.OutputName = newName;
                    _pendingAction = () => RefreshSingleEntry(entry);
                }

                DrawStatusBadge(entry.Status);

                bool hasBackup = !string.IsNullOrEmpty(entry.BackupPresetPath);
                using (new EditorGUI.DisabledScope(!hasBackup))
                {
                    if (GUILayout.Button("Restore", EditorStyles.miniButton, GUILayout.Width(60f)))
                    {
                        var targetEntry = entry;
                        _pendingAction = () => RestoreSingleEntry(targetEntry);
                    }
                }

                if (GUILayout.Button("X", EditorStyles.miniButton, GUILayout.Width(24f)))
                {
                    int removeIdx = index;
                    _pendingAction = () =>
                    {
                        if (removeIdx >= 0 && removeIdx < _entries.Count)
                            _entries.RemoveAt(removeIdx);
                    };
                }
            }
        }

        private void DrawStatusBadge(PrefabBakeStatus status)
        {
            string text;
            GUIStyle style;
            switch (status)
            {
                case PrefabBakeStatus.ReadyToBake:
                    text = "Ready";
                    style = _statusReadyStyle;
                    break;
                case PrefabBakeStatus.AlreadyBakedWithBackup:
                    text = "Baked + Backup";
                    style = _statusBackupStyle;
                    break;
                case PrefabBakeStatus.AlreadyBaked:
                    text = "Baked";
                    style = _statusBakedStyle;
                    break;
                default:
                    text = "Unsupported";
                    style = _statusUnsupportedStyle;
                    break;
            }

            GUILayout.Label(text, style, GUILayout.Width(105f));
        }

        private void DrawActionFooter()
        {
            int selectedReady = 0;
            int selectedRestorable = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (!entry.Selected) continue;
                if (entry.Status == PrefabBakeStatus.ReadyToBake)
                    selectedReady++;
                else if (entry.Status == PrefabBakeStatus.AlreadyBakedWithBackup && !string.IsNullOrEmpty(entry.BackupPresetPath))
                    selectedRestorable++;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(selectedReady == 0))
                {
                    if (GUILayout.Button($"Bake Selected ({selectedReady})", GUILayout.Height(30f)))
                        _pendingAction = RunBakeSelected;
                }

                using (new EditorGUI.DisabledScope(selectedRestorable == 0))
                {
                    if (GUILayout.Button($"Restore Selected Backups ({selectedRestorable})", GUILayout.Height(30f), GUILayout.Width(220f)))
                        _pendingAction = RunRestoreSelected;
                }
            }

            if (!string.IsNullOrEmpty(_lastResultMessage))
            {
                EditorGUILayout.Space(4f);
                EditorGUILayout.HelpBox(_lastResultMessage, _lastResultType);
            }
        }

        private void AddObjects(IEnumerable<Object> objects, bool onlyWithBuilderForFolders)
        {
            List<string> paths = PixelHeroCharacterBaker.CollectPrefabPaths(objects, onlyWithBuilderForFolders);
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _entries.Count; i++)
            {
                if (!string.IsNullOrEmpty(_entries[i].PrefabPath))
                    existing.Add(_entries[i].PrefabPath);
            }

            int added = 0;
            for (int i = 0; i < paths.Count; i++)
            {
                string path = paths[i];
                if (!existing.Add(path))
                    continue;

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                string outputName = PixelHeroCharacterBaker.InferDefaultOutputName(path);
                var status = PixelHeroCharacterBaker.EvaluateStatus(path, outputName, _options.BackupFolder, out string backupPath);

                _entries.Add(new BakeTargetEntry
                {
                    Prefab = prefab,
                    PrefabPath = path,
                    OutputName = outputName,
                    Selected = status == PrefabBakeStatus.ReadyToBake,
                    Status = status,
                    BackupPresetPath = backupPath
                });
                added++;
            }

            _lastResultMessage = added > 0
                ? $"프리팹 {added}개를 목록에 추가했습니다."
                : "새로 추가된 프리팹이 없습니다. (중복이거나 대상 폴더에 CharacterBuilder 프리팹이 없음)";
            _lastResultType = MessageType.Info;
        }

        private void PickAndAddFolder()
        {
            string picked = EditorUtility.OpenFolderPanel("Select Prefabs Folder", "Assets", string.Empty);
            if (string.IsNullOrEmpty(picked))
                return;

            string relative = ToAssetRelativePath(picked);
            if (string.IsNullOrEmpty(relative))
            {
                _lastResultMessage = "프로젝트 Assets 폴더 내부의 폴더만 선택할 수 있습니다.";
                _lastResultType = MessageType.Warning;
                return;
            }

            var folderAsset = AssetDatabase.LoadAssetAtPath<Object>(relative);
            if (folderAsset != null)
                AddObjects(new[] { folderAsset }, onlyWithBuilderForFolders: _onlyCharacterBuilderInFolders);
        }

        private void RefreshAllEntries()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var entry = _entries[i];
                entry.Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.PrefabPath);
                if (entry.Prefab == null)
                {
                    _entries.RemoveAt(i);
                    continue;
                }

                RefreshSingleEntry(entry);
            }
        }

        private void RefreshSingleEntry(BakeTargetEntry entry)
        {
            entry.Status = PixelHeroCharacterBaker.EvaluateStatus(
                entry.PrefabPath,
                entry.OutputName,
                _options.BackupFolder,
                out string backupPath);
            entry.BackupPresetPath = backupPath;
        }

        private void SetSelectionByFilter(Func<BakeTargetEntry, bool> predicate)
        {
            for (int i = 0; i < _entries.Count; i++)
                _entries[i].Selected = predicate(_entries[i]);
        }

        private void RunBakeSelected()
        {
            BakeSummary summary = PixelHeroCharacterBaker.BakeTargets(_entries, _options);
            RefreshAllEntries();

            if (summary.FailedCount > 0)
            {
                _lastResultType = MessageType.Error;
                _lastResultMessage =
                    $"베이크 완료: 성공 {summary.BakedCount}건 (백업 {summary.BackupCount}건), 스킵 {summary.SkippedCount}건, 실패 {summary.FailedCount}건.\n"
                    + string.Join("\n", summary.Errors);
            }
            else
            {
                _lastResultType = MessageType.Info;
                _lastResultMessage =
                    $"베이크 완료: 성공 {summary.BakedCount}건 (백업 {summary.BackupCount}건), 스킵 {summary.SkippedCount}건.";
            }
        }

        private void RestoreSingleEntry(BakeTargetEntry entry)
        {
            if (PixelHeroCharacterBaker.RestoreCharacterBuilderFromBackup(entry.PrefabPath, entry.BackupPresetPath))
            {
                RefreshSingleEntry(entry);
                entry.Selected = entry.Status == PrefabBakeStatus.ReadyToBake;
                _lastResultType = MessageType.Info;
                _lastResultMessage = $"CharacterBuilder 복원 완료: {entry.PrefabPath}";
            }
            else
            {
                _lastResultType = MessageType.Error;
                _lastResultMessage = $"백업 복원 실패: {entry.PrefabPath}";
            }
        }

        private void RunRestoreSelected()
        {
            int restored = 0;
            int failed = 0;

            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (!entry.Selected || entry.Status != PrefabBakeStatus.AlreadyBakedWithBackup)
                    continue;

                if (PixelHeroCharacterBaker.RestoreCharacterBuilderFromBackup(entry.PrefabPath, entry.BackupPresetPath))
                    restored++;
                else
                    failed++;
            }

            RefreshAllEntries();
            SetSelectionByFilter(e => e.Status == PrefabBakeStatus.ReadyToBake);

            _lastResultType = failed > 0 ? MessageType.Warning : MessageType.Info;
            _lastResultMessage = $"백업 복원 완료: 성공 {restored}건, 실패 {failed}건.";
        }

        private void CountStatuses(out int ready, out int backup, out int baked, out int unsupported)
        {
            ready = backup = baked = unsupported = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                switch (_entries[i].Status)
                {
                    case PrefabBakeStatus.ReadyToBake:
                        ready++;
                        break;
                    case PrefabBakeStatus.AlreadyBakedWithBackup:
                        backup++;
                        break;
                    case PrefabBakeStatus.AlreadyBaked:
                        baked++;
                        break;
                    default:
                        unsupported++;
                        break;
                }
            }
        }

        private static bool HasCollectablePrefabObjects(Object[] objects)
        {
            if (objects == null || objects.Length == 0)
                return false;

            for (int i = 0; i < objects.Length; i++)
            {
                var obj = objects[i];
                if (obj == null) continue;

                string path = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(path))
                {
                    if (AssetDatabase.IsValidFolder(path) || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                else if (obj is GameObject go && PrefabUtility.IsPartOfPrefabInstance(go))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ToAssetRelativePath(string absolutePath)
        {
            string full = Path.GetFullPath(absolutePath).Replace('\\', '/');
            string dataFull = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            if (string.Equals(full, dataFull, StringComparison.OrdinalIgnoreCase))
                return "Assets";
            if (full.StartsWith(dataFull + "/", StringComparison.OrdinalIgnoreCase))
                return "Assets" + full.Substring(dataFull.Length);
            return string.Empty;
        }
    }
}
