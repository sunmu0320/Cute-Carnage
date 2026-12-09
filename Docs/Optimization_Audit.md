# 최적화 감사 (2026-12-07)

코드를 읽기만 했고 수정은 하지 않았다. 모든 항목은 **정적 분석으로 찾은 것**이고, Play Mode에서 측정해 확인한 항목은 없다.
"효과" 칸은 코드를 보고 추정한 값이다. 실제 효과는 0단계 측정 뒤에 다시 매긴다.

## 0. 기준 측정 현황

`Logs/`에 PerfLogger 기록이 3개 있다(2026-12-06~07, 각 70~80초, **모두 Day 1, 좀비 2마리**, 에디터).

| 항목 | 값 |
|---|---|
| 평균 프레임 | 16.3~18.3ms (p95 ~21ms). 16.6ms 근처라 VSync에 걸려 있을 수 있음 |
| GC 할당 | **초당 약 4.5MB** (프레임당 ~75KB). 에디터 자체 할당이 섞여 있어서 게임 몫이 얼마인지는 아직 모름 |
| 큰 끊김 | 50ms를 넘는 프레임이 5~7번, 최대 482ms. 낮 중에 발생 |

**빠진 것:** 좀비가 많은 밤 데이터가 없다(NightSchedule 그룹 하나가 최대 58마리). 가장 무거운 장면이 측정되지 않았다.
→ 수정 전에 `Tools/Cute Carnage/Perf Log While Playing`을 켜고 **마지막 밤**을 한 번 플레이해 기록을 남겨 주세요. 가능하면 같은 장면을 Profiler로 캡처해 GC 할당 위치(Hierarchy → GC Alloc 정렬)도 받아 주세요.

---

## 1. 성능 — 효과 큼

### P1. ArrowTower가 대상이 없으면 매 프레임 할당하며 주변을 탐색함
`Towers/ArrowTower.cs:236` `FindTarget()` → `Physics.OverlapSphere`(**매번 새 배열 할당**).
`Update`에서 `currentTarget == null`이면 **매 프레임** 호출된다. 낮에는 대상이 없으므로 설치된 타워 수(최대 9개)만큼 매 프레임 탐색과 할당이 일어난다.
같은 파일의 `IsTargetValid`도 매 프레임 `GetComponentInParent<Zombie>()`를 호출한다.
- 고칠 방법: `OverlapSphereNonAlloc` + 미리 만든 버퍼 사용. 재탐색은 0.2초 간격(좀비·플레이어와 같은 방식). 또는 `Zombie.Active`를 직접 돌기(플레이어 자동전투가 이미 이렇게 함 — `PlayerAutoCombat.FindNearestZombieInRange`). 대상은 `Zombie`로 들고 있으면 `GetComponentInParent`도 필요 없어진다.
- 위험: 낮음. 효과: 높음(낮 GC의 후보 원인 중 하나).

### P2. 좀비의 대상 선택이 디버그 로그가 꺼져 있어도 문자열을 만듦
`Enemies/Zombie.cs` `SelectFrontTarget()` → `LogFrontTargetChange($"front:...", $"Front target selected: ...")`.
보간 문자열은 **함수에 들어가기 전에 만들어지므로** `enableFrontTargetDebugLogs`가 꺼져 있어도 매번 문자열 2개를 할당한다. 좀비마다 1초에 한 번(`targetRefreshInterval`) + 대상이 무효가 될 때마다 호출되므로, 좀비 100마리면 초당 200개 이상이다.
- 고칠 방법: 호출하는 쪽에서 `if (enableFrontTargetDebugLogs)`로 감싸기.
- 위험: 없음. 효과: 중~높음(밤에 좀비 수에 비례).

### P3. 좀비·투사체를 매번 Instantiate/Destroy함 (풀 없음)
- 좀비: `SimpleZombieSpawner.cs:432` `Instantiate`, `Zombie.Die()`에서 `Destroy(gameObject, delay)`. 애니메이터가 달린 스킨 메시라 생성 비용이 크다. 밤마다 수백 마리를 만든다.
- 투사체: `PlayerAutoCombat.cs:274`, `ArrowTower.cs:397`에서 한 발마다 생성하고, `SimpleProjectile.cs:108`에서 삭제한다.
- 고칠 방법: 간단한 풀(비활성화해서 재사용). 좀비 쪽은 `Initialize()`가 이미 있어서 재사용 진입점은 마련돼 있지만, `Awake`/`Start`/`OnEnable`의 상태 초기화(사망 플래그, 콜라이더, 애니메이터, `AliveZombieCount`)를 전부 점검해야 한다.
- 위험: **중간**(좀비 수명 주기·`AliveZombieCount`·Night 종료 조건(규칙 7)과 엮여 있음). 효과: 밤 끊김에 대해 높을 가능성. **밤 측정에서 스폰 순간 끊김이 확인되면** 진행한다.

### P4. 좀비 공격 중 매 프레임 `GetComponent` + 충돌 계산
`Zombie.cs` `TryMoveOutsideTarget()`(공격 범위 안의 좀비가 매 프레임 호출) → `GetComponent<Collider>()` + `Physics.ComputePenetration`.
또 `HandleMovement`와 `HandleAttack`가 같은 프레임에 `ClosestPoint`를 각각 계산한다(같은 값을 2번).
- 고칠 방법: 콜라이더는 `Awake`에서 캐시. `ClosestPoint` 결과는 한 프레임 안에서 재사용.
- 위험: 낮음. 효과: 중간(펜스에 붙은 좀비 수에 비례).

## 2. 성능 — 효과 중간/작음

| # | 위치 | 문제 | 고칠 방법 |
|---|---|---|---|
| P5 | `Interaction/TowerSlot.cs:122` | 타워 9칸이 매 프레임 `SyncTowerHpToBar()`로 HP를 폴링함 (규칙 6 위반) | `ArrowTower`에 HP 변경 이벤트를 두고 바뀔 때만 갱신 |
| P6 | `UI/HUDController.cs:133` | 이미 Backlog에 있음. 매 프레임 `RefreshCurrentValues()` + 1~2.5초마다 `FindFirstObjectByType` 재시도 | 자원/HP/Hunger 변경 이벤트 구독. 단, 자원 획득 연출의 `PendingDisplay` 숫자 지연과 엮여 있으므로 아이콘 도착 이벤트도 필요 |
| P7 | `UI/StructureHpAnchorUI.cs:44` | 바 하나마다 매 프레임 HP 읽기·화면 좌표·거리 계산. 안 보일 때도 계산함 | 위치는 매 프레임 필요(카메라 이동). HP/표시 여부만 이벤트로 바꾸기 |
| P8 | `Player/PlayerInteractor.cs:596` | 매 프레임 `OverlapSphereNonAlloc` + 후보마다 `GetComponentInParent` 2~3번 + `GetInteractionPromptData` | 탐색을 0.1초 간격으로 줄이기. 플레이어가 느끼는 반응 차이는 거의 없음 |
| P9 | `Zombie.cs:369`, `PlayerHealth.cs:64`, `GameManager.cs:173` | 디버그 키 확인(`Input.GetKeyDown`)을 좀비마다 매 프레임 함 | `#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD`로 감싸기 (아래 B1 참고) |
| P10 | `Zombie.cs` `ResolveBaseCoreTransform` | 좀비마다 처음 한 번 씬 루트 전체 + 재귀 이름 검색 | static으로 한 번만 찾아서 공유 |
| P11 | `UI/RepairPreviewFill.cs:36` | 꺼져 있지 않으면 매 프레임 색을 씀 | 이미 장식 예외. 보일 때만 켜져 있는지만 확인 |
| P12 | `UI/ResourcePickupFX.cs:202` | 토큰마다 `CreatePrimitive` + 콜라이더 생성 후 바로 `Destroy` | 획득 빈도가 낮아 영향이 작음. 진짜 모델로 바꿀 때 풀로 |

## 3. 버그·위험 (성능보다 우선)

### B1. 디버그 키가 빌드에도 들어감 — **보류 (2026-12-07 사용자 결정: 아직 배포 안 함, 출시 전에 처리)**
`GameManager.cs:179~205`: **N = Night→Day 강제**, M = 강제 Night, J/L = BaseCore 데미지/파괴. `Zombie` K, `PlayerHealth` F, `CameraFollow` F8, `DayTimeTester`(B/0/…).
조건부 컴파일로 막혀 있지 않아서 **출시 빌드에서도 N을 누르면 밤이 바로 끝난다** → CLAUDE.md 규칙 7(Night 종료는 Spawner만)을 빌드에서 깨는 경로다.
- 고칠 방법: 디버그 입력 전부를 `#if UNITY_EDITOR || DEVELOPMENT_BUILD`로 감싸기. 에디터와 개발 빌드에서는 지금처럼 동작한다.
- 위험: 없음.

### B2. `Test.cs`가 `PlayerRoot` 프리팹에 붙어 있음 — **완료 (2026-12-07 삭제; Day 씬 인스턴스는 이미 이 컴포넌트를 제거 오버라이드로 빼 두고 있었음)**
Space를 누를 때마다 `Debug.Log("Thank you")`. 기본 템플릿 스크립트다.
- 고칠 방법: 프리팹에서 컴포넌트를 떼고 파일 삭제.

### B3. 빌드 설정에 옛 씬이 들어 있음
`EditorBuildSettings`: MainMenu, Day, **Night.unity, SampleScene.unity**(둘 다 enabled). 단일 씬 마이그레이션 이후 Night 씬은 안 쓴다. 빌드 크기와 빌드 시간만 늘어난다.
- 고칠 방법: 빌드 목록에서 빼기(파일은 남겨도 됨). Gym/Prototype_TopDown은 이미 빌드 목록에 없다.

## 4. 죽은 코드·중복

| # | 대상 | 근거 | 제안 |
|---|---|---|---|
| D1 ✅ 완료 | `TowerSlot.EnsureCurrentTowerReference()` (반경으로 타워를 찾아 채택) | `currentTower`와 `hasTower`가 둘 다 직렬화 안 되는 private 필드라 `Awake`에서 항상 null/false → 첫 줄에서 바로 리턴. 다른 호출처 없음. 씬/프리팹에 미리 놓인 `ArrowTower`도 0개. CLAUDE.md의 "미확인" 항목이 **죽은 코드로 확인됨** | 함수와 `towerReferenceSearchRadius` 삭제 |
| ~~D2~~ | `FenceSlot.TryInstallFence`, `TowerSlot.TryBuildTower` | 외부 호출처는 없지만 `TryUpgrade*`가 빈 칸일 때 내부에서 호출함 → **살아 있는 코드** | 유지 (public일 필요만 없음) |
| D3 ✅ 완료 | `ExamplePromptInteractable.cs` | 씬·프리팹·코드 어디서도 안 씀 | 삭제 |
| D4 ✅ 완료 | `HUDController.RefreshHudFromPlayerStats()` | 호출처 없음 | 삭제(P6 작업 때 같이) |
| D5 | `BaseManager.cs` | CLAUDE.md상 빈 스텁. 씬에 1개, 프리팹에 1개 붙어 있음 | 지금은 유지(GameManager가 참조하는지 확인 후 판단) |
| D6 | `BasePersistentIdValidator` | 매 Day 시작 때 런타임에 씬 전체를 검사함 | 에디터/개발 빌드 전용으로 |
| D7 | 이펙트 5개(`BloodHitFX`, `TreeChopFX`, `ScrapFX`, `FoodFX`, `BuildFX`) | `EnsureInstance()`(Resources.Load → Instantiate → AddComponent)와 `Find(childName)`(자식 파티클 찾기 + 설정)이 거의 똑같이 복사돼 있음. `ScrapFX.CopyVisual`과 `TreeChopFX`의 메시 복사도 비슷함 | 공통 정적 헬퍼 하나로 합치기. **성능 효과는 없고** 코드량만 줄어듦 — 우선순위 낮음 |
| D8 | `FenceSlot` / `TowerSlot` | 업그레이드·수리·복원·비용 확인이 같은 흐름으로 두 번 구현돼 있음(532줄 / 729줄) | 합치는 건 범위가 크고 저장·PersistentId와 엮여 있어 **지금은 권하지 않음**. D1만 먼저 정리 |
| D9 | 1회성 에디터 툴 (`MapGreyboxBuilder`, `SouthVillage*`, `FountainPlazaDecorEditor`, `DisableRedundantResourcePromptRoots`, `HUDArtSetup` 등) | 빌드에 안 들어가므로 성능과 무관 | 정리를 원하면 사용자 확인 후 삭제. 기본은 유지 |

## 5. 문제없음으로 확인된 것

- `ZombieCrowd` — 공간 해시, 배열 재사용, 프레임당 1회. GC 0. 손댈 것 없음.
- `PlayerAutoCombat` 대상 탐색 — `Zombie.Active`를 0.x초 간격으로 돎. 좋음.
- 좀비 전방 탐지 — `OverlapCapsuleNonAlloc` + 1초 간격 + 지형 콜라이더 건너뛰기. 좋음.
- `DayTimeManager`, `DayNightHUD` — 초가 바뀔 때만 이벤트. 좋음.
- `EdgeIndicatorUI`, `StructureHitIndicator`, `BloodGroundStains` — 할 일이 없으면 스스로 `enabled = false`. 좋음.
- `GameManager`의 `FindObjectsByType` 24곳 — 전부 Day 시작/재시도/게임오버 같은 1회성 시점이라 성능 문제는 아님.
- 이펙트들 — 공유 인스턴스에 `Emit`만 하므로 생성/삭제 없음(나무·고철·캔이 쓰러지는 복사본만 1회 생성).

## 6. 범위 밖 (측정 결과에 따라 추가)

`Day.unity`에 프리팹 인스턴스가 약 1만 개 있다. 밤 측정에서 GPU나 렌더링(그림자, 드로우콜, SetPass)이 병목으로 나오면 다음을 따로 조사한다: Static Batching/GPU Instancing, 그림자 거리, 나무·건물 LOD, 전역 Bloom 비용.

---

## 제안하는 작업 순서

| 묶음 | 내용 | 위험 | 측정 필요? |
|---|---|---|---|
| **1** | B2 Test.cs 제거, B3 빌드 씬 정리, D1·D3·D4 죽은 코드 삭제 | 매우 낮음 | 아니오 |
| **2** | P1 타워 탐색, P2 좀비 로그 문자열, P4 좀비 콜라이더 캐시, P10 BaseCore static 캐시 | 낮음 | 아니오 (효과 확인용으로 전후 기록 권장) |
| **3** | P5·P6·P7 폴링 → 이벤트 (규칙 6 정리) | 낮음~중간 | 아니오 |
| **4** | P3 좀비·투사체 풀 | 중간 | **예** — 밤 측정에서 스폰 끊김이 보이면 |
| **5** | D7 이펙트 헬퍼 통합 | 낮음 | 아니오 (정리 목적) |
| **6** | 렌더링/에셋 | — | **예** — GPU 병목이면 |
