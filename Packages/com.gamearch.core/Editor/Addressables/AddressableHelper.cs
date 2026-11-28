#if GAMEARCH_ADDRESSABLES
using System.Linq;
using GameArch.Utilities;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace GameArch.Editor
{
    public static class AddressableHelper
    {
        public static AddressableAssetEntry CreateAssetEntry<T>(T source, string groupName, string label) where T : Object
        {
            var entry = CreateAssetEntry(source, groupName);
            if (source != null && !string.IsNullOrEmpty(label))
            {
                source.AddAddressableAssetLabel(label);
            }
            return entry;
        }

        public static AddressableAssetEntry CreateAssetEntry<T>(T source, string groupName) where T : Object
        {
            if (source == null || string.IsNullOrEmpty(groupName) || !AssetDatabase.Contains(source))
                return null;

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return null;

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            var group = GroupExists(groupName) ? GetGroup(groupName) : CreateGroup(groupName);

            var entry = settings.CreateOrMoveEntry(sourceGuid, group);
            entry.address = sourcePath;
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
            return entry;
        }

        public static AddressableAssetEntry CreateAssetEntry<T>(T source) where T : Object
        {
            if (source == null || !AssetDatabase.Contains(source)) return null;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return null;

            string sourcePath = AssetDatabase.GetAssetPath(source);
            string sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            var entry = settings.CreateOrMoveEntry(sourceGuid, settings.DefaultGroup);
            entry.address = sourcePath;
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
            return entry;
        }

        public static AssetReferenceT<T> CreateAssetReferenceT<T>(T source) where T : Object
        {
            var entry = CreateAssetEntry(source);
            return entry != null ? new AssetReferenceT<T>(entry.guid) : null;
        }

        public static AssetReferenceT<T> GetAssetReferenceT<T>(T source) where T : Object
        {
            if (source == null || !AssetDatabase.Contains(source)) return null;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
            return new AssetReferenceT<T>(guid);
        }

        public static AssetReference GetAssetReference(Object source)
        {
            if (source == null || !AssetDatabase.Contains(source)) return null;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
            return new AssetReference(guid);
        }

        public static AddressableAssetGroup GetGroup(string groupName)
        {
            if (string.IsNullOrEmpty(groupName)) return null;
            return AddressableAssetSettingsDefaultObject.Settings?.FindGroup(groupName);
        }

        public static AddressableAssetGroup CreateGroup(string groupName)
        {
            if (string.IsNullOrEmpty(groupName)) return null;
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return null;

            var group = settings.CreateGroup(groupName, false, false, false, settings.DefaultGroup.Schemas);
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.GroupAdded, group, true);
            return group;
        }

        public static bool GroupExists(string groupName) => GetGroup(groupName) != null;

        public static void CreateGroupSchema(string groupName)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            var group = GetGroup(groupName);
            if (settings == null || group == null) return;

            for (int i = 0; i < settings.DefaultGroup.Schemas.Count; i++)
            {
                var defaultSchema = settings.DefaultGroup.Schemas[i];
                if (group.HasSchema(defaultSchema.GetType()))
                    continue;
                group.AddSchema(defaultSchema);
                CoreLogger.LogWarning($"[AddressableHelper] Added schema '{defaultSchema.name}' to group '{groupName}'.");
            }

            settings.SetDirty(AddressableAssetSettings.ModificationEvent.GroupSchemaAdded, group, true);
        }

        public static void ApplyCacheClearBehaviorToRemoteGroups(string remoteLabelName)
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                CoreLogger.LogWarning("[AddressableHelper] AddressableAssetSettings does not exist.");
                return;
            }

            int modifiedCount = 0;
            foreach (var group in settings.groups)
            {
                if (group == null || group.ReadOnly) continue;

                bool hasRemoteLabel = group.entries.Any(entry => entry.labels.Contains(remoteLabelName));
                if (!hasRemoteLabel) continue;

                var schema = group.GetSchema<BundledAssetGroupSchema>();
                if (schema == null) continue;

                schema.AssetBundledCacheClearBehavior = BundledAssetGroupSchema.CacheClearBehavior.ClearWhenWhenNewVersionLoaded;
                modifiedCount++;
                CoreLogger.Log($"[AddressableHelper] Updated CacheClearBehavior for group '{group.Name}'.");
            }

            if (modifiedCount > 0)
            {
                settings.SetDirty(AddressableAssetSettings.ModificationEvent.GroupSchemaModified, null, true);
                AssetDatabase.SaveAssets();
            }
        }

        public static void SetDirtyGroupAdded()
        {
            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null) return;
            settings.SetDirty(AddressableAssetSettings.ModificationEvent.GroupAdded, null, true, true);
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
