# 밤 · 좀비

관련 코드/에셋: PhaseLighting, NightMist, DayNightHUD, SimpleZombieSpawner, Zombie, ZombieCrowd, EdgeIndicatorUI, StructureHitIndicator, HomeFogZone

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

- **밤 조명/안개:** `PhaseLighting`이 `OnPhaseChanged`로 태양·Night Volume
  (3초)과 Fog·안개 파티클(3초 지연 후 10초)을 보간. 안개는 `PlayerRoot`
  child `NightMist` 파티클 + `NightMist.shader`(soft particle, 화면 중앙
  불규칙 구멍), 펜스 안은 `MistBlocker`(VFXVolume 레이어, 충돌 없음) +
  `MistFadeZone`으로 20%만 유지 — **Verified** (사용자 플레이 확인).

- **Day/Night HUD 다이얼 (2026-10-13):** `DayNightHUD`(HUDCanvas의 `TopCenterStatus`)가
  상단 중앙 다이얼/라벨/바/상세 텍스트를 단독 소유 (`HUDController`의 Day 타이머·DayText 코드는
  삭제됨). `Update()` 없음 — Day는 `DayTimeManager.OnSecondChanged`(초가 바뀔 때만), Night은
  `SimpleZombieSpawner.OnNightProgressChanged`(처치/웨이브 변경 때), 모드는 `OnPhaseChanged`.
  밤 진행도 = (현재 웨이브 인덱스 + 처치/예정 총수)/웨이브 수, 처치는 `Zombie.Died`
  (Die()에서 1회만 발화)로 집계. 아트 적용됨 (2026-10-14): `Art/UI/HUD/DayNightTiner/`
  원본은 보존, HUD는 여백 정리본 `Trimmed/`(해/달/구름/마을/프레임/게이지) + 원본 하늘 3장 사용.
  `Dial/Mask`(Knob 원형 Mask) 안에 하늘(낮/노을 알파/밤)→해·달→구름→마을, 마스크 밖 `Frame`.
  노을 = 낮 진행도 `sunsetStartProgress`(0.8)부터 알파. 구름 이동은 `DayNightClouds`의
  `Update()` — 규칙 6의 의도적 예외(상태 폴링이 아닌 장식 애니메이션, timeScale 0이면 정지).
  **밤 다이얼 시간 기반 (2026-10-29, Night waves Phase 3):** 게이지 = 밤 경과 / (마지막 웨이브 +
  스트림 꼬리), 웨이브마다 노란 마름모 마커(Tank/Boss 웨이브는 빨강), 텍스트 `WAVE n · m:ss` →
  마지막 웨이브 후 `ZOMBIES LEFT n`. 진행 아이콘 `DayNightRunner`(임시 그림 `RunnerPlaceholder.png`)는
  1초마다 목표를 받아 그 사이를 매 프레임 보간 — 구름과 같은 규칙 6 예외(장식, 상태 안 읽음).
  — **Reported implemented** (Play Mode 자동 테스트 + 사용자가 HUD 가시성 OK). 배치·종이 판·밤 색은 2026-12-29 `UI_Skin.md`.
  **좀비 등장 연출 (2026-10-29, Night waves Phase 4):** 화면 안에서 스폰된 스트림 좀비만
  땅속 0.6m에서 1.2초간 솟으며 Getting Up(×1.8) → Scream(×1.4) → 걷기, 총 4.5초 이동·공격 불가
  (`Zombie.emergeDuration`). 흙 조각·먼지는 스포너 prefab 자식 `ZombieEmergeFX`가 공용 파티클에 Emit.
  비명 소리는 `ZombieData.emergeScream` 연결만 됨 (오디오 파일 없음, 사용자가 나중에 추가).
  같은 작업에서 `BasicZombieRoot`의 `Visual/BasicZombie` y를 -1.0 → -0.35로 올림 (모든 좀비 발이
  땅 밑 0.53m에 묻혀 있었음). — **Reported implemented** (Play Mode 자동 테스트 + 사용자 만족 확인).
  **밤 경고 UI (2026-10-29, Night waves Phase 5·6):** 웨이브 5마리가 HomeBase 자식 `ApproachAlarm`
  (반경 30m 트리거)에 들어오면 웨이브당 1번 화면 가장자리 노란 `!` (`EdgeIndicatorUI`). 펜스/타워/BaseCore가
  맞으면 플레이어 둘레 원 위 빨간 호 (`StructureHitIndicator`, `StructureDamageEvents.Report`, 맞을 때마다 2초
  유지). 둘 다 표시 중에만 LateUpdate — 규칙 6 표시 예외. — **Reported implemented** (Play Mode 자동 테스트 + 사용자 확인).
  **2026-11-01 변경:** 대상이 화면 안이어도 계속 표시 — `!`는 플레이어에서 대상 쪽 `onScreenRingRadius`(160)
  위치(더 가까우면 대상 위), 빨간 호는 화면 안 구조물도 표시. — **Verified** (Play Mode 짧은 확인 + 사용자 플레이 확인).
  ⚠️ 커밋된 `Day.unity`는 UIRoot가 비활성(`m_IsActive: 0`, 895fe8b부터)이었고 작업 중 1로 복구함.
  **좀비 군중 간격 (2026-11-01, SC2식):** `ZombieCrowd`(static, 첫 `Zombie.LateUpdate`가 프레임당 1회 실행)가
  공간 해시로 겹친 좀비를 밀어냄(GC 0). 공격 범위 안·등장 중·Frozen 좀비(`IsCrowdAnchored`)는 안 밀리고 걷는
  좀비만 비켜서서 앞줄만 공격, 뒷줄은 대기. 막힌 좀비는 공격 중/대기 중(`IsCrowdWaiting`) 좀비를 끼고 좀비별
  고정 방향(`CrowdSlideSign`)으로 옆으로 미끄러져 빈자리를 찾음. 간격 `Zombie.crowdRadius`(0.4 × bodyScale),
  미끄러짐 `ZombieCrowd.SlideFactor`(1). 걷기 애니는 실제 이동량 기준(막히면 idle). 슬롯 예약 방식은 안 씀.
  — **Verified** (Play Mode 자동 테스트: 겹침 0, BaseCore 공격 12마리·옆면까지 퍼짐 + 사용자 플레이 OK).
  펜스 동시 공격 수가 줄어 밤 밸런스가 바뀜 — `NightSchedule`은 사용자가 조정.

- **좀비 피격 반응 (2026-11-02):** `Zombie.TakeDamage(amount, knockDirection)` — 방향이 있으면(돌멩이) 0.15초 동안
  `knockbackDistance`(0.3m) × `ZombieData.knockbackMultiplier`(Tank 0.3) 밀림, 그동안 이동·공격 안 함. 상체 젖히기는
  애니메이션 클립/레이어 없이 LateUpdate에서 Spine/Chest/Neck/Head를 미는 방향으로 `hitLeanAngle`(프리팹 값 50°) 기울였다
  `hitLeanSeconds`(0.5)에 걸쳐 복귀 (방향 없는 데미지는 앞에서 맞은 것처럼 뒤로). 휴머노이드 Override 레이어는 빈
  상태에서도 기본 포즈로 덮어써서 클립 방식은 폐기 — `Zombie Reaction Hit(_Simple).fbx`는 미사용. 등장 중/Frozen/
  죽는 타격은 넉백·젖히기 없음. — **Reported implemented** (Play Mode: 넉백 0.304m, 네 방향 젖힘 방향 확인; 사용자 직접 확인 전).

- **홈베이스 밤 안개 감소 (2026-10-18):** HomeBase 프리팹 `MistBlocker`(VFXVolume, 파티클 트리거)를
  30×30 Box → Capsule 반지름 28로 교체 (안개 파티클 지름이 18m라 중심이 28m 안이면 흙바닥 ~20m 안쪽을
  덮음; 흙바닥 `TL_Dirt` 반지름 ~23m). 안쪽 파티클은 `MistFadeZone.keepFraction` 0.2.
  새 `HomeFogZone`(Ignore Raycast 레이어, Capsule 반지름 20, 트리거 진입/이탈로
  `PhaseLighting.SetPlayerInHomeZone`) → 거리 안개 밀도 ×`homeZoneFogFactor`(0.2). 거리 안개는
  카메라 거리상 영향이 ~3%라 체감 효과의 대부분은 파티클 쪽. 횃불/라이트는 Planned.
  — **Reported implemented** (Play Mode 자동 테스트: 구역 안/밖 밀도 전환, 시작 시 안쪽 감지,
  구역 안 파티클 알파 ~22%, 캡처 확인; 사용자 직접 플레이는 아직).
  같은 작업에서 Retry가 좀비를 `Destroy`만 해서 `AliveZombieCount`가 안 줄던 버그를
  `Zombie.OnDestroy`로 수정. — **Reported implemented** (Play Mode 자동 테스트로
  Day 0/50%, Night 처치·경계·중복 피격, GameOver→Retry→다음 밤 clear, Night→Day 2, 일시정지 확인;
  사용자 직접 플레이는 아직).


**다음 작업 상태 (2026-11-05):** 좀비 종류 추가(Runner/Boss 등)는 나중에 — Planned. 타워(T2+ 등)는 사용자가 제작 중.


