# 펜스 · 타워 · 구조물

관련 코드/에셋: FenceSlot, TowerSlot, PlayerInteractor(망치질/수리), BuildFX, StructureActionPanelUI(+Builder), CameraFollow(흔들림), TierLabel

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

- **밤 수리 (2026-12-03, 패널 없음):** 밤에 E = 바로 망치질 수리(`PlayerInteractor.StartNightRepair` → `StartStructureWork`). `NightRepairPanelUI`는 삭제됨. 프롬프트는 가장 가까운 대상 1개 위에 수리 아이콘(`InteractionPromptUIRoot/RepairPrompt`: `RepairIcon` + E 키 배지 + 나무/고철 비용 줄, `InteractablePromptData.isRepair`)으로 뜨고, 비용이 모자라면 아이콘·비용이 빨갛고 E가 안 먹음. 아이콘은 임시 주황 원 — 스프라이트는 사용자가 넣음. — **Reported implemented** (컴파일 + 프리팹 렌더 확인만, Play Mode 미확인).
  **수리 미리보기 (2026-12-03):** HP 바 뒤에 `RepairPreviewFill`(Filled Image, 연한 초록 깜빡임 — 장식이라 규칙 6 예외, 못 사면 빨강)이 현재 HP~+회복량을 그림. 구조물 위 바 = `Placeholder Bar` 프리팹 자식 `RepairPreview`(`WorldGatherBar.SetRepairPreview`), 밤 수리 대상 1개만 — `PlayerInteractor.ShowRepairPreview`가 대상/구매 가능 여부가 바뀔 때만 켜고 끔. 수리 중엔 남은 회복량을 목표선으로 유지. 낮 패널 = `HpPreview`(빌더가 생성, `StructureActionPanelUI.hpPreview`). — **Reported implemented** (컴파일 + 패널 렌더 확인, Play Mode 미확인).
  **수리 진행 (2026-12-03):** 수리는 시작할 때 자원을 내고(기존 `TryRepair*` 호출 후 HP를 되돌림) 회복량을 `repairSeconds`(3초) 동안 일정 속도(1회 회복량 ÷ `repairSeconds`)로 조금씩 채우고 HP가 가득 차면 바로 끝남(15만 비었으면 1.5초; 비용은 그대로 전액). 수리 중엔 타격 퍼프(`PlayHit`) 없이 연기만 꾸준히, 끝날 때 `PlayFinish`로 한 번 팡. 취소되면 그때까지 찬 HP는 유지(자원은 이미 냄). — **Reported implemented** (컴파일만 확인).
- **펜스·타워 망치질 (2026-12-02, 사용자 요청으로 "즉시 설치" 설계 변경):** Day 패널 Upgrade/INSTALL·Repair와 밤 수리 패널 Repair는
  패널을 닫고 `PlayerInteractor.StartStructureWork(slot, isRepair, finish)` 코루틴으로 시간 동안 망치질 → 마지막 타격에 기존
  `TryUpgradeFence/TryUpgradeTower/TryRepairFence/TryRepairTower`를 그대로 호출(자원은 이때 소모, 시작 땐 패널 버튼 활성 조건만).
  수치는 `PlayerInteractor` 인스펙터: 펜스 `fenceBuildSeconds`(2)/`fenceBuildHits`(3), 타워 `towerBuildSeconds`(3)/`towerBuildHits`(4),
  수리 `repairSeconds`(3)/`repairHits`(4, 망치 소리 횟수만) — 간격 = 시간÷횟수, 망치 업그레이드는 횟수 줄이기(**Planned**). 이동 잠금 + 슬롯 바라보기,
  슬롯 위 `buildBarHeight`(2.2m)에 채집 게이지, 애니·망치는 `Build_Hammer.md`.
  이펙트는 `BuildFX`(동물의 숲 DIY 제작 구름 참고, `Resources/BuildCloud` 자식 Cloud/Pops, 머티리얼 `Art/VFX/Build/BuildCloud.mat` =
  TreeDust.mat 사본(SmokeySteam 그대로, Base Color 알파 0.75 — 사용자 요청으로 조금 옅게; 알파 올린 텍스처 사본 시도는 되돌림)).
  2026-12-02 "구름 사이 빈틈 줄이기": 퍼프를 크게(min(짧은 폭+0.8, 높이) → 펜스 1.41m, 타워 2.35m), 많이(`PuffDensity` 0.35→0.12 →
  펜스 17·타워 12개), 모아서(`PuffSpreadRadius` 0.75 = 타원 안쪽 75%, `PuffSpreadHeight` 0.5 = 아래쪽 절반), 크기 곡선 시작 0.25→0.6.
  이어서 크기만 -20%(개수는 안 바뀜 — 개수는 배율 전 크기로 계산): 펜스 완성 터짐 `FenceBurstScale` 0.8(2.54→2.02m), 타워는
  `TowerPuffScale` 0.64(-20% 두 번)로 짓는 중(2.35→1.5m)·완성 터짐(4.23→2.71m) 둘 다. `Volume.isTower`는 `PlayerInteractor.SmokeVolume`이 세팅. 연기 영역 =
  세워질 구조물에 맞춘 타원 기둥(`BuildFX.Measure`: 슬롯 spawn point 위치·방향 + 지을 프리팹(설치/업그레이드)과 기존 구조물의 메시 바운드,
  프리팹 루트 스케일 유지, 옆 여유 0.25m, 높이 ×1.1 — 펜스 ≈ 6.5×0.8×1.4m 슬롯 방향, 타워 ≈ 3.4×3.1×2.35m). 망치질 동안 매 프레임
  `BuildFX.Tick`이 그 안을 제자리에서 부글부글 끓는 흰색·갈색(40%) 퍼프로 채움(수명 0.6초, 퍼프 크기 = min(짧은 폭+0.6, 높이×0.7),
  동시 10~30개 — 장식이라 규칙 6 예외, 짓는 동안만). 타격마다 `PlayHit` = 가장자리 큰 퍼프 5개 부풂 + 작은 퍼프 2~3개 옆으로 튐 +
  무작위 위치 나무칩 1~3(`TreeChopFX.PlayChips`) + 50% 노란 불꽃 1~3(`ScrapFX.PlaySparks`) + 업그레이드/수리면 기존 구조물 움찔.
  마지막 `PlayFinish` = 큰 퍼프 ×1.8 크기·×1.5 개수로 한 번 크게 터짐 + 노란 밝은 불꽃 18개 사방 + 칩 8 + 새 구조물 스케일 팝
  (수리는 팝 없음). 수치는 `BuildFX` 상단 const, 퍼프 모양(크기·알파 곡선)은 프리팹. 예전 `fenceSmokeHeight`/`towerSmokeHeight`는 삭제(자동). 단계(phase)가 바뀌거나(낮 끝·게임오버) 인터랙터가 꺼지면 취소, 아무것도 안 씀. 망치질 중 E로 패널 안 열림.
  `EndGatherState`는 인터랙터가 비활성(GameOver)이면 이동 잠금을 풀지 않음. 소리 칸 `hammerSounds`/`buildCompleteSounds`(파일 없음).
  `DayTimeTester` B키 일괄 설치는 그대로 즉시. — **Verified** (2026-12-02 사용자 Play Mode 확인 — 연기 모양·크기 "합격"; 망치 타이밍·취소 경로는 따로 확인 안 됨).

- **구조물 피격 카메라 kick (2026-12-10 교체, **Verified** 2026-12-10 사용자 Play Mode "괜찮음"; 이전 2026-11-05 Perlin trauma 진동은 삭제):**
  `StructureDamageEvents.Damaged(structure, hitDirection)` — hitDirection = 좀비→구조물 수평 방향(정규화). `BaseCore`/`FenceSegment`/`ArrowTower`
  `TakeDamage(amount, attackerPosition?)`에 `Zombie`가 자기 위치를 넘김. 공격자 없음(디버그 데미지) = 0 → 카메라가 플레이어→구조물 방향으로 대체.
  `CameraFollow`: 맞은 방향으로 `kickDistance`(0.3m) × 세기(Core 0.6 / 타워 0.4 / 펜스 0.3, 씬 값) × 거리감쇠(10m 100% → 30m 0)만큼
  `kickOutTime` 0.05초에 밀리고 `kickReturnTime` 0.2초에 SmoothStep으로 복귀. 새 kick은 현재 위치에서 다시 시작(누적·상쇄 없음).
  제한: 구조물별 0.5초 + 전체 `kickGlobalCooldown` 0.15초. 나무 쓰러짐(`CameraFollow.Shake`) = 아래로 kick(전체 쿨다운 무시).
  설정 토글 `ShakeEnabled` 그대로. 이유: 펜스 여러 개가 동시에 맞으면 trauma가 계속 0.5~1에 머물러 40Hz 진동이 멈추지 않았음.

- **카메라 스크롤 줌 (2026-12-10, **Verified** 2026-12-10 사용자 Play Mode "괜찮음"):** `CameraFollow`의 기존 `offset` 필드 삭제,
  near/default/far 리그(거리 m, 캐릭터 뒤 지면 기준 고도각°) 사이를 zoom 0~2로 보간. 기본 (18.7m, 74.5°) = 예전 offset (0,18,−5)와 같은 위치.
  near (6m, 35°) = 정면 쪽으로 기울어짐, far (35m, 78°) = 내려다봄 (far 상한은 사용자가 조정 예정).
  `screenBelowCenter` 0.1 = 줌과 무관하게 발이 화면 중앙보다 화면 높이의 10% 아래 (예전 고정 구도는 약 12%).
  yaw는 에디터 회전의 yaw 고정. 휠은 UI 위·일시정지 중엔 무시, F8 자유 카메라는 기존 동작 그대로.
  성능 측정 (2026-12-10, 사용자 Profiler): PlayerLoop 평소 ~9ms, GPU 24~26% → 줌용 최적화 보류. 낙폭(40~50FPS)은 EditorLoop 스파이크 + 물리 따라잡기(17회).
  정적 측정: 근접 줌(35°)은 지평선까지 보여 가장 무거움(far clip 1000) — 필요해지면 far clip ~150m. 고폴리 AI 메시(캔 7~10k, 돌 3k×835) decimate는 나중.

- **카메라 look-ahead (2026-12-10, **Verified** 2026-12-10 사용자 Play Mode "괜찮음"):** 타겟 이동속도(수평)를 `lookAheadFullSpeed`(5m/s)로 나눠 최대 1,
  × 리드 거리만큼 앞으로. `lookAheadSmoothTime` 0.8초 SmoothDamp라 짧은 방향 전환은 무시, 멈추면 천천히 복귀.
  낮 `lookAheadDay` 2.5m / 밤 `lookAheadNight` 0(꺼짐) — `GameManager.OnPhaseChanged`로 한 번만 전환(Start에서 구독). 원거리 줌으로 갈수록 0으로 줄어듦.
  설정 `Screen Shake` 토글(`SettingsPanelUI`, PlayerPrefs `settings.screenShake`, 메인·일시정지 메뉴 둘 다). 부서질 때는 `StructureHitFX`가 더 세게 한 번(1.0). — **Reported implemented** (Play Mode: 세기·쿨다운·거리 감쇠·끄기 값 확인; 체감은 사용자 확인 전).

- **T1 펜스 손상 단계 (2026-12-23, 시험):** `FenceSegment.damageStages`(HP 비율 + 메시) — 66% 이하 `Fence1_Damaged1`(위 판자 꺾임·금·기둥 살짝 기움),
  33% 이하 `Fence1_Damaged2`(기둥·판자 부러짐), 0 = `DestroyedVisual/Wreck`의 `Fence1_Destroyed`(판자가 바닥에 널브러짐). HP가 바뀔 때만 `damageMeshTarget` 메시 교체, 수리하면 되돌아옴, 충돌체 그대로.
  메시는 `Tools/Cute Carnage/Build Fence T1 Damage Meshes`(`FenceDamageMeshBuilder` — 원본 판자를 잘라 만듦, 포즈는 `Cracked()`/`Broken()`)로 재생성.
  ⚠️ 펜스 슬롯 spawn point는 지면보다 0.36m 아래(17개 모두) — 바닥에 놓는 조각은 빌더 `GroundY`(0.36) 위에 둘 것.
  T1 `Visual`은 아래 판자가 땅 위로 나오게 0.24m 올림 = 빌더 `VisualRaise`(둘을 같이 바꿀 것). 펜스 수리량 T1·T2 = 25(사용자 결정).
  T2는 한 덩어리 메시라 미적용(**Planned**, HP 0도 임시 큐브).
  규칙(사용자 확정): **HP > 0이면 막고, 0이면 파괴되어 길이 열림** — `SetCurrentHp(0)`도 파괴 처리(예전엔 Continue 복원·업그레이드 때 HP 0 펜스가 길을 막았음). — 손상 단계·HP 0 모양 **Verified** (사용자 Play Mode); 높이 올림·수리량 25·Continue 복원은 **Reported implemented**.

- **보강 T2 펜스 (2026-12-23):** `Fence2_Reinforced.prefab`(T1 + 가운데 기둥·덧댄 판자·쇠 띠, 손상 3단계). `WoodFence_T2_Data`에 연결됨(사용자 승인). 플레이 확인 전. 옛 모델 = `Fence2_Root`.
- **펜스·타워 피격 이펙트 (2026-12-23):** `StructureHitFX.Play`(펜스/타워 `TakeDamage`에서 호출) — 맞으면 `TreeChopFX`의 나뭇조각·먼지 재사용 +
  `Visual`이 맞은 반대쪽으로 3.5° 흔들림(0.3초), 구조물당 0.35초 간격. HP 0 = 조각 45개·먼지 18개 + `CameraFollow.Shake`(1.0).
  수치는 스크립트 상단 const. 소리는 미추가(카테고리 승인 필요). — **Reported implemented** (컴파일·정지 화면 확인, Play Mode 미확인).

- `StructureActionPanelUI` (Day 패널) — Fence/Tower 둘 다 단일 Upgrade
  버튼(Empty면 INSTALL)으로 설치/업그레이드, Repair 버튼, 핫키 E=Upgrade,
  R=Repair (패널 연 프레임은 무시) — **Verified.** (2026-12-02부터 설치/업그레이드/수리는 즉시가 아니라 망치질 —
  아래 "펜스·타워 망치질" 참고.) Tower T1→T2+는 `TowerUpgradeConfirmPanel` 확인 팝업을 거쳐야
  함 — **Approved design, 미구현** (지금은 확인 없이 바로 업그레이드됨 — 아래 "타워 T1~T4"). `DayTimeTester.resetKey`는 R 충돌을
  피해 `0`(Alpha0)으로 변경됨. 테스트 키 `DayTimeTester.buildAllKey` = **B**: 빈(잠기지 않은) 펜스/타워 칸
  전부에 T1을 무료·풀 HP로 설치 (복원 경로 사용, 다음 Day 시작 전 재시도하면 되돌아감).
  **패널 레이아웃 (2026-12-03, 나무/양피지 목업 기준):** `StructureActionPanelUIBuilder`(Tools/UI Builders/Build Structure Action Panel)를
  새로 씀 — 폭 420, 짙은 갈색 테두리(`BackgroundBorder`, 10px) + 자식 `FrameLine`(Kenney CC0 `Double/Border/panel-border-014`, 9-slice 24px,
  ×2 축소) + 크림 본문, 헤더 띠 `HeaderBG`(아이콘 64 | 제목 24 | 티어 배지), `StatsCard`(HP + 타워 스탯, 둘 다 숨으면 카드도 숨음 —
  새 필드 `statsCard`), Evolve 띠(`EVOLVE · REQUIRES T3`), Upgrade/Repair 반반(키 배지 + 비용 홈 `CostRoot`), ESC 태그. 부제(`SubtitleText`)는 꺼짐.
  색은 전부 임시 단색(빌더 상단 const) — 아트(아이콘·버튼·바·폰트)는 사용자가 제작 예정, 이름 붙은 Image에 스프라이트만 넣으면 됨.
  레이아웃을 바꿀 땐 프리팹 대신 빌더를 고쳐 다시 실행. HP 바는 내장 `Background` 스프라이트를 Filled로 써서 왼쪽 끝이 어둡게 보임(아트 오면 해결).
  테두리 여백 = `BackgroundBorderExtraHeight`(20) = 빌더 `Frame`×2. 모든 레이아웃 그룹이 자식 높이를 LayoutElement로 직접 정함(섹션별
  ContentSizeFitter 없음 — 중첩 fitter는 처음 열 때 높이가 한 박자 늦어 패널이 잘렸음). 같은 날 Day.unity의 패널 자식 오버라이드 223개
  (예전 손 배치의 앵커/크기/글자색 — 헤더 띠가 16px로 눌렸던 원인) 전부 되돌리고 씬 저장. — **Verified** (2026-12-03 사용자 Play Mode 확인:
  헤더 띠·첫 열림 잘림 해결). 배경/버튼 이미지는 사용자가 나중에 추가 — **Planned**.

**타워 T1~T4 (2026-12-03):** `TowerSlot.TryUpgradeTower` = 설치(빈 칸) 또는 현재 티어의 업그레이드 비용을 내고 `NextTower` 프리팹으로 교체, HP 비율 유지(펜스와 같은 방식, `SpawnTower`가 HP 바도 새 타워에 다시 연결). 티어는 `DayCheckpoint`(`TowerCheckpoint.tier`)와 저장 파일(`TowerSave.tier`, 예전 저장의 0 = T1)에 들어가고 `RestoreTowerInternal(has, tier, hp)`가 `TowerDataForTier`로 그 티어 프리팹을 놓음. 아트가 없어 임시로 기존 타워에 색만 입힘: `Art/Materials/Towers/ArrowTower_T1~4.mat`(원본 Image_0 복사 + Base Color 노랑/초록/파랑/보라), T1 = 기존 `ArrowTower.prefab`, T2~4 = 그 Prefab Variant `ArrowTower_T2~4.prefab`(머티리얼·숫자·towerData만 오버라이드), 머리 위 숫자 `TierLabel`(TextMeshPro 3D, 시작할 때 한 번 카메라를 향함). 데이터 `Data/Towers/ArrowTower_T1~4_Data`(임시 수치 — HP 80/120/170/230, 데미지 7/10/14/19, 간격 1.5/1.3/1.1/0.9초, 사거리 12/13/14/15, 수리 +20/30/40/50 · 비용 W1/W1S1/W2S1/W2S2, 업그레이드 T1→2 W4S2, T2→3 W6S4, T3→4 W8S6). T3부터 Evolve 버튼이 눌리지만 아직 아무것도 안 함(로그만). — **Reported implemented** (컴파일 + 데이터 체인/프리팹 렌더 확인, Play Mode 미확인).

