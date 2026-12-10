using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameArch.Editor
{
    /// <summary>
    /// SpriteAtlas V2 자동 생성 및 Addressables 그룹 등록을 위한 레시피 설정 에셋.
    /// 폴더(내부 스프라이트), 프리팹(의존성 스프라이트), 또는 개별 스프라이트/텍스처를 드래그 앤 드롭으로 지정 가능.
    /// </summary>
    [CreateAssetMenu(fileName = "SpriteAtlasAutomationSetting", menuName = "GameArch/Editor/Sprite Atlas Automation Setting")]
    public sealed class SpriteAtlasAutomationSetting : ScriptableObject
    {
        [Serializable]
        public sealed class AtlasRecipe
        {
            [Header("Atlas Output")]
            public string atlasName = "UI_Common";
            public string outputFolder = "Assets/AddressableResources/Atlases";

            [Header("Sources (Folder / Prefab / Sprite / Texture2D)")]
            public List<Object> sources = new();
            public List<DefaultAsset> excludeFolders = new();

            [Header("Addressables (비워두면 어드레서블 등록 생략)")]
            public string addressablesGroupName = "UI";
            public bool packSeparatelyInGroup = false;

            [Header("Packing & Texture Settings")]
            public FilterMode filterMode = FilterMode.Bilinear;
            [Min(0)] public int padding = 4;
            public bool enableAlphaDilation = true;
            public int maxTextureSize = 2048;
            public bool includeInBuild = false;
        }

        public List<AtlasRecipe> recipes = new();
    }
}
