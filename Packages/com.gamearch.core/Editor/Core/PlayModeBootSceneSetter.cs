using UnityEditor;
using UnityEditor.SceneManagement;

namespace GameArch.Editor
{
    /// <summary>
    /// 에디터에서 어느 Additive 씬을 편집 중이더라도 Play 진입 시 지정한 Boot Scene부터 부팅하도록 설정하는 유틸리티.
    /// GameArch 종합툴의 프로젝트 세팅 탭에서 활성화 여부 및 씬 경로를 제어함.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeBootSceneSetter
    {
        public const string DefaultBootScenePath = "Assets/Scenes/BaseScene.unity";

        static PlayModeBootSceneSetter()
        {
            ApplyStartScene();
        }

        public static bool IsEnabled
        {
            get => EditorPrefsStore.GetBool(EditorToolPrefKeys.BootSceneEnabled, true);
            set
            {
                EditorPrefsStore.SetBool(EditorToolPrefKeys.BootSceneEnabled, value);
                ApplyStartScene();
            }
        }

        public static string BootScenePath
        {
            get
            {
                string saved = EditorPrefsStore.GetString(EditorToolPrefKeys.BootScenePath, DefaultBootScenePath);
                return string.IsNullOrWhiteSpace(saved) ? DefaultBootScenePath : saved;
            }
            set
            {
                EditorPrefsStore.SetString(EditorToolPrefKeys.BootScenePath, value ?? string.Empty);
                ApplyStartScene();
            }
        }

        public static void ApplyStartScene()
        {
            if (!IsEnabled)
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootScenePath);
            EditorSceneManager.playModeStartScene = sceneAsset;
        }
    }
}
