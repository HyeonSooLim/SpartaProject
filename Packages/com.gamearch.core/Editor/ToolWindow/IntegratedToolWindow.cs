using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using GameArch.Editor.UIToolkit;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GameArch.Editor
{
    public class IntegratedToolWindow : EditorWindow
    {
        private enum DrawForm
        {
            ProjectSetting,
            AutomationAddressable,
            AutomationBuild,
            SheetToDataTool,
            SpriteAtlasAutomation,
        }

        private static readonly string[] s_TabNames =
        {
            "프로젝트 세팅",
            "어드레서블",
            "빌드",
            "데이터 시트 자동화",
            "스프라이트 아틀라스 자동화"
        };

        private const string MenuItemPath = "Tools/GameArch/종합 툴 (Core)";

        private AutomationAddressableSetting _automationAddressableSetting;
        private IntegratedToolSetting _integratedToolSetting;
        private SheetImporterSettings _sheetImporterSettings;
        private SpriteAtlasAutomationSetting _spriteAtlasAutomationSetting;
        private string _lastAtlasCheckReport;

        [SerializeField] private List<Object> _incorrectAddressablePathObjects = new();

        private DrawForm _curDrawForm = DrawForm.AutomationBuild;
        private Button _currentActiveButton;
        private VisualElement _rightPanel;
        private ListView _leftNavList;
        private ListView _sheetListView;

        private readonly Color _activeButtonColor = new(0.22f, 0.35f, 0.55f);
        private readonly Color _inactiveButtonColor = new(0.28f, 0.28f, 0.28f);

        private readonly List<SheetSelectionItem> _sheetItems = new();

        private sealed class SheetSelectionItem
        {
            public string Name;
            public string DirectoryPath;
            public bool IsSelected;
        }

        [MenuItem(MenuItemPath)]
        public static void ShowWindow()
        {
            var wnd = GetWindow<IntegratedToolWindow>();
            wnd.titleContent = new GUIContent("GameArch 종합툴");
            wnd.minSize = new Vector2(720, 500);
        }

        public void CreateGUI()
        {
            LoadSettings();

            var splitView = new TwoPaneSplitView(0, 160, TwoPaneSplitViewOrientation.Horizontal);
            rootVisualElement.Add(splitView);

            BuildLeftNavigation();
            splitView.Add(_leftNavList);

            _rightPanel = new VisualElement();
            _rightPanel.style.paddingLeft = 10;
            _rightPanel.style.paddingRight = 10;
            _rightPanel.style.paddingTop = 10;
            splitView.Add(_rightPanel);

            DrawRightPanel();
        }

        private void LoadSettings()
        {
            _automationAddressableSetting ??= EditorToolHelper.FindAsset<AutomationAddressableSetting>();
            _integratedToolSetting ??= EditorToolHelper.FindAsset<IntegratedToolSetting>();
            _sheetImporterSettings ??= EditorToolHelper.FindAsset<SheetImporterSettings>();
            _spriteAtlasAutomationSetting ??= EditorToolHelper.FindAsset<SpriteAtlasAutomationSetting>();
        }

        private void BuildLeftNavigation()
        {
            _leftNavList = new ListView
            {
                fixedItemHeight = 42,
                itemsSource = s_TabNames,
                makeItem = () => new Button(),
                bindItem = (element, index) =>
                {
                    var btn = (Button)element;
                    btn.text = s_TabNames[index];
                    bool isActive = index == (int)_curDrawForm;
                    btn.style.backgroundColor = isActive ? _activeButtonColor : _inactiveButtonColor;
                    if (isActive) _currentActiveButton = btn;

                    btn.clicked += () =>
                    {
                        if (_currentActiveButton != null)
                            _currentActiveButton.style.backgroundColor = _inactiveButtonColor;
                        _currentActiveButton = btn;
                        _currentActiveButton.style.backgroundColor = _activeButtonColor;
                        _curDrawForm = (DrawForm)index;
                        DrawRightPanel();
                    };
                }
            };
        }

        public void Refresh() => DrawRightPanel();

        private void DrawRightPanel()
        {
            _rightPanel.Clear();
            switch (_curDrawForm)
            {
                case DrawForm.ProjectSetting:
                    DrawProjectSettingPanel();
                    break;
                case DrawForm.AutomationAddressable:
                    DrawAutomationAddressablePanel();
                    break;
                case DrawForm.AutomationBuild:
                    DrawAutomationBuildPanel();
                    break;
                case DrawForm.SheetToDataTool:
                    DrawSheetToDataPanel();
                    break;
                case DrawForm.SpriteAtlasAutomation:
                    DrawSpriteAtlasAutomationPanel();
                    break;
            }
        }

        #region Project Settings

        private void DrawProjectSettingPanel()
        {
            var scroll = new ScrollView();
            _rightPanel.Add(scroll);

            AddPrefIntField(scroll, EditorToolPrefKeys.TargetFrameRate, 60, "타겟 프레임");
            scroll.Add(UtilityUIElement.CreateObjectField(_integratedToolSetting, "Integrated Tool Setting", evt =>
            {
                _integratedToolSetting = evt.newValue as IntegratedToolSetting;
            }));
            scroll.Add(UtilityUIElement.CreateObjectField(_sheetImporterSettings, "Sheet Importer Settings", evt =>
            {
                _sheetImporterSettings = evt.newValue as SheetImporterSettings;
            }));
            scroll.Add(UtilityUIElement.CreateObjectField(_automationAddressableSetting, "Addressable Automation Setting", evt =>
            {
                _automationAddressableSetting = evt.newValue as AutomationAddressableSetting;
            }));
            scroll.Add(UtilityUIElement.CreateObjectField(_spriteAtlasAutomationSetting, "Sprite Atlas Automation Setting", evt =>
            {
                _spriteAtlasAutomationSetting = evt.newValue as SpriteAtlasAutomationSetting;
            }));

            AddSectionHeader(scroll, "Play Mode 부트 씬 설정");
            scroll.Add(UtilityUIElement.CreateToggle(PlayModeBootSceneSetter.IsEnabled, "항상 지정 Boot 씬부터 플레이", evt =>
            {
                PlayModeBootSceneSetter.IsEnabled = evt.newValue;
            }));
            var currentBootScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(PlayModeBootSceneSetter.BootScenePath);
            scroll.Add(UtilityUIElement.CreateObjectField(currentBootScene, "Boot Scene 에셋", evt =>
            {
                if (evt.newValue is SceneAsset sceneAsset)
                    PlayModeBootSceneSetter.BootScenePath = AssetDatabase.GetAssetPath(sceneAsset);
                else if (evt.newValue == null)
                    PlayModeBootSceneSetter.BootScenePath = string.Empty;
            }));

            AddSectionHeader(scroll, "서드파티(NuGet) 스크립팅 심볼 관리");
            bool miniExcelChecked = DefineSymbolEditor.IsSymbolAlreadyDefined("GAMEARCH_MINIEXCEL");
            bool messagePackChecked = DefineSymbolEditor.IsSymbolAlreadyDefined("GAMEARCH_MESSAGEPACK");

            var miniExcelToggle = UtilityUIElement.CreateToggle(miniExcelChecked, "GAMEARCH_MINIEXCEL (MiniExcel 엑셀 시트 변환)", evt =>
            {
                miniExcelChecked = evt.newValue;
            });
            var messagePackToggle = UtilityUIElement.CreateToggle(messagePackChecked, "GAMEARCH_MESSAGEPACK (MessagePack 바이너리 데이터)", evt =>
            {
                messagePackChecked = evt.newValue;
            });
            scroll.Add(miniExcelToggle);
            scroll.Add(messagePackToggle);
            scroll.Add(UtilityUIElement.CreateButton("심볼 적용 (Scripting Define Symbols)", () =>
            {
                bool changed = DefineSymbolEditor.SetDefineSymbols(new[]
                {
                    ("GAMEARCH_MINIEXCEL", miniExcelToggle.value),
                    ("GAMEARCH_MESSAGEPACK", messagePackToggle.value)
                });
                if (!changed)
                    Debug.Log("[IntegratedToolWindow] 변경된 심볼이 없습니다.");
                else
                    Debug.Log("[IntegratedToolWindow] 심볼이 적용되었습니다. 컴파일 완료 후 반영됩니다.");
            }));

            AddSectionHeader(scroll, "마스터 데이터 로드 모드");
#if GAMEARCH_MESSAGEPACK
            bool useJsonInEditor = GameArch.Utilities.DeviceRepository.LoadBool("GameArch_UseJsonData", defaultValue: true);
            scroll.Add(UtilityUIElement.CreateToggle(useJsonInEditor, "에디터에서 JSON 데이터 로드 사용 (UseJsonData)", evt =>
            {
                GameArch.Utilities.DeviceRepository.SaveBool("GameArch_UseJsonData", evt.newValue);
            }));
            scroll.Add(UtilityUIElement.CreateLabel("※ 실기(Non-Editor) 빌드에서는 GAMEARCH_MESSAGEPACK 활성 시 자동으로 MessagePack(.bytes)을 로드합니다."));
#else
            scroll.Add(UtilityUIElement.CreateLabel("[안내] GAMEARCH_MESSAGEPACK 심볼 비활성 상태입니다. 에디터·실기 모두 JSON으로 로드됩니다."));
#endif
        }

        private static void AddSectionHeader(VisualElement parent, string title)
        {
            var label = UtilityUIElement.CreateLabel(title);
            label.style.marginTop = 14;
            label.style.marginBottom = 4;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            parent.Add(label);
        }

        #endregion

        #region Build Panel

        private void DrawAutomationBuildPanel()
        {
            var scroll = new ScrollView();
            _rightPanel.Add(scroll);

            if (_integratedToolSetting == null)
            {
                scroll.Add(UtilityUIElement.CreateLabel("IntegratedToolSetting 에셋이 필요합니다. Project 창에서 Create > GameArch > Editor > Integrated Tool Setting 으로 생성 후 할당해 주세요."));
                scroll.Add(UtilityUIElement.CreateObjectField(_integratedToolSetting, "Integrated Tool Setting", evt =>
                {
                    _integratedToolSetting = evt.newValue as IntegratedToolSetting;
                    Refresh();
                }));
                return;
            }

            AddPrefTextField(scroll, EditorToolPrefKeys.BuildVersion, _integratedToolSetting.defaultVersion, "버전");
            AddPrefTextField(scroll, EditorToolPrefKeys.BuildOutputPath, _integratedToolSetting.buildPath, "빌드 Output 경로");
            AddPrefTextField(scroll, EditorToolPrefKeys.BuildName, _integratedToolSetting.fileName, "어플 이름");
            AddPrefToggle(scroll, EditorToolPrefKeys.BuildDevMode, _integratedToolSetting.useDevBuild, "개발자 빌드");
            AddPrefToggle(scroll, EditorToolPrefKeys.BuildCleanBuild, _integratedToolSetting.cleanBuild, "클린 빌드");

            scroll.Add(UtilityUIElement.CreateToggle(DefineSymbolEditor.IsSymbolAlreadyDefined("QA_BUILD"), "QA 빌드 (QA_BUILD 심볼)", evt =>
            {
                if (evt.newValue) DefineSymbolEditor.AddDefineSymbol("QA_BUILD");
                else DefineSymbolEditor.RemoveDefineSymbol("QA_BUILD");
            }));

            AddPrefIntField(scroll, EditorToolPrefKeys.BuildBundleNumber, _integratedToolSetting.bundleNumber, "Android 번들 버전 코드");
            AddPrefToggle(scroll, EditorToolPrefKeys.BuildAppBundle, _integratedToolSetting.appBundle, "Android App Bundle (.aab)");

            string savedMarket = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildMarketType, _integratedToolSetting.marketType.ToString());
            if (!Enum.TryParse(savedMarket, out PlatformMarketType currentMarket))
                currentMarket = _integratedToolSetting.marketType;

            scroll.Add(UtilityUIElement.CreateEnumField(currentMarket, "마켓 타입", evt =>
            {
                EditorPrefsStore.SetString(EditorToolPrefKeys.BuildMarketType, evt.newValue.ToString());
            }));

#if GAMEARCH_ADDRESSABLES
            scroll.Add(UtilityUIElement.CreateButton("어드레서블 빌드 (리소스)", OnClickResourceBuild));
#else
            scroll.Add(UtilityUIElement.CreateLabel("[안내] com.unity.addressables 패키지를 설치하면 어드레서블 빌드 기능이 활성화됩니다."));
#endif

            scroll.Add(UtilityUIElement.CreateButton("빌드 시작", OnClickStartBuild));
#if GAMEARCH_ADDRESSABLES
            scroll.Add(UtilityUIElement.CreateButton("리소스 + 앱 함께 빌드", OnClickBuildAndResource));
#endif
            scroll.Add(UtilityUIElement.CreateButton("빌드 경로 탐색기 열기", () =>
            {
                string outputPath = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildOutputPath, _integratedToolSetting.buildPath);
                if (!Directory.Exists(outputPath))
                    Directory.CreateDirectory(outputPath);
                Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(outputPath), UseShellExecute = true });
            }));
        }

#if GAMEARCH_ADDRESSABLES
        private void OnClickResourceBuild()
        {
            string version = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildVersion, _integratedToolSetting.defaultVersion);
            Builder.BuildAddressables(version, _integratedToolSetting.addressablesProfileName);
        }

        private void OnClickBuildAndResource()
        {
            string version = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildVersion, _integratedToolSetting.defaultVersion);
            if (Builder.BuildAddressables(version, _integratedToolSetting.addressablesProfileName))
            {
                ExecuteBuild(version);
            }
        }
#endif

        private void OnClickStartBuild()
        {
            string version = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildVersion, _integratedToolSetting.defaultVersion);
            ExecuteBuild(version);
        }

        private void ExecuteBuild(string version)
        {
            int bundleCode = EditorPrefsStore.GetInt(EditorToolPrefKeys.BuildBundleNumber, _integratedToolSetting.bundleNumber);
            string outputPath = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildOutputPath, _integratedToolSetting.buildPath);
            string appName = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildName, _integratedToolSetting.fileName);
            bool devMode = EditorPrefsStore.GetBool(EditorToolPrefKeys.BuildDevMode, _integratedToolSetting.useDevBuild);
            bool cleanBuild = EditorPrefsStore.GetBool(EditorToolPrefKeys.BuildCleanBuild, _integratedToolSetting.cleanBuild);
            bool appBundle = EditorPrefsStore.GetBool(EditorToolPrefKeys.BuildAppBundle, _integratedToolSetting.appBundle);

            string marketStr = EditorPrefsStore.GetString(EditorToolPrefKeys.BuildMarketType, _integratedToolSetting.marketType.ToString());
            if (!Enum.TryParse(marketStr, out PlatformMarketType market))
                market = _integratedToolSetting.marketType;

#if UNITY_ANDROID
            Builder.BuildAndroid(
                version, bundleCode, outputPath, appName,
                _integratedToolSetting.GetApplicationIdentifier(market),
                devMode, cleanBuild, appBundle, market);
#elif UNITY_IOS
            Builder.BuildIOS(version, outputPath, devMode, cleanBuild);
#else
            Builder.BuildStandalone(EditorUserBuildSettings.activeBuildTarget, version, outputPath, appName + ".exe", devMode, cleanBuild);
#endif
        }

        #endregion

        #region Addressables Panel

        private void DrawAutomationAddressablePanel()
        {
            var scroll = new ScrollView();
            _rightPanel.Add(scroll);

#if !GAMEARCH_ADDRESSABLES
            scroll.Add(UtilityUIElement.CreateLabel("[안내] com.unity.addressables 패키지가 설치되어 있지 않습니다."));
            return;
#else
            scroll.Add(UtilityUIElement.CreateObjectField(_automationAddressableSetting, "자동화 세팅", evt =>
            {
                _automationAddressableSetting = evt.newValue as AutomationAddressableSetting;
                Refresh();
            }));

            if (_automationAddressableSetting == null)
            {
                scroll.Add(UtilityUIElement.CreateLabel("Create > GameArch > Editor > Automation Addressable Setting 으로 에셋을 생성해 주세요."));
                return;
            }

            AddPrefToggle(scroll, EditorToolPrefKeys.AutoAddressableGrouping, true, "어드레서블 그룹 자동 생성");
            AddPrefToggle(scroll, EditorToolPrefKeys.AutoAddressableAsset, true, "어드레서블 자동 등록");
            AddPrefToggle(scroll, EditorToolPrefKeys.AutoAddressableLabel, true, "어드레서블 레이블 자동 설정");
            AddPrefToggle(scroll, EditorToolPrefKeys.AutoAddressableSchema, true, "어드레서블 스키마 자동 설정");

            scroll.Add(UtilityUIElement.CreateButton("어드레서블 자동화 실행", OnClickAutoAddressable));
            scroll.Add(UtilityUIElement.CreateButton("어드레서블 그룹 이름순 정렬", OnClickSortAddressableGroups));
            scroll.Add(UtilityUIElement.CreateButton("Remote 레이블 그룹에 CacheClearBehavior 적용", () =>
            {
                string remoteLabel = _integratedToolSetting != null ? _integratedToolSetting.remoteLabelName : "Remote";
                AddressableHelper.ApplyCacheClearBehaviorToRemoteGroups(remoteLabel);
            }));

            if (_incorrectAddressablePathObjects.Count > 0)
            {
                scroll.Add(UtilityUIElement.CreateButton($"주소 불일치 목록 클리어 ({_incorrectAddressablePathObjects.Count}개)", () =>
                {
                    _incorrectAddressablePathObjects.Clear();
                    Refresh();
                }));
                var propField = UtilityUIElement.CreatePropertyField(this, "경로 불일치 에셋", nameof(_incorrectAddressablePathObjects));
                if (propField != null) scroll.Add(propField);
            }
#endif
        }

#if GAMEARCH_ADDRESSABLES
        private void OnClickSortAddressableGroups()
        {
            _automationAddressableSetting.CustomPathData.Sort((x, y) => string.Compare(x.GroupName, y.GroupName, StringComparison.Ordinal));
            EditorUtility.SetDirty(_automationAddressableSetting);
            AssetDatabase.SaveAssets();
            Refresh();
        }

        private void OnClickAutoAddressable()
        {
            _incorrectAddressablePathObjects.Clear();
            string remoteLabel = _integratedToolSetting != null ? _integratedToolSetting.remoteLabelName : "Remote";

            using var automation = new AddressableAutomation(_automationAddressableSetting, remoteLabel);
            automation.RunAutomation();
            _incorrectAddressablePathObjects.AddRange(automation.GetIncorrectPathObjects());

            WriteIncorrectAddressableLog();
            Refresh();
        }

        private void WriteIncorrectAddressableLog()
        {
            if (_incorrectAddressablePathObjects.Count == 0) return;

            var sb = new StringBuilder();
            for (int i = 0; i < _incorrectAddressablePathObjects.Count; i++)
            {
                var obj = _incorrectAddressablePathObjects[i];
                if (obj == null) continue;
                sb.AppendLine($"파일 이름: {obj.name}");
                sb.AppendLine($"파일 경로: {AssetDatabase.GetAssetPath(obj)}");
                sb.AppendLine($"어드 경로: {obj.GetAddressableAssetPath()}");
                sb.AppendLine();
            }

            string projectRoot = Path.GetDirectoryName(Application.dataPath) ?? Application.dataPath;
            string logSubFolder = (_integratedToolSetting != null && !string.IsNullOrWhiteSpace(_integratedToolSetting.incorrectAddressableLogFolder))
                ? _integratedToolSetting.incorrectAddressableLogFolder
                : "Logs";

            string logDir = Path.Combine(projectRoot, logSubFolder);
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "IncorrectAddressablePathLog.txt");

            File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[IntegratedToolWindow] 경로 불일치 로그 저장 완료: {logPath}");
        }
#endif

        #endregion

        #region Sheet To Data Panel

        private void DrawSheetToDataPanel()
        {
            if (_sheetImporterSettings == null)
            {
                _rightPanel.Add(UtilityUIElement.CreateLabel("SheetImporterSettings 에셋이 필요합니다. Create > GameArch > Editor > Sheet Importer Settings 로 생성 후 할당해 주세요."));
                _rightPanel.Add(UtilityUIElement.CreateObjectField(_sheetImporterSettings, "Sheet Importer Settings", evt =>
                {
                    _sheetImporterSettings = evt.newValue as SheetImporterSettings;
                    Refresh();
                }));
                return;
            }

            var splitView = new SplitView { fixedPaneInitialDimension = 380 };
            var leftPanel = new VisualElement();
            var rightPanel = new VisualElement();
            splitView.Add(leftPanel);
            splitView.Add(rightPanel);
            _rightPanel.Add(splitView);

            leftPanel.Add(UtilityUIElement.CreateLabel("로컬 Excel(.xlsx) 파일을 [DataTable] 기반 MessagePack(.bytes) / JSON(.json) 에셋으로 변환합니다.\n"));

            // Fixed: properly bind and persist changes to SheetImporterSettings
            leftPanel.Add(UtilityUIElement.CreateTextField(_sheetImporterSettings.localExcelPath, "로컬 엑셀 폴더 경로", evt =>
            {
                _sheetImporterSettings.localExcelPath = evt.newValue;
                EditorUtility.SetDirty(_sheetImporterSettings);
                ReloadExcelFileList();
            }));

            leftPanel.Add(UtilityUIElement.CreateTextField(_sheetImporterSettings.jsonPath, "JSON 출력 경로", evt =>
            {
                _sheetImporterSettings.jsonPath = evt.newValue;
                EditorUtility.SetDirty(_sheetImporterSettings);
            }));

            leftPanel.Add(UtilityUIElement.CreateTextField(_sheetImporterSettings.messagePackPath, "MessagePack 출력 경로", evt =>
            {
                _sheetImporterSettings.messagePackPath = evt.newValue;
                EditorUtility.SetDirty(_sheetImporterSettings);
            }));

            leftPanel.Add(UtilityUIElement.CreateButton("전체 선택", () => SetAllSheetsSelected(true)));
            leftPanel.Add(UtilityUIElement.CreateButton("전체 해제", () => SetAllSheetsSelected(false)));
            leftPanel.Add(UtilityUIElement.CreateButton("선택된 시트 변환 (Bytes / JSON)", ExportSelectedSheets));
            leftPanel.Add(UtilityUIElement.CreateButton("시트 폴더 탐색기 열기", () =>
            {
                if (Directory.Exists(_sheetImporterSettings.localExcelPath))
                {
                    Process.Start(new ProcessStartInfo { FileName = Path.GetFullPath(_sheetImporterSettings.localExcelPath), UseShellExecute = true });
                }
            }));

            _sheetListView = new ListView
            {
                fixedItemHeight = 22,
                itemsSource = _sheetItems,
                makeItem = () =>
                {
                    var toggle = new Toggle();
                    toggle.RegisterValueChangedCallback(evt =>
                    {
                        if (toggle.userData is int idx && idx >= 0 && idx < _sheetItems.Count)
                            _sheetItems[idx].IsSelected = evt.newValue;
                    });
                    return toggle;
                },
                bindItem = (e, i) =>
                {
                    var toggle = (Toggle)e;
                    toggle.userData = i;
                    toggle.label = _sheetItems[i].Name;
                    toggle.SetValueWithoutNotify(_sheetItems[i].IsSelected);
                }
            };

            rightPanel.Add(_sheetListView);
            ReloadExcelFileList();
        }

        private void ReloadExcelFileList()
        {
            _sheetItems.Clear();
            string path = _sheetImporterSettings.localExcelPath;
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                foreach (var file in new DirectoryInfo(path).GetFiles("*.xlsx"))
                {
                    if (file.Name.StartsWith("~$")) continue; // Skip Excel lock files
                    _sheetItems.Add(new SheetSelectionItem
                    {
                        Name = Path.GetFileNameWithoutExtension(file.Name),
                        DirectoryPath = path,
                        IsSelected = false
                    });
                }
            }

            _sheetListView?.RefreshItems();
        }

        private void SetAllSheetsSelected(bool selected)
        {
            for (int i = 0; i < _sheetItems.Count; i++)
                _sheetItems[i].IsSelected = selected;
            _sheetListView?.RefreshItems();
        }

        private void ExportSelectedSheets()
        {
            var selectedPaths = new List<string>();
            foreach (var item in _sheetItems)
            {
                if (item.IsSelected)
                    selectedPaths.Add(Path.Combine(item.DirectoryPath, item.Name + ".xlsx"));
            }

            if (selectedPaths.Count == 0)
            {
                EditorUtility.DisplayDialog("안내", "변환할 시트를 하나 이상 선택해 주세요.", "확인");
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Sheet Exporter", "엑셀 데이터를 변환 중입니다...", 0.5f);
                var createdPaths = SheetExporter.ExportExcelFiles(
                    selectedPaths,
                    _sheetImporterSettings.messagePackPath,
                    _sheetImporterSettings.jsonPath);

#if GAMEARCH_ADDRESSABLES
                RegisterExportedAssetsToAddressables(createdPaths);
#endif
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

#if GAMEARCH_ADDRESSABLES
        private void RegisterExportedAssetsToAddressables(List<string> assetPaths)
        {
            if (assetPaths == null || assetPaths.Count == 0) return;

            string remoteLabel = _integratedToolSetting != null ? _integratedToolSetting.remoteLabelName : "Remote";
            string jsonLabel = _integratedToolSetting != null ? _integratedToolSetting.jsonLabelName : "JsonData";
            string mpLabel = _integratedToolSetting != null ? _integratedToolSetting.messagePackLabelName : "MessagePackData";

            foreach (var assetPath in assetPaths)
            {
                bool isJson = assetPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
                string groupName = isJson ? jsonLabel : mpLabel;

                var obj = AssetDatabase.LoadAssetAtPath<Object>(assetPath);
                if (obj == null) continue;

                var entry = AddressableHelper.CreateAssetEntry(obj, groupName);
                if (entry != null)
                {
                    entry.SetLabel(remoteLabel, true, true);
                    entry.SetLabel(groupName, true, true);
                }
            }
        }
#endif

        #endregion

        #region Sprite Atlas Automation Panel

        private void DrawSpriteAtlasAutomationPanel()
        {
            var scroll = new ScrollView();
            _rightPanel.Add(scroll);

            scroll.Add(UtilityUIElement.CreateLabel("폴더·프리팹·스프라이트를 드래그 앤 드롭으로 지정해 SpriteAtlas V2(.spriteatlasv2) 생성 및 어드레서블 그룹 등록을 수동 실행합니다."));

            scroll.Add(UtilityUIElement.CreateObjectField(_spriteAtlasAutomationSetting, "아틀라스 자동화 세팅", evt =>
            {
                _spriteAtlasAutomationSetting = evt.newValue as SpriteAtlasAutomationSetting;
                Refresh();
            }));

            if (_spriteAtlasAutomationSetting == null)
            {
                scroll.Add(UtilityUIElement.CreateLabel("SpriteAtlasAutomationSetting 에셋이 필요합니다. 아래 버튼으로 생성하거나 기존 에셋을 할당해 주세요."));
                scroll.Add(UtilityUIElement.CreateButton("새 설정 에셋 생성", () =>
                {
                    string savePath = EditorUtility.SaveFilePanelInProject(
                        "Create SpriteAtlasAutomationSetting",
                        "SpriteAtlasAutomationSetting",
                        "asset",
                        "저장할 위치를 선택하세요.");
                    if (string.IsNullOrEmpty(savePath))
                        return;

                    var created = CreateInstance<SpriteAtlasAutomationSetting>();
                    AssetDatabase.CreateAsset(created, savePath);
                    AssetDatabase.SaveAssets();
                    _spriteAtlasAutomationSetting = created;
                    Refresh();
                }));
                return;
            }

            var serializedSetting = new SerializedObject(_spriteAtlasAutomationSetting);
            var recipesProp = serializedSetting.FindProperty("recipes");
            if (recipesProp != null)
            {
                var recipesField = new PropertyField(recipesProp, "아틀라스 레시피 목록");
                recipesField.Bind(serializedSetting);
                scroll.Add(recipesField);
            }

            scroll.Add(UtilityUIElement.CreateButton("전체 아틀라스 생성 및 어드레서블 등록", () =>
            {
                SpriteAtlasAutomationService.GenerateAll(_spriteAtlasAutomationSetting);
            }));

#if GAMEARCH_ADDRESSABLES
            scroll.Add(UtilityUIElement.CreateButton("어드레서블 중복 번들 검사 (CheckBundleDupeDependencies)", () =>
            {
                _lastAtlasCheckReport = SpriteAtlasAutomationService.RunDuplicateBundleCheck();
                Refresh();
            }));

            if (!string.IsNullOrEmpty(_lastAtlasCheckReport))
            {
                var reportLabel = UtilityUIElement.CreateLabel(_lastAtlasCheckReport);
                reportLabel.style.marginTop = 6;
                scroll.Add(reportLabel);
            }
#endif
        }

        #endregion

        #region Pref UI Helpers

        private static void AddPrefToggle(VisualElement parent, string prefKey, bool defaultVal, string label)
        {
            bool current = EditorPrefsStore.GetBool(prefKey, defaultVal);
            parent.Add(UtilityUIElement.CreateToggle(current, label, evt => EditorPrefsStore.SetBool(prefKey, evt.newValue)));
        }

        private static void AddPrefTextField(VisualElement parent, string prefKey, string defaultVal, string label)
        {
            string current = EditorPrefsStore.GetString(prefKey, defaultVal);
            parent.Add(UtilityUIElement.CreateTextField(current, label, evt => EditorPrefsStore.SetString(prefKey, evt.newValue)));
        }

        private static void AddPrefIntField(VisualElement parent, string prefKey, int defaultVal, string label)
        {
            int current = EditorPrefsStore.GetInt(prefKey, defaultVal);
            parent.Add(UtilityUIElement.CreateIntegerField(current, label, evt => EditorPrefsStore.SetInt(prefKey, evt.newValue)));
        }

        #endregion
    }
}
