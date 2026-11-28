using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using GameArch.Data;
using UnityEditor;
using UnityEngine;
#if GAMEARCH_MINIEXCEL
using MiniExcelLibs;
#endif
#if GAMEARCH_MESSAGEPACK
using MessagePack;
#endif
#if GAMEARCH_NEWTONSOFT_JSON
using Newtonsoft.Json;
#endif

namespace GameArch.Editor
{
    /// <summary>
    /// Discovers [DataTable] types across loaded assemblies and exports Excel sheets to MessagePack (.bytes) and JSON (.json).
    /// Eliminates the need for GeneratedTableImporters.cs and fixes the FileMode.OpenOrCreate trailing-bytes corruption bug.
    /// </summary>
    public static class SheetExporter
    {
        public const char SheetCommandSeparator = '@';

        public static Dictionary<string, Type> DiscoverDataTables()
        {
            var map = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }

                foreach (var type in types)
                {
                    if (type == null || type.IsAbstract || type.IsGenericType) continue;
                    var attr = type.GetCustomAttribute<DataTableAttribute>();
                    if (attr == null) continue;

                    string tableName = string.IsNullOrWhiteSpace(attr.TableName) ? type.Name : attr.TableName;
                    map[tableName] = type;
                }
            }

            return map;
        }

        public static List<string> ExportExcelFiles(
            IReadOnlyList<string> excelFilePaths,
            string binaryOutputFolder,
            string jsonOutputFolder)
        {
            var createdAssetPaths = new List<string>();

#if !GAMEARCH_MINIEXCEL
            Debug.LogError("[SheetExporter] MiniExcel is not enabled. Install MiniExcel and add 'GAMEARCH_MINIEXCEL' to Scripting Define Symbols.");
            return createdAssetPaths;
#else
            var tableTypes = DiscoverDataTables();
            if (tableTypes.Count == 0)
            {
                Debug.LogWarning("[SheetExporter] No types marked with [DataTable] were found.");
                return createdAssetPaths;
            }

            foreach (var excelPath in excelFilePaths)
            {
                if (string.IsNullOrWhiteSpace(excelPath) || !File.Exists(excelPath))
                    continue;

                var sheetNames = MiniExcel.GetSheetNames(excelPath);
                foreach (var rawSheetName in sheetNames)
                {
                    string tableName = rawSheetName.Split(SheetCommandSeparator)[0].Trim();
                    if (!tableTypes.TryGetValue(tableName, out var recordType))
                        continue;

                    var rows = MiniExcel.Query(excelPath, sheetName: rawSheetName, useHeaderRow: true)
                        .OfType<IDictionary<string, object>>()
                        .ToList();

                    Array converted = TableConverter.ConvertTableTo(recordType, rows);
                    ExportArray(tableName, recordType, converted, binaryOutputFolder, jsonOutputFolder, createdAssetPaths);
                }
            }

            AssetDatabase.Refresh();
            return createdAssetPaths;
#endif
        }

        public static void ExportArray(
            string tableName,
            Type elementType,
            Array dataArray,
            string binaryOutputFolder,
            string jsonOutputFolder,
            List<string> createdAssetPaths)
        {
#if GAMEARCH_MESSAGEPACK
            if (!string.IsNullOrWhiteSpace(binaryOutputFolder))
            {
                byte[] bytes = MessagePackSerializer.Serialize(elementType.MakeArrayType(), dataArray);
                if (WriteBinaryFile(tableName, binaryOutputFolder, bytes, out string unityPath))
                    createdAssetPaths?.Add(unityPath);
            }
#endif

#if GAMEARCH_NEWTONSOFT_JSON
            if (!string.IsNullOrWhiteSpace(jsonOutputFolder))
            {
                string json = JsonConvert.SerializeObject(dataArray, Formatting.Indented);
                if (WriteJsonFile(tableName, jsonOutputFolder, json, out string unityPath))
                    createdAssetPaths?.Add(unityPath);
            }
#endif
        }

        public static bool WriteBinaryFile(string tableName, string outputFolder, byte[] bytes, out string unityPath)
        {
            Directory.CreateDirectory(outputFolder);
            string fullPath = Path.Combine(outputFolder, tableName + ".bytes");
            bool isNew = !File.Exists(fullPath);

            // Fixed: File.WriteAllBytes truncates/overwrites cleanly (no trailing garbage bytes)
            File.WriteAllBytes(fullPath, bytes);
            unityPath = fullPath.Replace('\\', '/');
            Debug.Log($"[SheetExporter] {(isNew ? "Created" : "Updated")} Binary: {unityPath}");
            return isNew;
        }

        public static bool WriteJsonFile(string tableName, string outputFolder, string json, out string unityPath)
        {
            Directory.CreateDirectory(outputFolder);
            string fullPath = Path.Combine(outputFolder, tableName + ".json");
            bool isNew = !File.Exists(fullPath);

            File.WriteAllText(fullPath, json, Encoding.UTF8);
            unityPath = fullPath.Replace('\\', '/');
            Debug.Log($"[SheetExporter] {(isNew ? "Created" : "Updated")} JSON: {unityPath}");
            return isNew;
        }
    }
}
