using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace GameArch.Editor
{
    /// <summary>
    /// Scripting define symbol utility using Unity 6 NamedBuildTarget API.
    /// </summary>
    public static class DefineSymbolEditor
    {
        private static NamedBuildTarget GetCurrentNamedBuildTarget()
        {
            var group = EditorUserBuildSettings.selectedBuildTargetGroup;
            if (group == BuildTargetGroup.Unknown)
                group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
            return NamedBuildTarget.FromBuildTargetGroup(group);
        }

        public static HashSet<string> GetDefineSymbols()
        {
            var target = GetCurrentNamedBuildTarget();
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
            return new HashSet<string>(defines ?? Array.Empty<string>(), StringComparer.Ordinal);
        }

        public static bool IsSymbolAlreadyDefined(string symbol)
        {
            if (string.IsNullOrWhiteSpace(symbol)) return false;
            return GetDefineSymbols().Contains(symbol.Trim());
        }

        public static void AddDefineSymbol(string symbol)
        {
            if (string.IsNullOrWhiteSpace(symbol)) return;
            symbol = symbol.Trim();

            var target = GetCurrentNamedBuildTarget();
            var defines = GetDefineSymbols();
            if (defines.Add(symbol))
            {
                PlayerSettings.SetScriptingDefineSymbols(target, defines.ToArray());
            }
        }

        public static void RemoveDefineSymbol(string symbol)
        {
            if (string.IsNullOrWhiteSpace(symbol)) return;
            symbol = symbol.Trim();

            var target = GetCurrentNamedBuildTarget();
            var defines = GetDefineSymbols();
            if (defines.Remove(symbol))
            {
                PlayerSettings.SetScriptingDefineSymbols(target, defines.ToArray());
            }
        }
    }
}
