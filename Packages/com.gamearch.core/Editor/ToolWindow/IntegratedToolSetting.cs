using UnityEngine;

namespace GameArch.Editor
{
    [CreateAssetMenu(fileName = "IntegratedToolSetting", menuName = "GameArch/Editor/Integrated Tool Setting")]
    public class IntegratedToolSetting : ScriptableObject
    {
        [Header("Build Settings")]
        public string buildPath = "Builds/";
        public string fileName = "MyGame";
        public string defaultVersion = "1.0.0";
        public bool useDevBuild = true;
        public bool cleanBuild = false;
        public bool appBundle = false;

        [Header("Android Settings")]
        public PlatformMarketType marketType = PlatformMarketType.PlayStore;
        public string playStorePackageName = "com.company.game";
        public string oneStorePackageName = "com.company.game.onestore";
        public int bundleNumber = 1;

        [Header("Addressables Build")]
        public string addressablesProfileName = "Default";
        public string remoteLabelName = "Remote";
        public string jsonLabelName = "JsonData";
        public string messagePackLabelName = "MessagePackData";
        public string incorrectAddressableLogFolder = "Logs";

        [Header("FTP Settings")]
        public string ftpHost = "";
        public string ftpPath = "";
        public string ftpUserName = "";
        public string ftpPassword = "";

        [Header("Excel Output Folders")]
        public string binaryOutputFolder = "Assets/GameResources/MessagePackBinary";
        public string jsonOutputFolder = "Assets/GameResources/MessagePackJson";

        public string GetApplicationIdentifier(PlatformMarketType targetMarket)
        {
            return targetMarket switch
            {
                PlatformMarketType.OneStore => oneStorePackageName,
                _ => playStorePackageName
            };
        }
    }
}
