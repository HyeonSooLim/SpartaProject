using System;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GameArch.Utilities
{
    /// <summary>
    /// Centralized logging wrapper replacing missing project-specific InternalDebug.
    /// Info logs are stripped in non-development release builds unless GAMEARCH_ENABLE_LOGS is defined.
    /// </summary>
    public static class CoreLogger
    {
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("GAMEARCH_ENABLE_LOGS")]
        public static void Log(object message)
        {
            Debug.Log(message);
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("GAMEARCH_ENABLE_LOGS")]
        public static void LogWarning(object message)
        {
            Debug.LogWarning(message);
        }

        public static void LogError(object message)
        {
            Debug.LogError(message);
        }

        public static void LogException(Exception exception)
        {
            Debug.LogException(exception);
        }

        public static void LogBuild(string message)
        {
            Debug.Log($"[Build] {message}");
        }

        public static void LogErrorBuild(string message)
        {
            Debug.LogError($"[Build] {message}");
        }
    }
}
