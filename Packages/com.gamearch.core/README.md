# GameArch Core (`com.gamearch.core`)

경량 `SingleData` / `GroupedData` (옵션 1: MasterMemory 비의존) 기반의 범용 Unity 아키텍처 UPM 패키지입니다.

## 포함된 모듈
- **EventBus (`GameArch.EventBus`)**: `EventManager`, `EventPool<T>` (Domain Reload Disabled 안전, 중복 반환 방지, `Broadcast` 시 `Reset()` 보장)
- **Utilities (`GameArch.Utilities`)**: `DeviceRepository` (`PlayerPrefs` 래퍼, `LoadFloat` 버그 수정, 문자열/제네릭 Enum 키 지원), `CoreLogger`
- **Pool (`GameArch.Pool`)**: `ResourcePool` (`IDisposable`, 핸들 중복 로드 누수 수정, `IEquatable<Key>` 제로 박싱)
- **Data (`GameArch.Data`)**: `[DataTable]`, `[TablePrimaryKey]`, `SingleData`, `GroupedData`, `BaseDataManager`
- **Editor (`GameArch.Editor`)**: `IntegratedToolWindow`, `Builder` (FTP 바이너리 수정), `AddressableAutomation`, `SheetExporter`, `TableConverter`, `DefineSymbolEditor` (Unity 6 `NamedBuildTarget`), `CheckAssetInvalid` (설정 기반)

## 다른 프로젝트에 설치하기
1. **Git URL로 설치 (추천)**: 이 폴더를 별도 Git 저장소로 푸시한 뒤, Unity Package Manager → `+` → `Add package from git URL...`
2. **로컬 경로로 설치**: Package Manager → `+` → `Add package from disk...` → `package.json` 선택
3. **Tarball(`.tgz`) 배포**: 패키지 폴더에서 `npm pack` 실행 후 생성된 `.tgz`를 `Add package from tarball...`로 설치

## 선택적 의존성 (`versionDefines` 자동 활성화)
아래 패키지가 설치되어 있으면 해당 기능이 자동으로 컴파일됩니다(미설치 시에도 컴파일 에러 없음):
- `com.unity.addressables` → `GAMEARCH_ADDRESSABLES`
- `com.cysharp.unitask` → `GAMEARCH_UNITASK`
- `com.unity.nuget.newtonsoft-json` → `GAMEARCH_NEWTONSOFT_JSON`
- `com.neuecc.messagepack` → `GAMEARCH_MESSAGEPACK`
- **MiniExcel** (DLL 또는 NuGetForUnity 설치 시) → Player Settings에 `GAMEARCH_MINIEXCEL` 심볼 추가
