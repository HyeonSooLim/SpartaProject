using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameArch.Editor
{
    [CreateAssetMenu(fileName = "SheetImporterSettings", menuName = "GameArch/Editor/Sheet Importer Settings")]
    public class SheetImporterSettings : ScriptableObject
    {
        [Serializable]
        public class SheetPathData
        {
            public string Name = "SheetName";
            public string Address = "";

            public SheetPathData(string name, string address)
            {
                Name = name;
                Address = address;
            }
        }

        public string jsonPath = "Assets/GameResources/MessagePackJson";
        public string messagePackPath = "Assets/GameResources/MessagePackBinary";
        public string localExcelPath = "";

        public List<SheetPathData> sheetPathData = new();
    }
}
