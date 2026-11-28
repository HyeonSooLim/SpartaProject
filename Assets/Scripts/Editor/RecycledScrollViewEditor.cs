using SpartaGame.UI;
using UnityEditor;
using UnityEngine;

namespace SpartaGame.Editor
{
    /// <summary>
    /// RecycledScrollView 인스펙터를 [레이아웃] / [민감도] 2개 카테고리 탭으로 분리해 표시하는 CustomEditor.
    /// </summary>
    [CustomEditor(typeof(RecycledScrollView))]
    public sealed class RecycledScrollViewEditor : UnityEditor.Editor
    {
        private static readonly string[] s_Tabs = { "레이아웃", "민감도" };
        private int _selectedTab;

        private static readonly string[] s_LayoutProps =
        {
            "scrollRect", "cellTemplate", "emptyView",
            "layoutMode", "columns",
            "fitWidthToViewport", "cellWidth", "cellHeight",
            "paddingTop", "paddingBottom", "paddingLeft", "paddingRight",
            "spacingX", "spacingY", "bufferRows"
        };

        private static readonly string[] s_SensitivityProps =
        {
            "movementType", "elasticity",
            "inertia", "decelerationRate", "scrollSensitivity",
            "snapToNearest", "snapSpeed",
            "edgeTriggerThreshold", "onReachedTop", "onReachedBottom"
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.Space(4f);
            _selectedTab = GUILayout.Toolbar(_selectedTab, s_Tabs, GUILayout.Height(26f));
            EditorGUILayout.Space(6f);

            string[] propsToDraw = _selectedTab == 0 ? s_LayoutProps : s_SensitivityProps;
            for (int i = 0; i < propsToDraw.Length; i++)
            {
                var prop = serializedObject.FindProperty(propsToDraw[i]);
                if (prop != null)
                    EditorGUILayout.PropertyField(prop, true);
            }

            if (Application.isPlaying && target is RecycledScrollView view)
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(
                    $"런타임 풀 상태 — 전체 항목: {view.TotalItemCount} | 활성 셀: {view.VisibleCellCount} | 풀 대기 셀: {view.PooledCellCount}",
                    MessageType.Info);
            }

            if (serializedObject.ApplyModifiedProperties() && Application.isPlaying && target is RecycledScrollView runtimeView)
            {
                runtimeView.ApplyScrollSettings();
            }
        }
    }
}
