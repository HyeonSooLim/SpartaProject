using System;
using System.Collections.Generic;
using UnityEngine;
#if GAMEARCH_ADDRESSABLES
using UnityEditor.AddressableAssets.Settings;
#endif

namespace GameArch.Editor
{
    public enum AutoSearchOption
    {
        [InspectorName("사용하지 않음")] None,
        [InspectorName("해당 경로의 파일만 포함")] OnlyFiles,
        [InspectorName("해당 폴더의 파일만 포함")] Folder,
        [InspectorName("해당 경로의 하위 디렉토리 포함")] SearchSubdirectories,
    }

    [Serializable]
    public class AddressableCustomPathData
    {
        public string DevName;
        public List<string> PathList = new();
        public string GroupName;
        public AutoSearchOption SearchOption = AutoSearchOption.None;
    }

    [CreateAssetMenu(fileName = "AutomationAddressableSetting", menuName = "GameArch/Editor/Automation Addressable Setting")]
    public class AutomationAddressableSetting : ScriptableObject
    {
        [TextArea] public string Description;
        public List<string> AutoAddressGroupList = new();
#if GAMEARCH_ADDRESSABLES
        public AddressableAssetSettings AddressableAssetSetting;
#endif
        public List<AddressableCustomPathData> CustomPathData = new();
    }
}
