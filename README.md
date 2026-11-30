# 용사라구요? 제가요? (SpartaProject)

중앙의 **초보 용사**를 중심으로 다양한 역할의 동료를 영입·배치해 몬스터를 자동 처치하고, **환생**과 **영구 패시브 확장**을 통해 무한히 성장하는 **모바일 세로형 2D 방치형 전략 RPG**입니다.

---

## 🛠 개발 환경

- **Engine**: Unity `6000.3.29f1` (URP 2D)
- **Packages & Tech**: uGUI, TextMeshPro (`Galmuri SDF`), Addressables, UniTask, Input System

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

- **데이터 주도 설계**: `CompanionData`, `MonsterData`, `StageData`, `PlayerPassiveData`, `CompanionPassiveData`를 JSON 테이블로 분리해 `GameDataManager`에서 `UniTask` 비동기 로드하며, 밸런스 상수는 `GameBalanceConfigSO`로 관리합니다.
- **Strategy + Factory 전투 패턴**: `ICompanionAttackStrategy`와 `CompanionAttackStrategyFactory`로 역할별 공격 로직을 분리해 신규 직업·특수 효과 확장에 유연하게 대응합니다.
- **MVC + EventBus**: `GameUIRoot`가 Addressables UI 프리팹을 로드해 View·Controller를 연결하고, `EventManager`를 통해 UI를 단방향 갱신합니다.
- **리소스 · 렌더링 최적화**:
  - `GameObjectPool`: Addressables 기반 오브젝트·UI 프리팹 풀링 및 `LoadSprite` 1회 로드·공유 캐싱
  - `RecycledScrollView`: 가변 목록/그리드 UI 셀 재활용
  - `TextMeshPro` 단일 폰트/공유 머티리얼 적용 및 `SafeAreaFitter` 모바일 노치·펀치홀 대응

---

## 📁 주요 폴더 구조

```text
Assets/
├── AddressableResources/   # JSON 데이터, UI/캐릭터/몬스터/이펙트 프리팹, 아이콘
├── Art/                    # 도트 배경 등 아트 에셋
├── Font/                   # Galmuri SDF 폰트 에셋
├── Scenes/                 # SampleScene.unity
└── Scripts/
    ├── App/                # GameBootstrap (초기화 및 의존성 조립)
    ├── Combat/             # Actor, DamageCalculator, Strategies
    ├── Core/               # GameBalanceConfigSO, Event definitions, GameSpeed
    ├── Data/               # GameDataManager 및 테이블 데이터 모델
    ├── Editor/             # PixelFX 임포터 및 아이콘 추출 에디터 툴
    ├── Formation/          # 3x3 진형 그리드/매니저
    ├── Pool/               # GameObjectPool (ResourcePool 캡슐화)
    ├── Progression/        # Currency, Upgrade, Passive, Rebirth 매니저
    ├── Stage/              # 웨이브/스테이지 진행 및 스폰
    └── UI/                 # MVC View/Controller, RecycledScrollView, SafeAreaFitter
```

---

## 📜 서드파티 라이선스

이펙트 제작 툴 등 서드파티 고지 사항은 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)를 참고해 주세요.
