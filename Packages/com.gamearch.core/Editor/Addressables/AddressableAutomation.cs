#if GAMEARCH_ADDRESSABLES
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameArch.Editor
{
    public sealed class AddressableAutomation : IDisposable
    {
        private sealed class SubAssetEntry
        {
            public Object Asset;
            public string UnityPath;
            public string Guid;
        }

        private readonly AutomationAddressableSetting _setting;
        private readonly string _autoRemoteLabelName;
        private readonly List<Object> _incorrectPathObjects = new();

        public AddressableAutomation(AutomationAddressableSetting setting, string autoRemoteLabelName)
        {
            _setting = setting ?? throw new ArgumentNullException(nameof(setting));
            _autoRemoteLabelName = autoRemoteLabelName;
        }

        public void Dispose() => _incorrectPathObjects.Clear();

        public IReadOnlyList<Object> GetIncorrectPathObjects() => _incorrectPathObjects;

        public void RunAutomation()
        {
            _incorrectPathObjects.Clear();

            var settings = _setting.AddressableAssetSetting != null
                ? _setting.AddressableAssetSetting
                : AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                Debug.LogError("[AddressableAutomation] AddressableAssetSettings not found.");
                return;
            }

            bool autoGrouping = EditorPrefsStore.GetBool(EditorToolPrefKeys.AutoAddressableGrouping, true);
            bool autoAddressable = EditorPrefsStore.GetBool(EditorToolPrefKeys.AutoAddressableAsset, true);
            bool autoLabel = EditorPrefsStore.GetBool(EditorToolPrefKeys.AutoAddressableLabel, true);
            bool autoSchema = EditorPrefsStore.GetBool(EditorToolPrefKeys.AutoAddressableSchema, true);

            foreach (var pathData in _setting.CustomPathData)
            {
                if (!TryGetFileList(pathData, out var fileList))
                    continue;

                var group = AddressableHelper.GetGroup(pathData.GroupName);
                if (group == null)
                {
                    if (!autoGrouping) continue;
                    group = AddressableHelper.CreateGroup(pathData.GroupName);
                    Debug.Log($"[AddressableAutomation] Created group: {pathData.GroupName}");
                }

                if (autoSchema && !group.HasSchema<BundledAssetGroupSchema>())
                {
                    AddressableHelper.CreateGroupSchema(group.Name);
                }

                if (!autoAddressable) continue;

                var entries = CollectSubAssets(fileList);
                ProcessAssets(settings, group, entries, autoLabel);
            }

            AssetDatabase.SaveAssets();
        }

        public static bool TryGetFileList(AddressableCustomPathData pathData, out List<string> fileList)
        {
            fileList = new List<string>();
            if (pathData?.PathList == null) return false;

            foreach (var relativePath in pathData.PathList)
            {
                string fullPath = Application.dataPath + relativePath;
                switch (pathData.SearchOption)
                {
                    case AutoSearchOption.None:
                        break;
                    case AutoSearchOption.OnlyFiles:
                        if (File.Exists(fullPath)) fileList.Add(fullPath);
                        break;
                    case AutoSearchOption.Folder:
                        fileList.AddRange(EditorToolHelper.GetAllFilesInFolder(fullPath, SearchOption.TopDirectoryOnly));
                        break;
                    case AutoSearchOption.SearchSubdirectories:
                        // Fixed: AddRange instead of overwriting fileList
                        fileList.AddRange(EditorToolHelper.GetAllFilesInFolder(fullPath, SearchOption.AllDirectories));
                        break;
                }
            }

            return fileList.Count > 0;
        }

        private static List<SubAssetEntry> CollectSubAssets(List<string> fileList)
        {
            var result = new List<SubAssetEntry>(fileList.Count);
            foreach (string filePath in fileList)
            {
                if (filePath.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    continue;

                string unityPath = EditorToolHelper.ToUnityAssetPath(filePath);
                result.Add(new SubAssetEntry
                {
                    Asset = AssetDatabase.LoadAssetAtPath<Object>(unityPath),
                    UnityPath = unityPath,
                    Guid = AssetDatabase.GUIDFromAssetPath(unityPath).ToString()
                });
            }
            return result;
        }

        private void ProcessAssets(AddressableAssetSettings settings, AddressableAssetGroup group, List<SubAssetEntry> entries, bool autoLabel)
        {
            foreach (var sub in entries)
            {
                if (sub.Asset == null)
                {
                    EditorToolHelper.AddLogLine($"[Non-Object] {sub.UnityPath}", EditorLogLevel.Error);
                    continue;
                }

                var entry = sub.Asset.GetAddressableAssetEntry();
                if (entry == null)
                {
                    entry = settings.CreateOrMoveEntry(sub.Guid, group);
                    entry.address = sub.UnityPath;
                    EditorToolHelper.AddLogLine($"[Added] {sub.Asset.name} -> {group.Name}", EditorLogLevel.Log);
                }
                else if (entry.parentGroup != group)
                {
                    string prevName = entry.parentGroup != null ? entry.parentGroup.Name : "None";
                    settings.CreateOrMoveEntry(sub.Guid, group);
                    EditorToolHelper.AddLogLine($"[Move] {sub.Asset.name}: ({prevName}) -> ({group.Name})", EditorLogLevel.Log);
                }

                if (autoLabel && !string.IsNullOrEmpty(_autoRemoteLabelName) && !entry.labels.Contains(_autoRemoteLabelName))
                {
                    entry.SetLabel(_autoRemoteLabelName, true, true);
                }

                string assetPath = AssetDatabase.GetAssetPath(sub.Asset);
                if (entry.address != assetPath)
                {
                    _incorrectPathObjects.Add(sub.Asset);
                }
            }
        }
    }
}
#endif
