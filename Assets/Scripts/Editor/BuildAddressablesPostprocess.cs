// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:POSTPROCESS-ADDRESSABLES]
using System;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

#if UNITY_ADDRESSABLES
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
#endif

namespace SpartaGame.Editor
{
    /// <summary>
    /// 아틀라스 프리빌드 생성 이후 Addressables 콘텐츠 번들을 빌드하는 포스트프로세서.
    /// </summary>
    public sealed class BuildAddressablesPostprocess : IPostprocessBuildWithReport
    {
        public int callbackOrder => 1;

        public void OnPostprocessBuild(BuildReport report)
        {
#if UNITY_ADDRESSABLES
            Debug.Log("[Addressables] Building Addressables content...");

            var settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                Debug.LogError("[Addressables] Addressables settings not found. Cannot build addressables content.");
                return;
            }

            try
            {
                AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
                if (!string.IsNullOrEmpty(result.Error))
                    Debug.LogError($"[Addressables] Build failed: {result.Error}");
                else
                    Debug.Log($"[Addressables] Build completed successfully. Duration: {result.Duration}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Addressables] Build exception: {ex.Message}");
            }
#else
            Debug.LogWarning("[Addressables] Addressables package not installed. Skipping addressables build.");
#endif
        }
    }
}
