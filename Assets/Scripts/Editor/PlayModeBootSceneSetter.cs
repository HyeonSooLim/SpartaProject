using UnityEditor;
using UnityEditor.SceneManagement;

namespace SpartaGame.Editor
{
    /// <summary>
    /// 에디터에서 어느 Additive 씬을 편집 중이더라도 Play 진입 시 항상 BaseScene부터 부팅하도록 설정하는 유틸리티.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeBootSceneSetter
    {
        private const string BaseScenePath = "Assets/Scenes/BaseScene.unity";
        private const string PrefKey = "SpartaGame.AlwaysBootFromBaseScene";
        private const string MenuPath = "Tools/SpartaGame/Always Boot From BaseScene";

        static PlayModeBootSceneSetter()
        {
            ApplyStartScene();
        }

        [MenuItem(MenuPath)]
        private static void ToggleAlwaysBootFromBase()
        {
            bool next = !EditorPrefs.GetBool(PrefKey, true);
            EditorPrefs.SetBool(PrefKey, next);
            ApplyStartScene();
        }

        [MenuItem(MenuPath, true)]
        private static bool ValidateToggleAlwaysBootFromBase()
        {
            Menu.SetChecked(MenuPath, EditorPrefs.GetBool(PrefKey, true));
            return true;
        }

        public static void ApplyStartScene()
        {
            if (!EditorPrefs.GetBool(PrefKey, true))
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            var baseSceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(BaseScenePath);
            EditorSceneManager.playModeStartScene = baseSceneAsset;
        }
    }
}
