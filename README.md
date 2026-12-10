# 용사라구요? 제가요? (SpartaProject)

중앙의 **초보 용사**를 중심으로 다양한 역할의 동료를 영입·배치해 몬스터를 자동 처치하고, **환생**과 **영구 패시브 확장**을 통해 무한히 성장하는 **모바일 세로형 2D 방치형 전략 RPG**입니다.

---

## 🛠 개발 환경

- **Engine**: Unity `6000.3.29f1` (URP 2D)
- **Packages & Tech**: uGUI, TextMeshPro (`Galmuri SDF`), Addressables (`5.0.0`), SpriteAtlas V2, UniTask, MessagePack, Input System
- **공용 UPM 패키지** ([GameArchDev](https://github.com/HyeonSooLim/GameArchDev)): `com.gamearch.core`, `com.gamearch.audio`, `com.gamearch.ui` (Git URL 연동)

---

## 🎮 핵심 게임플레이 (Core Loop)

1. **기본 공격 및 티어 성장**  
   - 3×3 진형 중앙 `(1,1)`에 고정 배치된 초보 용사가 사거리 내 적을 자동 공격합니다.  
   - 골드로 레벨업하며 매 10레벨마다 강화 티어(최대 5단계)가 상승합니다.
2. **방치 재화 획득 및 동료 선택 영입 · 3×3 진형 배치**  
   - 몬스터 처치 골드로 후보 중 원하는 동료(전사·궁수·마법사·창술사)를 선택 영입합니다.  
   - 3×3 진형 UI에서 빈칸 이동 및 위치 교체가 가능하며, 사거리 밖 대상 공격 시 대미지 페널티(`0.5배`)가 적용되어 전열/후열 배치 전략이 의미를 가집니다.
3. **환생 (Prestige Reset)**  
   - 도달 스테이지에 비례해 환생 포인트를 정산받고 초기 상태(중앙 초보 용사 1명)로 리셋합니다.
4. **환생 영구 확장**  
   - **플레이어 공용 패시브**: 최대 동료 슬롯 확장(기본 3 → 최대 8칸), 모든 공격 고정 추가 피해  
   - **동료별 순차 패시브 트리**: 고유 패시브 → 공격 속도 배율 → 피해량 배율

---

## 🏗 아키텍처 & 최적화 포인트

- **멀티씬 & 비동기 로딩**: 상주 `BaseScene` 위에 `TitleScene` / `BattleScene`을 Additive 전환하며, 비-Addressables `LoadingCanvas`와 가중치 기반 `LoadingService` 비동기 프리로드로 실기기 초기 검은 화면을 해소했습니다.
- **데이터 주도 설계**: 8개 마스터 테이블(`SoundData` 포함)을 에디터에서는 JSON, 빌드에서는 `MessagePack` 바이너리로 비동기 로드하며, 밸런스 상수는 `GameBalanceConfigSO`로 관리합니다.
- **전투 · UI · 오디오 아키텍처**:
  - **Strategy + Factory**: `ICompanionAttackStrategy`로 역할별 공격 로직을 분리
  - **MVC + EventBus (`EventScope`)**: 5계층 서브 캔버스(`UIManager`)와 이벤트 구독 일괄 해제로 씬 전환 시 리스너 누수 0건 유지
  - **채널별 오디오 시스템**: Addressables 기반 BGM(Streaming/Vorbis)·UI/전투 SFX 풀링, 채널별 볼륨/음소거, 다중 타격 스로틀링(`MinInterval`) 및 피치 변주 적용
- **리소스 · 렌더링 최적화**:
  - **Addressables 중복 제거 & 캐릭터 사전 베이크**: `PixelHeroCharacterBaker` 에디터 툴로 8종 캐릭터를 정적 시트·`SpriteLibrary`로 사전 베이크(미사용 파츠 428장 빌드 제외, 중복 의존성 `900+ → 0`)
  - **폰트 경량화**: 미사용 원본 `.ttc` 2종(`36.2 MB`) 번들 제거 및 `Galmuri SDF` 단일 Static 아틀라스(2,481자) 적용
  - **UI 배칭 & 레이캐스트 최적화**: `SpriteAtlas V2`(Global/Scene 2계층, 중복 `22 → 0`), `raycastTarget` `81 → 45`(-44.4%), 단색 이미지(`UI_White`) 통합, 투명 터치 영역 메시 컬링, `RecycledScrollView` 셀 재활용 및 `SafeAreaFitter` 노치 대응

---

## 📁 주요 폴더 구조

```text
Assets/
├── AddressableResources/   # Atlases, Audio, Data(JSON/Bytes), Icons, Prefabs, SpriteLibrary, Sprites, VFX
├── Art/                    # 도트 배경 등 아트 에셋
├── Data/                   # GameBalanceConfigSO, AudioSettingsConfigSO, 엑셀 마스터 시트
├── Font/                   # Galmuri SDF Static 폰트 에셋
├── Prefabs/UI/             # 비-Addressables LoadingCanvas 프리팹
├── Scenes/                 # BaseScene, TitleScene, BattleScene (Additive 멀티씬)
└── Scripts/
    ├── App/                # AppBootstrap, AppContext, Scene/ (SceneTransitionService, Title/BattleSceneEntry)
    ├── Audio/              # GameAudioController (오디오 엔진은 com.gamearch.audio UPM)
    ├── Combat/             # Actor, DamageCalculator, Strategies, CombatVfxController
    ├── Core/               # GameDataManager, GameEvents, GameEventDispatcher
    ├── Data/               # MasterDataRecords, GameBalanceConfigSO, SaveData
    ├── Editor/             # PixelFX 임포터, PixelHeroCharacterBaker, CompanionIconExporter
    ├── Formation/          # 3x3 진형 그리드/매니저
    ├── Progression/        # Currency, Upgrade, Passive, Rebirth 매니저
    ├── Stage/              # 웨이브/스테이지 진행 및 스폰
    └── UI/                 # GameUIRoot, Title/HUD/Upgrade/Formation/Rebirth MVC (공용 UI/로딩은 com.gamearch.ui UPM)
```

---

## 📜 서드파티 라이선스

이펙트 제작 툴 등 서드파티 고지 사항은 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)를 참고해 주세요.
