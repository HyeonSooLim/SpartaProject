# 개발 계획서: 용사라구요? 제가요?

> **문서 경로**: `Assets/Plan/master.md`  
> **최종 수정일**: 2026-11-28  
> **프로젝트**: `SpartaProject` (Unity `6000.3.29f1` / URP 2D)

---

## 1. 프로젝트 개요

| 항목 | 내용 |
| :--- | :--- |
| **제목** | **용사라구요? 제가요?** |
| **주제** | 몰려드는 몬스터 웨이브를 동료와 함께 무찌르자 |
| **장르** | 2D 방치형(Idle) · 환생(Rebirth) · 3×3 진형 배치 RPG |
| **레퍼런스 게임** | 채굴할고양 ([Google Play](https://play.google.com/store/apps/details?id=com.TeamSparta.AutoMiner)) |
| **개발 환경** | Unity `6000.3.29f1`, URP 2D (`17.3.0`), uGUI (`2.0.0`), Input System (`1.20.1`) |
| **핵심 아키텍처** | `com.gamearch.core` (시트→JSON/Binary 데이터 파이프라인, `ResourcePool`, `EventBus`), `com.gamearch.mastermemory` (확장 옵션) |
| **사용 에셋** | UI: `Assets/GUIPackCartoon` (Cartoon GUI Pack) / 캐릭터·적: `Assets/PixelFantasy` / 이펙트: **pixelFX** ([patch-gg/pixelfx](https://github.com/patch-gg/pixelfx)) |

### 1.1 레퍼런스 대비 오리지널리티 (핵심 차별화)
레퍼런스 게임(*채굴할고양*)의 검증된 방치·강화·환생 코어 루프를 계승하되, 다음 요소로 오리지널리티를 부여한다.

| 구분 | 레퍼런스 (*채굴할고양*) | 본 프로젝트 (*용사라구요? 제가요?*) |
| :--- | :--- | :--- |
| **공격 수단** | 무기 슬롯 (플레이어 몸에서 모든 무기 발동) | **동료 슬롯** (동료 캐릭터가 필드에 직접 출현하여 각자 위치에서 공격) |
| **배치 전략** | 없음 (단일 발사 원점) | **3×3 진형 배치 UI** (중앙 플레이어 고정, 8칸에 동료 배치·이동·교체) |
| **패시브/성장** | 무기별 고유/공통 패시브 + 플레이어 무기 슬롯/추가 피해 | **동료별** 고유/공통 패시브 + 플레이어 **동료 슬롯 추가** / **추가 피해** |
| **스테이지 목표** | 모든 벽돌 부수기 | 배치된 **모든 몬스터 전멸** (몬스터는 공격 기능 없이 지정 대형·간격으로 배치) |

---

## 2. 핵심 코어 루프

```text
[스테이지 몬스터 배치]
        │
        ▼
[플레이어 + 동료 자동 공격 (3×3 진형 위치 기반)]
        │
        ├──► 몬스터 처치 → 골드 획득 (미접속 시 오프라인 보상 공식 적용)
        │         │
        │         ▼
        │    [골드 강화] 동료 레벨업 / 추가 동료 슬롯 오픈 (랜덤 2종 중 1종 선택)
        │         │
        │         ▼
        │    [진형 편집] 3×3 UI에서 동료 위치 이동/교체로 사거리·범위 최적화
        │
        ├──► 스테이지 모든 몬스터 전멸 → 다음 스테이지 이동 (1-1 → 1-2 → 1-3 ...)
        │
        ▼
[특정 스테이지 도달 (예: 1-3)] → [환생 실행]
        │
        ├──► 이번 회차 총 획득 골드 비례 '환생 포인트' 획득
        ├──► 런 상태 초기화 (스테이지 1-1, 골드 0, 동료 Lv.1, 기본 1개만 유지)
        └──► [영구 강화] 환생 포인트로 동료/플레이어 패시브 개방 & 레벨업 → 더 빠른 돌파
```

---

## 3. 상세 게임 시스템 설계

### 3.1 전투 및 자동 공격 시스템
- **자동 공격**: 플레이어와 모든 배치 동료는 별도 조작 없이 각자의 쿨타임에 따라 자동으로 공격을 발동한다.
- **동료별 차별화 스펙**: 각 동료는 기존 레퍼런스의 '무기' 역할을 수행하며 아래 속성이 상이하다.
  - 공격력(기본 피해량 및 레벨당 성장치 → DPS 결정)
  - 공격 쿨타임(공격 속도)
  - 사정거리(타겟 탐색 반경) 및 공격 범위(단일 / 관통 / 광역 AoE)
  - 투사체/스킬 이펙트 및 연출 (`AddressablesKey`로 `ResourcePool` 로드)
  - *예시 — 마법사*: 공격력이 높고 공격 범위와 사정거리가 넓으며 이펙트가 화려하지만 쿨타임이 김.
- **초기 구성**:
  - 게임 시작(및 환생 직후) 시 **기본 동료(또는 기본 공격 수단) 1개**만 보유.
  - 초기 해금 가능한 동료 슬롯 수는 **3개**이며, 플레이어 패시브 스킬로 확장 가능(3×3 진형 기준 플레이어 1칸 제외 최대 8슬롯까지 확장 가능하도록 설계).

### 3.2 동료 영입 및 3×3 진형 시스템
- **동료 추가 영입 (골드 소모)**:
  - 현재 해금 가능한 슬롯 한도 내에서 골드를 소모해 추가 동료를 영입할 수 있다.
  - 영입 시 **랜덤 동료 2종**이 제시되며, 플레이어는 그중 **1종만 선택**하여 슬롯에 편성한다.
- **3×3 진형 배치 UI**:
  - 플레이어(용사)를 중심으로 하는 **3×3 타일 그리드**로 구성한다.
  - **중앙 타일 `(1, 1)`은 플레이어 고정**으로 이동 및 교체가 불가능하다.
  - **터치 조작 규칙**:
    1. `빈칸 터치 → 동료 터치` 또는 `동료 터치 → 빈칸 터치`: 선택한 동료를 해당 빈칸으로 이동.
    2. `동료 터치 → 다른 동료 터치`: 두 동료의 진형 위치를 서로 교체(Swap).
  - **필드 연동**: 진형 UI에서의 좌표 `(row, col)`이 전투 필드의 실제 월드 오프셋에 1:1 매핑되어, 동료별 사정거리·공격 범위 효율에 직접 영향을 준다.

### 3.3 스테이지 및 몬스터 시스템
- **스테이지 구성**: `월드-스테이지` 형식 (`1-1`, `1-2`, `1-3`, …).
- **클리어 조건**: 스테이지에 배치된 **모든 몬스터를 전멸**시키면 즉시 다음 스테이지로 전환된다.
- **몬스터 특성**:
  - 레퍼런스의 벽돌과 동일하게 **공격 기능은 없다**.
  - 스테이지 시트 데이터에 정의된 **일정 모양(대형) 및 간격**으로 필드에 배치된다.
  - 체력(HP)과 처치 시 드랍 골드량을 가지며, 피격/처치 연출을 제공한다.

### 3.4 강화 및 패시브 스킬 시스템

#### A. 골드 강화 (회차 내 성장 · 환생 시 초기화)
1. **동료 레벨업**: 현재 보유·해금 상태인 동료의 레벨을 골드로 상승시켜 공격력 증가.
2. **추가 동료 영입**: 현재 최대 슬롯 수까지 골드로 동료 슬롯을 채움 (2종 랜덤 제시 → 1종 선택).

#### B. 환생 포인트 강화 (영구 성장 · 환생 시 유지)
모든 패시브 스킬은 **개방(Unlock) 이후에만 레벨업이 가능**하다.

1. **동료 패시브 스킬** (동료별로 개별 보유):
   - **고유 패시브 스킬 1종**: 해당 동료의 특성에 맞는 고유 효과 (예: 범위 증가, 다중 타격, 추가 폭발 등).
   - **공통 패시브 — 공격 속도**: 해당 동료의 공격 쿨타임 단축.
   - **공통 패시브 — 피해량**: 해당 동료의 공격력 배율 증가.
2. **플레이어 패시브 스킬**:
   - **동료 슬롯 추가**: 최대 편성 가능 동료 수 증가 (기본 3개 → 단계별 확장).
   - **추가 피해**: 모든 공격에 고정 피해 추가.

### 3.5 방치형(오프라인 보상) 시스템
- **미접속 시간 계산**: 앱 종료/백그라운드 진입 시각과 재접속 시각의 차이로 계산한다.
- **최대 시간 제한**: 오프라인 보상 누적 상한을 둔다 (기본값 **최대 4시간**, `GameBalanceConfigSO`로 조정 가능).
- **초기화 규칙**: 재접속하여 오프라인 보상을 정산/수령하면 누적 미접속 시간은 `0`으로 초기화된다.
- **재화 계산 공식**:
  - 직접 플레이하는 것보다 적은 골드를 얻도록 별도 공식을 사용한다.
  - 기본 방향: `오프라인 골드 = min(경과 시간(초), 최대 제한 시간) × (현재 파티 총 DPS 기반 초당 기대 골드 × 효율 계수(예: 0.5))`

### 3.6 환생(Rebirth) 및 초기화 규칙
- **해금 조건**: 특정 스테이지 도달 시 환생 가능 (레퍼런스 기준 `1-3` 스테이지, `GameBalanceConfigSO`로 조정 가능).
- **환생 포인트 지급**:
  - 환생 시에만 획득 가능.
  - 이번 회차(초기 또는 직전 환생 시점)부터 **획득한 총 누적 골드**에 일정 비례하여 환생 포인트 산출.
- **초기화 / 유지 테이블**:

| 항목 | 환생 시 처리 | 초기화 값 / 비고 |
| :--- | :--- | :--- |
| **스테이지** | 초기화 | `1-1` |
| **골드** | 초기화 | `0` |
| **이번 회차 누적 골드** | 초기화 | `0` (환생 포인트 계산 기준 리셋) |
| **동료 레벨** | 초기화 | `1` |
| **배치(보유) 동료** | 초기화 | 기본 1개만 유지 (진형도 기본 위치로 리셋) |
| **환생 포인트** | **유지** | 기존 보유량 + 신규 획득량 누적 |
| **보석** | **유지** | 상점용 재화 유지 |
| **환생 패시브 (동료/플레이어)** | **유지** | 개방 여부 및 레벨 영구 보존 |

### 3.7 재화 체계
1. **골드 (Gold)**: 몬스터 처치 및 오프라인 방치로 획득. 동료 레벨업 및 추가 동료 영입에 사용.
2. **환생 포인트 (Rebirth Point)**: 환생 실행 시 회차 누적 골드에 비례해 획득. 동료/플레이어 영구 패시브 개방 및 레벨업에 사용.
3. **보석 (Gem)**: 상점 이용 전용 재화 (환생 시 유지).

---

## 4. 기술 아키텍처 (`com.gamearch.core` 기반)

### 4.1 핵심 아키텍처 활용 전략

| 영역 | 사용 모듈 (`com.gamearch.core`) | 프로젝트 적용 방식 |
| :--- | :--- | :--- |
| **마스터 데이터** | `SheetExporter` → `BaseDataManager` (`SingleData` / `MultiData`) | **시트(`.xlsx`) 중심 관리**. 시트를 JSON(`.json`) 또는 MessagePack(`.bytes`) TextAsset으로 익스포트 후, Addressables 라벨(`JsonData` / `MessagePackData`)로 메모리 적재 |
| **전역 밸런스 상수** | `ScriptableObject` (`GameBalanceConfigSO`) | 테이블 행 데이터가 아닌 **전역 상수/공식 계수**(초기 슬롯 수, 환생 스테이지, 오프라인 최대 4시간, 효율 0.5 등)만 SO로 경량 관리 |
| **런타임 에셋 로드 & 풀링** | `GameObjectPool` / `AudioSourcePool` (내부 `ResourcePool` 캡슐화) | `ResourcePool`을 직접 외부에 노출하지 않고 풀 계층 내부에서만 1회 로드(`RefCount = 1`)·해제 관리. `Rent`/`Return` + `IPoolable` 기반으로 `Destroy` 및 `RefCount` 누수 방지 |
| **시스템 간 통신 & 연출 분리** | `GameArch.EventBus` (`EventManager`, `EventPool<T>`) | 전투/피격/처치/재화/스테이지/진형/환생 이벤트를 풀링된 `GameEvent`로 브로드캐스트 → `CombatVfxController`, 사운드, MVC Controller 등이 구독해 연출·UI 갱신 |
| **로컬 저장** | `GameArch.Utilities.DeviceRepository` (+ JSON 세이브) | 런 상태(`RunData`), 영구 메타 상태(`MetaData`), 오프라인 종료 시각(`lastSavedUtcTicks`) 저장/복구 |
| **UI 패턴** | **MVC (Model – View – Controller)** | Model(게임 상태/데이터) ↔ Controller(입력·이벤트 처리) ↔ View(`GUIPackCartoon` 기반 순수 uGUI 표시) 완전 분리 |

> [!IMPORTANT]
> **사전 패키지/심볼 체크 (`com.gamearch.core` 활성화 조건)**  
> `BaseDataManager`, `ResourcePool`, `SheetExporter`는 조건부 컴파일 심볼(`GAMEARCH_ADDRESSABLES`, `GAMEARCH_UNITASK`, `GAMEARCH_NEWTONSOFT_JSON`, `GAMEARCH_MESSAGEPACK`, `GAMEARCH_MINIEXCEL`)을 사용한다. Phase 1 시작 시 필요한 UPM 패키지(`Addressables`, `UniTask`, `Newtonsoft Json` 등) 설치 및 Scripting Define Symbols 설정을 먼저 확인한다.

### 4.2 시트 데이터 테이블 설계 (Excel `.xlsx` → JSON / Binary)
각 시트 이름은 `[DataTable("TableName")]`과 1:1 대응되며, `TableConverter`의 `/` 구분자 배열 파싱과 복합키(`[TablePrimaryKey]`)를 활용한다.

| 테이블명 (`[DataTable]`) | Primary Key | 주요 컬럼 | 비고 |
| :--- | :--- | :--- | :--- |
| **`CompanionData`** | `Id` (`int`) | `Name`, `Role`, `PrefabAddress`, `IconAddress`, `EffectAddress`, `BaseDamage`, `DamagePerLevel`, `Cooldown`, `AttackRange`, `AoeRadius`, `AttackType`, `UniquePassiveId`, `IsDefault` | `PixelFantasy` 프리팹 Addressables Key 참조 |
| **`MonsterData`** | `Id` (`int`) | `Name`, `PrefabAddress`, `BaseHp`, `GoldReward`, `Scale` | 공격 없음, 배치형 파괴 대상 |
| **`StageData`** | `StageId` (`int`, 예: `101` = 1-1) | `WorldIndex`, `StageIndex`, `PatternId`, `MonsterId`, `HpMultiplier`, `GoldMultiplier`, `NextStageId` | 스테이지별 몬스터/배율 정의 |
| **`StagePatternData`** | `PatternId` (`int`) + `SlotIndex` (`int`) | `OffsetX`, `OffsetY`, `MonsterOverrideId` | 몬스터 대형(격자·삼각형·원형 등) 좌표 정의 |
| **`CompanionPassiveData`** | `PassiveId` (`int`) | `CompanionId`, `PassiveType`(Unique/AtkSpeed/Damage), `UnlockCost`, `BaseLevelCost`, `CostGrowth`, `ValuePerLevel`, `MaxLevel`, `IconAddress`, `Description` | 개방 후 레벨업 규칙 반영 |
| **`PlayerPassiveData`** | `PassiveId` (`int`) | `PassiveType`(CompanionSlot/FlatDamage), `UnlockCost`, `BaseLevelCost`, `CostGrowth`, `ValuePerLevel`, `MaxLevel`, `IconAddress`, `Description` | 초기 3슬롯 확장 및 고정 추가 피해 |
| **`SlotUnlockCostData`** | `SlotNumber` (`int`) | `GoldCost` | 골드로 동료 슬롯 추가 영입 시 비용 |

- **`GameBalanceConfigSO` (유일한 핵심 ScriptableObject)**:
  - `initialMaxCompanionSlots = 3`
  - `maxGridCompanionSlots = 8` (3×3 중 중앙 플레이어 1칸 제외)
  - `rebirthUnlockStageId = 103` (`1-3`)
  - `offlineMaxSeconds = 14400` (4시간)
  - `offlineEfficiencyRatio = 0.5f`
  - `rebirthPointFormulaFactor` (누적 골드 → 환생 포인트 환산 계수)
  - `companionLevelUpCostBase`, `companionLevelUpCostGrowth`

### 4.3 주요 `EventBus` 이벤트 목록 (`GameEvent` 상속 + `EventPool<T>` 사용)
- `CompanionAttackedEvent` (동료 ID, 공격 타입, 시작/타겟 위치, `EffectAddress`, AoE 반경 — `CombatVfxController` 등 연출 구독)
- `MonsterDamagedEvent` (몬스터 ID, 위치, 피해량, 잔여/최대 HP, 치명타 여부 — 피격 이펙트/데미지 텍스트/사운드 구독)
- `MonsterDefeatedEvent` (몬스터 ID, 처치 위치, 드랍 골드)
- `CurrencyChangedEvent` (재화 타입, 이전 값, 현재 값, 회차 누적 골드)
- `StageChangedEvent` (현재 `StageId`, 남은 몬스터 수, 전체 몬스터 수)
- `CompanionRecruitedEvent` (영입된 동료 ID, 배치 그리드 좌표)
- `CompanionLevelUpEvent` (동료 ID, 신규 레벨)
- `FormationChangedEvent` (변경된 3×3 그리드 스냅샷)
- `PassiveUpgradedEvent` (플레이어/동료 패시브 ID, 개방 여부, 신규 레벨)
- `RebirthExecutedEvent` (획득 환생 포인트, 누적 환생 횟수)
- `OfflineRewardReadyEvent` (경과 시간, 정산 골드량)

### 4.4 리소스 에셋 활용 계획
- **UI (`Assets/GUIPackCartoon`)**:
  - `Sources/Buttons`, `Sources/Icons`, `Sources/Shapes`, `Sources/Backgrounds`의 스프라이트를 활용해 통일감 있는 카툰 스타일 uGUI 제작.
  - 팝업 프레임, 재화 아이콘(골드/환생 포인트/보석), 3×3 진형 타일 슬롯, 강화 버튼에 적용.
- **캐릭터 & 몬스터 (`Assets/PixelFantasy`)**:
  - `PixelHeroes/FantasyHeroes`의 캐릭터 프리팹/스프라이트 및 애니메이션 조합으로 용사(플레이어), 동료(전사, 궁수, 마법사 등), 몬스터 외형을 구성하고 Addressables에 등록 후 `ResourcePool`로 로드/반환.
- **전투/스킬 이펙트 (`pixelFX` — [patch-gg/pixelfx](https://github.com/patch-gg/pixelfx))**:
  - 동료별 공격·투사체·광역(AoE)·피격·처치 이펙트는 **pixelFX** 에셋으로 구성.
  - 이펙트 프리팹을 Addressables에 등록하고 `CompanionTable.EffectAddress` 등 시트 키로 매핑하여 `ResourcePool`에서 런타임 로드 및 재사용.

### 4.5 권장 프로젝트 폴더 구조 (Addressables 중앙 관리)
- **Addressables 키 규칙**: `com.gamearch.core`의 `AddressableAutomation` 표준에 따라 **전체 에셋 경로(`Assets/AddressableResources/...`)를 그대로 Address 키로 사용**한다.

```text
Assets/
├── Plan/
│   └── master.md                      # 본 개발 계획서
├── AddressableResources/              # 모든 Addressables 에셋 집중 관리 (키 = 전체 Unity 경로)
│   ├── Data/
│   │   ├── Json/                      # SheetExporter 출력 (.json, 라벨: JsonData)
│   │   └── Binary/                    # SheetExporter 출력 (.bytes, 라벨: MessagePackData)
│   ├── Prefabs/
│   │   ├── Companions/                # PixelFantasy 기반 동료 프리팹
│   │   ├── Monsters/                  # 몬스터 프리팹
│   │   ├── Effects/                   # pixelFX 기반 공격/피격 이펙트 프리팹
│   │   └── UI/                        # GUIPackCartoon 기반 MVC View 프리팹
│   └── Icons/                         # 동료/패시브/재화 아이콘
├── Data/
│   ├── Sheets/                        # 원본 Excel 시트 (.xlsx) — 에디터 전용 관리
│   └── Config/                        # GameBalanceConfigSO.asset
├── Scenes/
│   └── SampleScene.unity              # (추후 MainGame 씬 구성)
├── Scripts/
│   ├── Core/                          # GameBootstrap, GameDataManager(: BaseDataManager), TickManager/ITickable, SaveManager, GameEvents
│   ├── Pool/                          # IPoolable, GameObjectPool, AudioSourcePool (ResourcePool 캡슐화)
│   ├── Data/                          # [DataTable] Record 클래스 & GameBalanceConfigSO & SaveData DTO
│   ├── Combat/                        # CombatVfxController, CompanionActor, MonsterActor, AttackEffectActor, DamageCalculator
│   ├── Formation/                     # FormationGrid(3x3), FormationManager
│   ├── Stage/                         # StageManager, MonsterSpawner
│   ├── Progression/                   # CurrencyManager, UpgradeManager, RebirthManager, OfflineRewardManager
│   └── UI/
│       ├── Core/                      # UIManager, BaseView, BaseController
│       ├── HUD/                       # HUDModel, HUDView, HUDController
│       ├── Formation/                 # FormationModel, FormationView, FormationController
│       ├── Upgrade/                   # UpgradeModel, UpgradeView, UpgradeController, CompanionPickPopup
│       ├── Rebirth/                   # RebirthModel, RebirthView, RebirthController
│       └── Offline/                   # OfflineRewardPopupView, OfflineRewardController
├── GUIPackCartoon/                    # 설치된 UI 에셋
└── PixelFantasy/                      # 설치된 캐릭터/몬스터 에셋
```

---

## 5. UI / UX 구성 계획 (MVC + Cartoon GUI Pack)

모든 UI는 **MVC 패턴**으로 분리한다.
- **Model**: 현재 재화, 스테이지, 보유 동료, 3×3 진형 배열, 패시브 레벨 등 순수 C# 데이터 보유.
- **View (`MonoBehaviour`)**: `GUIPackCartoon`으로 제작된 uGUI 컴포넌트 참조 및 표시 메서드(`Render(...)`)와 사용자 입력 이벤트(`event Action`)만 노출.
- **Controller (순수 C# 또는 씬 바인더)**: `EventManager` 이벤트를 구독하여 Model을 갱신하고 View에 반영하며, View의 입력 이벤트를 받아 도메인 매니저(`UpgradeManager`, `FormationManager`, `RebirthManager` 등)를 호출.

### 화면 구성
1. **상단 HUD (`HUDView` / `HUDController`)**
   - 현재 스테이지 (`1-1`) 및 남은 몬스터 수 진행 바
   - 보유 재화 표시: 골드 / 환생 포인트 / 보석
   - 상점(보석) 버튼 및 진형 편집 버튼
2. **중앙 전장 영역**
   - 플레이어(중앙 고정) + 3×3 진형 좌표에 배치된 `PixelFantasy` 동료들
   - `StagePatternTable` 좌표대로 배치된 몬스터 웨이브 (공격 없음)
   - 데미지 플로팅 텍스트 및 동료별 공격 이펙트
3. **하단 조작 패널 (탭 전환)**
   - **동료 강화 탭**: 보유 동료 리스트(레벨업 버튼 + 골드 비용) 및 **동료 추가 영입 버튼**(현재 슬롯 / 최대 슬롯)
   - **진형 배치 팝업/패널 (`FormationView` / `FormationController`)**: 3×3 그리드, 중앙 플레이어 고정 표시, 빈칸↔동료 이동 및 동료↔동료 스왑 하이라이트
   - **환생 & 패시브 탭 (`RebirthView` / `RebirthController`)**:
     - 환생 가능 여부 / 예상 획득 환생 포인트 / 환생 실행 버튼
     - 플레이어 패시브(동료 슬롯 추가, 추가 피해) 개방 및 레벨업
     - 동료별 패시브(고유 1종, 공격 속도, 피해량) 개방 및 레벨업
4. **주요 팝업 모달**
   - **동료 선택 팝업**: 랜덤 2종 카드 → 1종 선택 시 즉시 영입 및 빈 진형 슬롯 자동 배치
   - **오프라인 보상 팝업**: 미접속 경과 시간(최대 4시간 제한) 및 계산된 골드 표시 → 수령 시 타이머 초기화
   - **환생 확인 팝업**: 초기화/유지 항목 요약 및 획득 예정 환생 포인트 안내

---

## 6. 단계별 개발 마일스톤 (Roadmap)

### Phase 0: 아키텍처 환경 검증 & 초기 시트 구축
- [ ] `com.gamearch.core` 의존 패키지(`Addressables`, `UniTask`, `Newtonsoft.Json` 등) 및 Define Symbols 확인/세팅
- [ ] `[DataTable]` 레코드 클래스 작성 (`CompanionTable`, `MonsterTable`, `StageTable`, `StagePatternTable`, `CompanionPassiveTable`, `PlayerPassiveTable`, `SlotUnlockCostTable`)
- [ ] 초기 Excel 시트(`.xlsx`) 작성 및 `SheetExporter`로 `.json` / `.bytes` 익스포트 + Addressables 라벨(`JsonData` / `MessagePackData`) 등록
- [ ] `GameDataManager : BaseDataManager` 및 `GameBalanceConfigSO` 생성, 로드 검증

### Phase 1: 최소 전투 루프 (MVP) & `ResourcePool` / `EventBus` 연동
- [ ] `PixelFantasy` 기반 용사(플레이어), 기본 동료 1종, 기본 몬스터 1~2종 프리팹 제작 및 Addressables 등록
- [ ] `ResourcePool`을 통한 프리팹 런타임 로드/해제 및 `EventBus` 이벤트 정의
- [ ] `StageManager` + `MonsterSpawner` 구현 (고정 대형 배치, 공격 없음, 전멸 시 다음 스테이지 자동 전환)
- [ ] 기본 자동 공격, 피격/처치, 골드 획득 동작 검증

### Phase 2: 동료 영입(2택1) & 3×3 진형 시스템 (MVC UI)
- [ ] 추가 동료 4~5종(전사/궁수/마법사 등 쿨타임·사거리·범위·이펙트 차별화) 시트 및 프리팹 확장
- [ ] `GUIPackCartoon` 기반 MVC UI 프레임워크(`HUD`, `Upgrade`, `CompanionPickPopup`, `FormationUI`) 구축
- [ ] 골드로 동료 슬롯 오픈 → 랜덤 2종 제시 → 1종 선택 영입 플로우 구현
- [ ] `FormationGrid`(3×3, 중앙 플레이어 고정) 터치 이동/스왑 및 필드 월드 위치 실시간 연동

### Phase 3: 강화 · 환생 · 영구 패시브 시스템
- [ ] 골드 기반 동료 레벨업 및 비용/DPS 성장 반영
- [ ] 플레이어 패시브(동료 슬롯 추가, 추가 피해) 및 동료 패시브(고유 1종 + 공속 + 피해량) 개방/레벨업 구현
- [ ] 환생 조건(`1-3` 도달) 체크, 회차 누적 골드 비례 환생 포인트 산출, 초기화/유지 규칙 검증

### Phase 4: 오프라인 방치 보상 · 저장 · 보석 상점 기반
- [ ] `SaveManager` 구현 (`DeviceRepository` / JSON 기반 자동 저장 및 종료 시각 기록)
- [ ] `OfflineRewardManager` 구현 (최대 4시간 제한, 파티 총 DPS 기반 감액 공식, 수령 시 미접속 시간 초기화)
- [ ] 오프라인 보상 팝업 및 보석 재화/상점 MVC UI 틀 구현

### Phase 5: 연출 폴리싱 & 밸런스/QA
- [ ] `pixelFX` 기반 동료별 공격 이펙트, 데미지 텍스트, 몬스터 처치 연출, 사운드 적용
- [ ] 시트 수치 밸런스 튜닝 (`1-1`~`1-3` 초반 템포 및 환생 사이클 체감 검증)
- [ ] 예외 케이스 테스트 (환생 직후 상태, 오프라인 0초/4시간 초과, 진형 가득 찼을 때 스왑, `ResourcePool` 메모리 누수 점검)

---

## 7. 추후 확정 필요 항목 (TBD)

1. **초기 동료 풀 규모 및 상세 스펙**: MVP 단계 동료 종수 및 역할군(예: 기본 전사 1종 + 추가 영입용 궁수, 마법사, 창병, 성기사 등 4~5종).
2. **동료 중복 영입 허용 여부**: 2택1 랜덤 등장 시 이미 보유한 동료가 다시 등장할 수 있는지, 아니면 미보유 동료만 등장하는지.
3. **수치 공식 세부 계수**:
   - 동료 레벨업 골드 비용 곡선 및 `SlotUnlockCostTable` 비용
   - 환생 포인트 환산 공식 (예: `floor(sqrt(totalEarnedGold / K))`)
   - 오프라인 보상 효율 계수 (기본 50%)
4. **보석(Gem) 획득처 및 상점 상품 구성**: 보석 수급 방식(스테이지 최초 클리어, 업적 등) 및 상점 판매 아이템 목록.
5. **화면 비율 및 해상도 기준**: 세로형(Portrait, `1080×1920`) vs 가로형(Landscape) UI 기준 확정.
