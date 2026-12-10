# 채집 · 자원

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

