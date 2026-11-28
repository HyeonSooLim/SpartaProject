using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GameArch.Editor
{
    public enum EditorLogLevel
    {
        Log,
        Warning,
        Error,
    }

    public static class EditorToolHelper
    {
        private static readonly StringBuilder s_MasterLog = new();

        public static List<string> GetAllFilesInFolder(string folderPath, SearchOption searchOption)
        {
            var fileList = new List<string>();
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                Debug.LogWarning($"[EditorToolHelper] Directory does not exist: {folderPath}");
                return fileList;
            }

            try
            {
                string[] files = Directory.GetFiles(folderPath, "*.*", searchOption);
                fileList.AddRange(files);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[EditorToolHelper] Failed to enumerate files in '{folderPath}': {ex.Message}");
            }

            return fileList;
        }

        public static string ToUnityAssetPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return string.Empty;
            string normalizedFull = fullPath.Replace('\\', '/');
            string normalizedData = Application.dataPath.Replace('\\', '/');
            if (normalizedFull.StartsWith(normalizedData, StringComparison.OrdinalIgnoreCase))
            {
                return "Assets" + normalizedFull.Substring(normalizedData.Length);
            }
            return normalizedFull;
        }

        public static T FindAsset<T>() where T : ScriptableObject
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        public static void AddLogLine(string message, EditorLogLevel level)
        {
            switch (level)
            {
                case EditorLogLevel.Log:
                    Debug.Log(message);
                    break;
                case EditorLogLevel.Warning:
                    Debug.LogWarning(message);
                    break;
                case EditorLogLevel.Error:
                    Debug.LogError(message);
                    break;
            }
            s_MasterLog.AppendLine(message);
        }

        public static string FlushLogs()
        {
            string result = s_MasterLog.ToString();
            s_MasterLog.Clear();
            return result;
        }
    }
}
