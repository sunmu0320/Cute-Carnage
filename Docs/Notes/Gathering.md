# 채집 · 자원

## 2026-12-15 철수 음식 채집

- 채집 시작 시 음식 메시 중심과 플레이어 루트의 높이 차이를 `FoodHeight`에 전달한다. `GatherFood`의 1D Blend Tree에서 Low 0.2m, Mid 0.8m, High 1.6m를 기준으로 중간 높이를 섞는다.
- 세 클립 모두 원본 24fps, 1~24프레임이다. 12프레임(0.458초)에 `AnimationEvent_GatherHit`가 발생한다. Mid를 시간 기준으로 사용하고 혼합 중에도 한 주기에 한 번만 작업량을 적용한다.
- Gym에서 0.2, 0.5, 0.8, 1.2, 1.6m로 테스트했다. 각 높이에서 집게를 자동 장착하고 내구도 4→2→0 후 해제했다.

## 2026-12-15 게이지 표시 범위 변경 (사용자 요청)

- 부분 채집한 노드의 게이지는 채집 거리(`gatherDistance`)가 아니라 [E] 프롬프트가 뜨는 범위(`interactionRadius`, 가장 가까운 대상)에서 프롬프트와 함께 보인다. 취소 후 제자리에 서 있어도 숨기지 않는다(Phase 7의 "3초 뒤 숨김, 다시 다가와야 표시" 대체). 취소 직후 범위를 벗어나면 3초 동안만 남는다.
- 이벤트 방식 채집(`timedHitInterval` 0)에서 타격 신호가 2.5초 안에 안 오면 비상 타이머로 진행하면서, 해당 동작마다 한 번 `[Gather] ... fallback timer` 경고를 띄운다. 원인은 Animator 상태 클립과 액션 Clip 불일치, 또는 클립에 이벤트 누락이다.
- 알려진 차이, 그대로 두기로 함(사용자 결정): [E] 프롬프트는 반경 2m 안에 충돌체가 들어오면 뜨지만, 채집은 노드 중심까지 `gatherDistance` 이내일 때만 시작한다. 예를 들어 캔은 1.4m라서, 1.4~2m 사이에서는 E를 눌러도 반응이 없다.
- 세이브는 `File.Replace`로 덮어쓰되 `.bak`을 만들지 않는다(읽는 코드 없음).
- **Reported implemented** — 컴파일만 확인, Play Mode 미확인.

## 2026-12-15 고철 채집

- 고철 타격마다 PickaxeVisual의 ImpactPoint를 기준으로 ScrapFX.PlayImpact가 불꽃과 회색 연기를 방출한다. 키가 큰 자원은 플레이어 쪽 표면으로 위치를 보정한다. 마지막 타격에서는 불꽃을 한 번만 방출하고 기존 완료 연출과 완료음을 유지한다. Gym의 MetalPile1과 Barrel2에서 확인했다.

- PickaxeVisual은 Blender의 곡괭이를 AxeSocket 기준으로 변환한 메시와 색상 팔레트를 사용한다. Pickaxe의 기본 작업량은 3이다.
- GatherScrap은 Chulsoo_Scrap.fbx의 Gather_Scrap_Pickaxe를 사용한다. 원본 30fps 1~30프레임 중 18프레임(17/30초)에 AnimationEvent_GatherHit을 받는다. 기존 벌목 이벤트도 동일한 클립 검사와 마지막 복귀 처리를 통과한다.
- **Verified** — Gym에서 TryStartGather로 Barrel2와 MetalPile1 각각 고철 1개, Tree3 목재 1개를 얻었다. 배럴 체력 10 → 7 → 4 → 1 → 0과 마지막 동작 후 장착 해제를 확인했다. 전용 금속 타격음은 아직 없다.

## 2026-12-15 Phase 8

- Day 시작 체크포인트에 부분 채집 노드만 PersistentId와 남은 체력으로 기록한다. 당일 추가 진행은 다음 Day 시작 전에 재시도하거나 종료하면 되돌아간다. 획득 자원도 같은 체크포인트로 돌아간다.
- 소진 상태가 부분 채집보다 우선한다. 재생성된 노드와 저장에 없는 노드는 최대 체력으로 복원한다. 이전 버전 1 파일에는 partialNodes가 없어도 된다.
- **Verified** — Gym에서 다음 날 4/7/2로 저장한 목재·고철·음식의 JSON 복원, 소진 취소 및 지급량 롤백, 구형 데이터의 6/10/4 복원, 재생성 날짜 전후와 Gym의 캠페인 파일 불변을 확인했다. Day 미리보기에서 자원 ID 707개 모두 비어 있지 않고 고유했다.

## 2026-12-15 Phase 7

- 이동 입력은 채집 시작 후 0.3초부터 취소한다. 이전에 도착한 벌목 이벤트는 반영하고 다음 타격은 적용하지 않는다. 보상 지급 후에는 복귀 동작만 끊긴다. 건설과 수리는 이 규칙에서 제외한다.
- 피격은 즉시 중단하고 채집 중 자동전투는 보류한다. 허기 피해는 피격으로 취급하지 않는다. 낮에 시작한 대상만 밤에 이어갈 수 있다. 밤에 취소한 뒤에는 다시 시작할 수 없다.
- 취소 시 3초간 게이지를 유지하고 부분 채집한 노드에 다시 접근하면 남아 있는 진행률을 표시한다. 일시정지는 게임 시간과 작업을 함께 멈춘다. 이 단계에서는 노드 인스턴스에 진행도를 유지한다.
- **Verified** — Gym에서 이동 판정 함수에 입력을 전달해 0.31초 취소 시 목재 체력 6, 첫 타격 후 4, 3초 후 게이지 숨김 및 재접근 표시, 피격 취소, 밤 전환 후 완료와 새 채집 거부, 복귀 취소 후 목재 1개 유지를 확인했다. 곡괭이 작업량 3 설정에서 게임 시간 0.6초 후 10 → 7, 범위 이탈과 음식 비활성화 시 도구 해제를 확인했다. 실제 키보드 및 Day 전투 검증은 별도다.

## 2026-12-15 Phase 6

- GatherWood는 철수의 Gather_Wood_Chop을 1배속으로 반복한다. 0.5초의 AnimationEvent_ChopHit을 해당 상태에서만 받아 반복 주기당 한 번 처리한다. StructureWork는 기존 logging을 유지한다. 이벤트 누락 시 기존 2.5초 대체 처리가 남아 있다.
- 마지막 타격에 즉시 목재를 지급하고 나무 쓰러짐을 시작한다. FinishRecovery가 켜져 있으면 현재 주기가 끝날 때까지 도끼와 이동 잠금을 유지한다. WoodImpact 3종은 합성한 임시 효과음이다.
- **Verified** — Gym 플레이 모드의 TryStartGather로 NoLeafTree와 Tree3에서 0.51, 1.51, 2.51 주기에 체력 4, 2, 0을 확인했다. 각각 목재 1개가 지급됐고 3.01 주기에 장착이 해제됐다. 타격음 재생과 TreeFall 오디오 소스 연결을 확인했다. E키와 Day 실플레이, 소리의 청감과 손 위치는 별도 확인 대상이다.

## 2026-12-15 Phase 5

- PlayerRoot의 PlayerGatherEquipment가 채집 시작 시 RequiredTool을 선택한다. 오른손 기준점은 철수의 AxeSocket, 왼손은 LeftHand 본이다. Tools 폴더의 각 GatherToolData에서 로컬 위치, 회전, 크기를 조정한다. 변경값은 다음 장착 때 반영된다.
- 기존 손 장비는 채집 동안 숨기고 작업 종료 시 원래 활성 상태를 복구한다. 도구 모델은 플레이어별로 재사용하며 복제한 모델의 충돌체를 비활성화한다.
- **Verified** — Gym에서 TryStartGather로 도끼와 집게 활성화, 곡괭이 데이터 선택, 충돌체 비활성, 세 보상 지급과 기존 장비 복귀를 확인했다. PlayerInteractor 비활성화 시 도끼가 숨겨졌다.
- **Planned** — 곡괭이 모델은 미지정이다. 집게의 위치와 크기는 임시 보정값으로 전용 모션 제작 후 재검토한다. E키 직접 입력과 Day 플레이는 별도 확인이 필요하다.

## 2026-12-15 Phase 4

- **Verified** — PlayerLocomotion의 WorkAction(int)은 0 Locomotion, 1 GatherWood, 2 GatherScrap, 3 GatherFood, 4 StructureWork를 선택한다. 기존 IsGathering과 GatherType을 대체한다. 채집은 GatherActionData.ActionType으로 선택하고 건설과 수리는 별도로 시작한다.
- GatherSpeed(float, 기본 1)는 세 채집 상태와 채집 타이머에만 적용한다. 기존 logging 클립의 기본 배속은 1.5다. 철수 전용 클립 교체 시 기본 배속과 타격 이벤트를 다시 확인한다. 고철과 음식은 임시 pickup 클립을 공유한다.
- Gym에서 세 자원과 임시 FenceSlot 건설의 상태 진입, 목재·고철·음식 각 1개 지급, 울타리 설치와 이동 상태 복귀를 확인했다. E키와 Day 플레이는 테스트하지 않았다.

## 2026-12-15 Phase 3

- **Verified** — PlayerRoot의 PlayerInteractor가 입력과 대상 선택을 담당한다. PlayerGatherController는 자원별 GatherActionData와 작업량을 사용하고 PlayerStructureWork는 건설과 수리를 처리한다. PlayerWorkSession은 동시 작업을 막고 GatherProgressPresenter는 게이지를 관리한다.
- **Verified** — Gym 플레이 모드에서 TryStartGather로 Tree3, Barrel2, TunaCan을 채집해 각각 1개를 받았다. 중복 시작은 모두 거절됐다. 임시 슬롯에서 울타리 설치, 체력 90에서 100으로 수리, 포탑 건설 후 IsBusy 해제를 확인했다. E키 입력과 Day 플레이는 이번 검증에서 제외했다.
- **Planned** — 철수 전용 벌목 클립과 도구 장착은 후속 단계다. 기존 Animator와 타격 이벤트 연결은 유지한다.

## 이전 구현 기록

관련 코드/에셋: PlayerInteractor(채집), ResourceNode, ResourceNodeRegistry, TreeChopFX, ScrapFX, FoodFX, ResourcePickupFX, HUDController(자원 표시)

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

- **나무 베기 (2026-11-30):** `Logging` 타입 노드(나무 6종)는 3초 게이지 대신 도끼질 횟수로 채집 — `PlayerInteractor.ChopTree`.
  `logging.fbx`(임시 Mixamo 클립, 나중에 교체 예정) 23/50프레임에 `AnimationEvent_ChopHit` → `CharacterVisual`의 `PlayerChopEventRelay`
  → `PlayerInteractor.OnChopHit()`. `GatherLogging` 상태 속도 1.5 (3번 ≈ 2.7초). 횟수 `chopsToFell`(3, 도끼 업그레이드로 줄이는 건 **Planned**).
  이벤트가 `chopFallbackSeconds`(2.5초) 안 오면 1타로 셈(이동 잠금 상태로 멈추지 않게). 클립을 바꾸면 새 클립에도 이벤트를 넣을 것.
  타격마다: `SimpleShake.Wobble`(밑동 기준 플레이어 반대쪽으로 3° 흔들림, 비활성화 시 원위치) + `TreeChopFX.PlayChop` — 나뭇조각(큐브 메시
  파티클, 지면 튕김)·가끔 나뭇가지·수관에서 나뭇잎(양면 Quad, 노이즈로 팔랑임, 땅에 붙음)·작은 갈색 먼지. 마지막 타격: 진짜 노드는 기존대로
  즉시 소진(`DepleteResourceNode`, 저장/재생성 경로 그대로)하고 `TreeChopFX.PlayFall`이 메시 복사본을 만들어 플레이어 반대쪽으로 1초간 쓰러뜨림
  → 쿵(줄기 따라 먼지 16개, 나뭇잎 36장, 화면 흔들림 0.3 = 새 `CameraFollow.Shake`) → 0.5초 뒤 1.2초간 땅으로 가라앉고 삭제.
  이펙트는 `Resources/TreeChop`(자식 Chips/Twigs/Leaves/Dust, 공유 인스턴스 1개에 Emit, BloodHitFX 방식). 텍스처 `Art/VFX/Tree/Leaf.png`는
  스크립트로 생성한 흰색+알파(색은 파티클 startColor). 먼지(Dust)는 2026-12-01부터 `Art/VFX/Tree/SmokeySteam.tif`(Particle Pack에서 복사,
  Unity Companion License, 1024) 8×8 시트에서 입자마다 무작위 1칸(플립북 재생 없음); 예전 `Puff.png`는 미사용, 머티리얼 3개 모두 URP Particles/Lit. 나뭇잎 색은 `ResourceNode.leafColor`
  (프리팹별로 텍스처 윗부분 초록 평균에서 뽑음), `dropsLeaves`는 NoLeafTree만 꺼짐. 수량/타이밍 상수는 `TreeChopFX` 상단, 입자 모양은 프리팹.
  소리 칸 `chopSounds`/`treeFallSounds`(PlayerInteractor, 파일 없음). 도끼 모델 없음(맨손 모션) — **Planned**.
  — **Reported implemented** (컴파일 + 에셋/이벤트/속도 확인만, Play Mode 미확인, 사용자 확인 전).
- **고철 뒤지기 (2026-12-01):** `Scrap` 타입 노드는 3초 게이지 대신 뒤지기 횟수로 채집 — `PlayerInteractor.RummageScrap`.
  `scrapPullInterval`(0.6초 고정)마다 1회 "철컥", `scrapPullsToCollect`(5회 = 3초; 고철 도구 업그레이드로 횟수를 줄이는 건 **Planned**, 간격은 그대로).
  애니메이션 이벤트 없음(`PickUp.fbx`는 반복 안 되는 7초 Mixamo 클립) — 반복되는 뒤지기 애니로 바꾸면 나무처럼 이벤트로 맞출 것.
  철컥마다: `SimpleShake.Shake(0.2, 0.06)` + `ScrapFX.PlayPull` — 금속 조각(큐브 메시, 판/막대/알갱이 모양, 강철·검은 철·녹·주석 색, 지면 튕김) 3~5개,
  75% 확률로 불꽃 3~5줄(2026-12-06 키움: 굵기 0.3~0.4m, 수명 0.2~0.5초, 길이 계수 velocityScale 0.08, 속도 4~8 — 망치질 스파크도 같은 시스템이라 같이 커짐; `ScrapSparks.mat` Base Color ×3 HDR이라 전역 Bloom으로 번짐), 회색 먼지. 마지막: 노드는 기존대로 즉시 소진, `ScrapFX.PlayCollect`가 메시 복사본을 0.08초 부풀렸다 0.25초에 쪼그라뜨려 삭제 +
  조각 10·불꽃 5·연기 6 (플레이어로 날아가는 건 아래 자원 획득 연출이 담당). 이펙트 `Resources/ScrapRummage`
  (Bits/Sparks/Dust, 공유 인스턴스), 머티리얼 `Art/VFX/Scrap/`(ScrapBits Particles/Lit 금속, ScrapSparks Unlit 가산 + `SparkParticle.tif` Particle Pack 복사본),
  먼지는 나무와 같은 `TreeDust.mat`. 수치는 `ScrapFX` 상단 const. 소리 칸 `scrapPullSounds`/`scrapCollectSounds`(파일 없음).
  — **Reported implemented** (컴파일 + 프리팹 생성 확인만, Play Mode 미확인, 사용자 확인 전).
- **음식 줍기 (2026-12-02):** 고철과 같은 코루틴 `PlayerInteractor.RummageNode`(Logging 외 모든 노드; 예전 3초 게이지 `GatherResourceOverTime`/
  `gatherDurationSeconds`는 삭제). 음식은 `foodPullInterval`(0.5초)마다 "덜그럭" × `foodPullsToCollect`(2) = 1초. 덜그럭마다 캔이
  `SimpleShake.Wobble`(무작위 방향 `foodWobbleAngle` 10°) + `FoodFX.PlayPull`(캔 밑 갈색 연기 마스크 먼지 2~3). 마지막: 노드 즉시 소진,
  `FoodFX.PlayCollect`가 캔 복사본을 찌그러뜨렸다(0.08초) 늘어나며 0.7m 튀어오르고(0.3초, 회전) 꼭대기에서 반짝이 별 8 + 흰 연기 4와 함께 0.1초에 사라짐
  → `ResourcePickupFX` 빨간 구 토큰. 평소엔 캔 프리팹(BeanCan_WUI/TunaCan_WUI) 자식 `Glint` 파티클(로컬, 초당 0.3~0.8개, 최대 3)이 반짝임 —
  `FoodGlint`가 `OnPhaseChanged`로 Day에만 재생(폴링 없음), 소진되면 노드와 함께 숨음. 이펙트 `Resources/FoodPickup`(Dust/Stars),
  `Art/VFX/Food/Twinkle.png`(Particle Pack 복사본) + `FoodStars.mat`(Unlit 가산). 수치는 `FoodFX` 상단 const, 반짝임 빈도는 프리팹 `Glint` Emission.
  소리 칸 `foodPullSounds`/`foodCollectSounds`(파일 없음). 먹을 때(`PlayerConsume`) 이펙트는 **Planned**.
  — **Reported implemented** (컴파일 + 프리팹 생성 확인만, Play Mode 미확인, 사용자 확인 전).

- **채집 시 자원 바라보기 (2026-12-02):** `BeginGatherState`가 `PlayerMovement.SetMovementLocked(true, 노드 방향)`을 넘기면 잠긴 동안
  몸이 그 방향(XZ)으로 `rotationSpeed`(10)로 부드럽게 돔 (나무/고철/음식 공통). 방향 없이 잠그면(GameOver 등) 지금 방향 유지.
  — **Reported implemented** (컴파일만 확인, Play Mode 미확인).
- **자원 획득 연출 (2026-12-01, 3D 토큰 → 2D 아이콘 혼합):** `ResourceNode.OnInteract`가 자원을 더한 직후 `ResourcePickupFX.Play`
  (모든 자원 공통 — 나무/고철/음식). 토큰은 획득량 1개당 1개(최대 8, 넘으면 마지막 토큰이 나머지), 크기 ×5(`TokenSizeMultiplier`),
  0.08초 간격으로 노드에서 튀어올라 한 번 튕기고(0.55초) 플레이어 가슴으로 빨려든 뒤(0.3초),
  그 화면 위치에서 HUD 슬롯 아이콘 스프라이트가 생겨 해당 슬롯 `Icon`으로 포물선 비행(0.5초) → 슬롯 아이콘 튕김. 토큰은 임시 기본 도형:
  나무 = 밝은 갈색 원기둥, 고철 = 회색 원판(금속), 음식 = 빨간 구 (런타임 URP Lit 머티리얼; 진짜 모델은 **Planned**).
  자원 데이터는 즉시 더해지고 HUD 숫자만 늦게 오름 — `HUDController`가 `ResourcePickupFX.PendingDisplay(type)`를 빼서 표시, 아이콘이 도착할 때마다
  토큰 몫만큼 줄어듦(인스턴스가 사라지면 0). HUD 슬롯 아이콘은 `HUDController.GetResourceIcon`(CountText 형제 `Icon`).
  획득량 = 각 노드 프리팹 `ResourceNode.amount`(2026-12-01 현재 전부 1, 씬 오버라이드 없음). 도구 업그레이드로 획득량 늘리기는 **Planned**
  (`OnInteract`에서 amount에 보너스를 더하면 토큰·HUD가 자동으로 따라감).
  수치는 `ResourcePickupFX` 상단 const. — **Reported implemented** (컴파일 + 아이콘 조회 확인만, Play Mode 미확인, 사용자 확인 전).

## 자원 노드 소진 + 재생성 (Backlog에서 옮김)

- **자원 노드 소진 + 재생성 — 구현 완료, Verified (2026-10-04 플레이테스트:
  채집→소진, 3~5일 뒤 재생성, 재생성 노드 재채집, GameOver 재시도 복원).**
  `ResourceNodeRegistry`(GameManager 소유) + `Tools/Cute Carnage/Assign Resource
  Node PersistentIds` 메뉴(Day.unity 336개 부여 완료). 새 자원 노드를 배치하면
  이 메뉴를 다시 실행할 것. 소진 목록은 DayCheckpoint와 함께 `SaveSystem`으로 디스크 저장됨.
  확정 설계 (2026-09-29):
  - 맵에 보이는 나무/스크랩/음식은 거의 전부 채집 가능. 숲 나무를 캐서 길이
    뚫리는 것도 의도된 것 (Day 시간 제한이 채집량을 제한).
  - **모든 자원은 1회 채집으로 소진** (부분 채집/남은 양 저장 없음).
  - 재생성까지 3~5일. **재생성 날짜(respawnDay)는 채집하는 순간 한 번만 굴려서
    저장**하고 이후 다시 굴리지 않음 (재시도 시 결과가 바뀌지 않도록).
  - 저장은 **delta save**: 캐진 노드만 `PersistentId -> respawnDay`로 기록, 손대지
    않은 노드는 저장 안 함. 중앙 **registry** 하나가 목록을 관리.
  - `GameManager.OnPhaseChanged`(Day 진입) 시 single-shot으로 캐진 목록만 훑어
    날짜 된 노드를 복구. 복구 자리에 플레이어/건물 등이 있으면 미룸.
  - `DayCheckpoint`에 캐진 목록 사본을 포함(재시도 시 복원).
  - 착수 시 첫 단계로 씬의 모든 ResourceNode 인스턴스에 PersistentId를 일괄
    부여(+중복 검사)하는 에디터 메뉴를 만들 것 — 프리팹 에셋에 붙이면 모든
    인스턴스가 같은 ID를 공유하므로 금지.


**마을 음식 재배치 (2026-12-10, 사용자 요청):** 남쪽 마을 음식 88 → 50. 밭(`Farm2&Props (1)(2)`)에 5+5, 건물 안 40
(집 35 + Barn 3 + Church 2; 집은 `InteriorTrigger` 안쪽 바닥에 1개씩, 거리 80m 이내 12 / 80~140m 16 / 140m+ 12). 기존 노드를 옮겼고
(PersistentId 유지) 38개는 삭제. 교회는 `WaterBlockers`(y=3 보이지 않는 막대)에 레이가 맞지 않게 `WallCollider_Floor`(상단 y≈1.2) 기준으로 놓음.
— **Reported implemented** (에디터 집계로 확인, Play Mode 미확인).

**(2026-12-23, 사용자 요청) 마을 음식 51 → 34, 스크랩 53 → 69.** 아래 개수는 옛 값.

**자원 노드 폴더 정리 (2026-12-10):** 마을 = `Map_Blockout/Zone_South_RuinedVillage/Resources/{Woods 257, Foods 21, Scraps 50}`,
마트 = `Zone_West_MallStore/Resources/Foods`(41, `Mall_1F`/프리팹 바깥 형제 그룹이라 PersistentId가 프리팹으로 안 올라감). 코드가 그룹 이름에 의존하지 않고
PersistentId는 컴포넌트 값이라 계층을 옮겨도 안전. 마을 음식 50 중 29개는 `Farms/Farm2&Props (1)(2)` **프리팹 인스턴스 안**이라 폴더로 못 옮김(언팩 필요).
홈베이스 근처 노드(나무 25·음식 3·고철 3)와 숲 나무 261은 아직 안 정리.
