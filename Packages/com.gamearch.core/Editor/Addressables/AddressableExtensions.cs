#if GAMEARCH_ADDRESSABLES
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace GameArch.Editor
{
    public static class AddressableExtensions
    {
        public static void RemoveAddressableAssetLabel(this Object source, string label)
        {
            if (source == null || !AssetDatabase.Contains(source)) return;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return;

            var entry = source.GetAddressableAssetEntry();
            if (entry != null && entry.labels.Contains(label))
            {
                entry.labels.Remove(label);
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.LabelRemoved, entry, true);
            }
        }

        public static void SetAddressable(Object obj)
        {
            if (obj == null || !AssetDatabase.Contains(obj)) return;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return;

            string assetPath = AssetDatabase.GetAssetPath(obj);
            string assetGuid = AssetDatabase.AssetPathToGUID(assetPath);
            var entry = settings.CreateOrMoveEntry(assetGuid, settings.DefaultGroup);
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryAdded, entry, true);
        }

        public static void AddAddressableAssetLabel(this Object source, string label)
        {
            if (source == null || string.IsNullOrEmpty(label) || !AssetDatabase.Contains(source)) return;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return;

            var entry = source.GetAddressableAssetEntry();
            if (entry != null && !entry.labels.Contains(label))
            {
                entry.SetLabel(label, true, true);
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.LabelAdded, entry, true);
            }
        }

        public static void SetAddressableAssetAddress(this Object source, string address)
        {
            if (source == null || !AssetDatabase.Contains(source)) return;
            var entry = source.GetAddressableAssetEntry();
            if (entry != null)
            {
                entry.address = address;
            }
        }

        public static void SetAddressableAssetGroup(this Object source, string groupName)
        {
            if (source == null || !AssetDatabase.Contains(source)) return;
            var group = AddressableHelper.GroupExists(groupName)
                ? AddressableHelper.GetGroup(groupName)
                : AddressableHelper.CreateGroup(groupName);
            source.SetAddressableAssetGroup(group);
        }

        public static void SetAddressableAssetGroup(this Object source, AddressableAssetGroup group)
        {
            if (source == null || group == null || !AssetDatabase.Contains(source)) return;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return;

            var entry = source.GetAddressableAssetEntry();
            if (entry != null && entry.parentGroup != group)
            {
                settings.MoveEntry(entry, group);
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
            }
        }

        public static HashSet<string> GetAddressableAssetLabels(this Object source)
        {
            var labels = source.GetAddressableAssetEntry()?.labels;
            return labels != null ? new HashSet<string>(labels) : null;
        }

        public static string GetAddressableAssetPath(this Object source)
            => source.GetAddressableAssetEntry()?.address ?? string.Empty;

        public static bool IsInAddressableAssetGroup(this Object source, string groupName)
        {
            var group = source.GetCurrentAddressableAssetGroup();
            return group != null && group.Name == groupName;
        }

        public static AddressableAssetGroup GetCurrentAddressableAssetGroup(this Object source)
            => source.GetAddressableAssetEntry()?.parentGroup;

        public static AddressableAssetEntry GetAddressableAssetEntry(this Object source)
        {
            if (source == null || !AssetDatabase.Contains(source)) return null;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return null;

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            return settings.FindAssetEntry(sourceGuid);
        }

        public static bool CheckIsAddressable(Object source) => source.GetAddressableAssetEntry() != null;
    }
}
#endif
