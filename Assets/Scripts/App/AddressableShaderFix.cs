#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public static class AddressableEditorShaderFix
{
    [InitializeOnLoadMethod]
    private static void Init()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            FixAllShadersInScene();
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FixAllShadersInScene();
    }

    /// <summary>
    /// 씬 내의 모든 Renderer, UI Graphic, TextMeshPro 셰이더를 에디터용으로 재할당합니다.
    /// </summary>
    public static void FixAllShadersInScene()
    {
        // 1. 일반 Renderer (MeshRenderer, SpriteRenderer, ParticleSystemRenderer, 3D TMP 등)
        var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            foreach (var mat in renderer.sharedMaterials)
            {
                FixMaterialShader(mat);
            }
        }

        // 2. UI Graphic (Image, RawImage, TextMeshProUGUI 등)
        var graphics = Object.FindObjectsByType<Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var graphic in graphics)
        {
            if (graphic == null) continue;
            FixMaterialShader(graphic.material);
            FixMaterialShader(graphic.materialForRendering);
        }

        // 3. TextMeshPro 전용 머티리얼 (폰트 아틀라스 머티리얼 및 서브메시 처리)
        var tmpTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var tmp in tmpTexts)
        {
            if (tmp == null) continue;

            // fontAsset 자체가 할당되어 있을 때만 안전하게 접근
            if (tmp.font != null && tmp.font.material != null)
            {
                FixMaterialShader(tmp.font.material);
            }

            if (tmp.fontSharedMaterial != null)
            {
                FixMaterialShader(tmp.fontSharedMaterial);
            }
        }
    }

    /// <summary>
    /// 개별 머티리얼의 셰이더를 이름으로 다시 찾아 연결합니다.
    /// </summary>
    public static void FixMaterialShader(Material mat)
    {
        if (mat == null || mat.shader == null) return;

        Shader editorShader = Shader.Find(mat.shader.name);
        if (editorShader != null && mat.shader != editorShader)
        {
            mat.shader = editorShader;
        }
    }
}
#endif
