using System;
using System.IO;
using System.Net;
using GameArch.Utilities;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
#if GAMEARCH_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
#endif

namespace GameArch.Editor
{
    public enum PlatformMarketType
    {
        PlayStore,
        OneStore,
        AppStore,
        Standalone
    }

    public static class Builder
    {
#if GAMEARCH_ADDRESSABLES
        public static string DefaultBuildScriptPath = "Assets/AddressableAssetsData/DataBuilders/BuildScriptPackedMode.asset";
        public static string DefaultSettingsAssetPath = "Assets/AddressableAssetsData/AddressableAssetSettings.asset";
        public static string DefaultProfileName = "Default";

        public static bool BuildAddressables(string version, string profileName = null, bool clearCache = false)
        {
            PlayerSettings.bundleVersion = version;

            var settings = AssetDatabase.LoadAssetAtPath<AddressableAssetSettings>(DefaultSettingsAssetPath)
                           ?? AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                CoreLogger.LogErrorBuild($"AddressableAssetSettings not found at '{DefaultSettingsAssetPath}'.");
                return false;
            }

            string targetProfile = string.IsNullOrEmpty(profileName) ? DefaultProfileName : profileName;
            string profileId = settings.profileSettings.GetProfileId(targetProfile);
            if (!string.IsNullOrEmpty(profileId))
            {
                settings.activeProfileId = profileId;
            }
            else
            {
                CoreLogger.LogWarning($"[Builder] Profile '{targetProfile}' not found. Using current active profile.");
            }

            var builderScript = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DefaultBuildScriptPath) as IDataBuilder;
            if (builderScript != null)
            {
                int index = settings.DataBuilders.IndexOf((ScriptableObject)builderScript);
                if (index >= 0)
                    settings.ActivePlayerDataBuilderIndex = index;
            }

            if (clearCache && settings.ActivePlayerDataBuilder != null)
            {
                settings.ActivePlayerDataBuilder.ClearCachedData();
            }

            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
            if (!string.IsNullOrEmpty(result.Error))
            {
                CoreLogger.LogErrorBuild($"Addressables build failed: {result.Error}");
                return false;
            }

            CoreLogger.LogBuild($"Addressables build succeeded in {result.Duration:F1}s.");
            return true;
        }
#endif

        public static bool BuildAndroid(
            string buildVersion,
            int bundleVersionCode,
            string outputDirectory,
            string appName,
            string applicationIdentifier,
            bool devMode,
            bool cleanBuild,
            bool isAppBundle,
            PlatformMarketType marketType = PlatformMarketType.PlayStore,
            string keystorePass = null,
            string keyaliasPass = null)
        {
            Directory.CreateDirectory(outputDirectory);

            string timestamp = DateTime.Now.ToString("yyMMdd_HH_mm_ss");
            string tags = (devMode ? "[Dev]" : "") + (cleanBuild ? "[Clean]" : "") + $"[{marketType}]";
#if QA_BUILD
            tags += "[QA]";
#endif
            string ext = isAppBundle ? ".aab" : ".apk";
            string outputPath = Path.Combine(outputDirectory, $"{appName}_{buildVersion}_{timestamp}_{tags}{ext}");

            if (!string.IsNullOrWhiteSpace(applicationIdentifier))
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationIdentifier);

            PlayerSettings.bundleVersion = buildVersion;
            PlayerSettings.Android.bundleVersionCode = bundleVersionCode;

            if (!string.IsNullOrEmpty(keystorePass))
                PlayerSettings.Android.keystorePass = keystorePass;
            if (!string.IsNullOrEmpty(keyaliasPass))
                PlayerSettings.Android.keyaliasPass = keyaliasPass;

            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
                EditorUserBuildSettings.buildAppBundle = isAppBundle;

            return RunBuildPipeline(BuildTarget.Android, outputPath, devMode, cleanBuild, append: false);
        }

        public static bool BuildIOS(
            string buildVersion,
            string outputDirectory,
            bool devMode,
            bool cleanBuild,
            bool append = false)
        {
            Directory.CreateDirectory(outputDirectory);
            PlayerSettings.bundleVersion = buildVersion;
            return RunBuildPipeline(BuildTarget.iOS, outputDirectory, devMode, cleanBuild, append);
        }

        public static bool BuildStandalone(
            BuildTarget target,
            string buildVersion,
            string outputDirectory,
            string executableName,
            bool devMode,
            bool cleanBuild)
        {
            Directory.CreateDirectory(outputDirectory);
            PlayerSettings.bundleVersion = buildVersion;
            string outputPath = Path.Combine(outputDirectory, executableName);
            return RunBuildPipeline(target, outputPath, devMode, cleanBuild, append: false);
        }

        private static bool RunBuildPipeline(BuildTarget target, string locationPath, bool devMode, bool cleanBuild, bool append)
        {
            var options = BuildOptions.None;
            if (devMode) options |= BuildOptions.Development | BuildOptions.AllowDebugging;
            if (cleanBuild) options |= BuildOptions.CleanBuildCache;
            if (append) options |= BuildOptions.AcceptExternalModificationsToPlayer;

            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = GetEnabledScenePaths(),
                locationPathName = locationPath,
                target = target,
                options = options
            };

            CoreLogger.LogBuild($"Starting {target} build -> {locationPath} (Options: {options})");
            BuildReport report = BuildPipeline.BuildPlayer(buildPlayerOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                CoreLogger.LogBuild($"Build succeeded | Size: {summary.totalSize} bytes | Time: {summary.totalTime.TotalSeconds:F1}s");
                return true;
            }

            CoreLogger.LogErrorBuild($"Build failed with result: {summary.result}");
            return false;
        }

        public static string[] GetEnabledScenePaths()
        {
            var scenes = EditorBuildSettings.scenes;
            var paths = new System.Collections.Generic.List<string>(scenes.Length);
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i].enabled && !string.IsNullOrEmpty(scenes[i].path))
                    paths.Add(scenes[i].path);
            }
            return paths.ToArray();
        }

        public static void UploadFTPDirectory(string ftpUrl, string username, string password, string localDirPath)
        {
            if (!Directory.Exists(localDirPath))
            {
                CoreLogger.LogErrorBuild($"Directory not found: {localDirPath}");
                return;
            }

            string trimmedRoot = localDirPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string[] files = Directory.GetFiles(trimmedRoot, "*.*", SearchOption.AllDirectories);

            foreach (string file in files)
            {
                string relativePath = file.Substring(trimmedRoot.Length + 1).Replace("\\", "/");
                string uri = ftpUrl.TrimEnd('/') + "/" + relativePath;
                UploadFTPFile(uri, username, password, file);
            }
        }

        public static void UploadFTPFile(string ftpUri, string username, string password, string localFilePath)
        {
            if (!File.Exists(localFilePath))
            {
                CoreLogger.LogErrorBuild($"File not found: {localFilePath}");
                return;
            }

            // Fixed: read raw binary bytes instead of StreamReader + UTF8 encoding which corrupted binary files
            byte[] fileContents = File.ReadAllBytes(localFilePath);

            var request = (FtpWebRequest)WebRequest.Create(ftpUri);
            request.Method = WebRequestMethods.Ftp.UploadFile;
            request.Credentials = new NetworkCredential(username, password);
            request.UseBinary = true;
            request.ContentLength = fileContents.Length;

            using (Stream requestStream = request.GetRequestStream())
            {
                requestStream.Write(fileContents, 0, fileContents.Length);
            }

            using (var response = (FtpWebResponse)request.GetResponse())
            {
                CoreLogger.LogBuild($"FTP upload complete ({localFilePath}): {response.StatusDescription}");
            }
        }
    }
}
