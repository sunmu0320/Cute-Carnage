# Cute Carnage — Claude Code Instructions

이 프로젝트 작업 시 다음을 항상 지켜라:

1. 코드 수정 전 반드시 현재 리포지토리 상태를 먼저 확인하고 보고할 것.
   추측하지 말고 실제 파일을 읽어라.
2. 다음 네 가지를 구분해서 보고할 것:
   - Verified (실제 플레이테스트/명시적 확인됨)
   - Reported implemented (이전에 구현됐다고 보고됐으나 재확인 필요)
   - Approved design (설계는 확정, 미구현일 수 있음)
   - Planned (미래 작업, 현재 기능 아님)
3. 승인된 설계나 아키텍처 결정을 조용히 뒤집지 말 것. 충돌이 있으면
   설명하고 먼저 물어볼 것.
4. 큰 변경 전에는 계획을 먼저 설명하고 승인을 받은 뒤 실제 코드를 작성할 것.
5. Persistent ID, 슬롯 계층 구조, 데이터 ID는 마이그레이션에 민감하니
   함부로 재생성/변경하지 말 것.
6. UI/데이터 상태는 매 프레임 폴링하지 말 것 (Update()에서 매 프레임
   체크/갱신 금지). 대신 값이 실제로 바뀔 때만 한 번 발화하는
   이벤트 기반, single-shot 갱신을 우선할 것
   (예: OnPhaseChanged, OnDayEnded, 리소스 변경 이벤트 등).
7. Night은 오직 마지막으로 설정된 웨이브가 전부 스폰되고, 스폰된 좀비가
   전부 죽었을 때만 끝난다. 이를 조기 종료시키는 별도 타이머를
   추가하지 말 것 — `SimpleZombieSpawner`가 Day 전환을 요청하는
   유일한 주체다. **단, 예외 한 가지(승인됨):** `BaseCore`가 파괴되어
   `GameManager`가 `GamePhase.GameOver`로 전환된 뒤 플레이어가
   Continue를 눌러 `RetryCurrentDay()`가 호출되는 경우는 Night 클리어
   조기종료가 아니라 패배 후 같은 Day 재시도이므로 Day로 직접 전환한다.
   이 경로 외에 Day 전환을 추가로 만들지 말 것.
   (참고: 7번째 Night 클리어 시 Spawner가 부른 `TransitionToDay()` 안에서
   Day 대신 `EnterVictory()`로 게임이 끝난다 — 새 Day 전환 경로가 아님.)
   (2026-10-29: 스트림은 마지막 웨이브 시작 + `streamTailSeconds`(15초)까지 나오고,
   그 꼬리가 끝나기 전엔 Night이 끝나지 않는다 — 종료를 늦추는 조건이지 조기종료가 아님.)

## 현재 아키텍처 (확정)

Day/Night 분리 씬 → 단일 씬 마이그레이션은 **완료됨**. 코드 감사로 확인:
`GameManager`에 `SceneManager.LoadScene` 호출 없음, `DontDestroyOnLoad`
전체 삭제됨, Day/Night은 단일 영구 씬 안에서 `dayRoot`/`nightRoot`
활성화 토글로 전환됨. 씬 리로드가 없으므로 오브젝트는 파괴되지 않고,
펜스/타워/Base Core 손상 상태는 씬 전환 사이에 자연히 유지된다.
`BaseManager`는 현재 빈 스텁이며 (캡처/적용할 대상이 없으므로),
`BaseRuntimeState`는 `baseLevel`/`baseUpgradeId`만 보유한다.

**게임 흐름 (2026-10-05 구현):** `MainMenu.unity`(빌드 인덱스 0, 타이틀
"Press any key" → 메뉴: Continue / New Game / Settings / Quit) →
`Day.unity`(게임 세계, 단일 씬). 씬 로드는 메뉴 진입/복귀 때만 UI
(`MainMenuUI`, `GameOverPanelUI`)에서 하고 `GameManager`는 여전히
`LoadScene`을 호출하지 않는다.
- **Victory:** `GamePhase.Victory` (`GameManager.FinalDay = 7`). 7번째 밤
  클리어 → GameOver와 같은 정지 → 2초 뒤 `GameOverPanelUI`가 "YOU SURVIVED
  7 NIGHTS" 표시 → 클릭 시 MainMenu. Victory 시 저장 삭제.
- **자동 저장 (슬롯 1개):** `SaveSystem` — 매 Day 시작의 `DayCheckpoint`를
  `persistentDataPath/save.json`에 기록(임시파일 후 교체, version 체크).
  Continue는 `SaveSystem.LoadOnNextStart`를 세우고 `GameManager.Start()`가
  재시도 복원 경로로 복원. Fence는 FenceData 대신 tier 번호로 저장하고
  `FenceSlot.FenceDataForTier()`로 복원. 저장이 있는 상태에서 New Game은
  덮어쓰기 확인 팝업을 띄움.
- **플레이어 시작 위치:** 새 게임(이어하기가 아닌 모든 시작, 에디터에서 Day
  직접 Play 포함) → `playerRespawnPoint`. 이어하기 → 저장된 Day 시작 위치/
  방향(`DayCheckpoint.playerPosition/playerYaw`, 포즈 없는 예전 저장은 씬
  위치). GameOver 재시도 → `playerRespawnPoint`. 이동은 `TeleportPlayer()`
  하나로 처리.
- **Esc 일시정지 메뉴:** `PauseMenuUI` (`UIRoot` 프리팹 안 `PauseMenuCanvas`,
  sortOrder 50). Resume / Settings / Main Menu / Quit Game, 뒤의 둘은 확인
  팝업("이번 Day 시작 이후 진행은 저장 안 됨"). `Time.timeScale = 0` +
  `PlayerInteractor`/`PlayerConsume` 비활성. `[DefaultExecutionOrder(-100)]`로
  Structure 패널이 열려 있으면 Esc를 그 패널에 양보,
  GameOver/Victory 중엔 무시. 설정 UI는 공용 `SettingsPanelUI`(메인·일시정지
  메뉴 공유, PlayerPrefs).
- ℹ️ `Day.unity` 저장 시 UIRoot 인스턴스의 RectTransform 오버라이드 약 170개
  (m_AnchorMin.y/m_AnchorMax.y/m_AnchoredPosition)가 0으로 바뀌는 diff가 생긴다. 확인 결과
  (2026-10-18) 전부 Horizontal/VerticalLayoutGroup 자식의 **driven 속성**이라 Unity가 저장 때
  0으로 쓰는 정상 동작이고, 런타임에 레이아웃이 다시 계산하므로 무해하다. 되돌리지 말 것
  (되돌려도 다음 저장 때 다시 0이 됨). 그 외 오버라이드가 바뀌었는지만 diff로 확인할 것.
  에디터에서 Day 씬을 직접 Play하면 새 게임 취급 → 기존 저장을 Day 1로
  덮어씀 (저장 유지 테스트는 MainMenu에서 시작).
- 위 항목들(메뉴/Victory/저장/시작 위치/일시정지) — **Reported implemented.** Claude가 Play
  Mode 자동 테스트로 확인(Day/자원/T2 펜스 HP/소진 노드 복원, 확인 팝업,
  Victory 시 삭제, 포즈 저장·복원, 새 게임/재시도 리스폰, 일시정지 버튼
  흐름). 사용자가 "잘 된 것 같다"고 했으나 항목별 실제 키/마우스 플레이테스트
  (특히 Esc 키 동작)는 명시적으로 확인 안 됨.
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
  — **Reported implemented** (Play Mode 자동 테스트 + 사용자가 HUD 가시성 OK).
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
- **전역 Bloom (2026-12-06):** 씬 Volume이 아니라 URP 기본 프로필 `Assets/Settings/DefaultVolumeProfile.asset`(Graphics 설정의 Default Volume Profile, 모든 씬 공통)의 Bloom을 켬 — intensity 0.8, threshold 1.0, scatter 0.7. 밝기 1 이하는 안 번지므로 **이펙트를 빛나게 하려면 머티리얼/파티클 색을 1보다 크게(HDR)** 줄 것. 주변을 밝히는 건 Bloom이 아니라 실제 Light. 건물/나무 등 Tripo 머티리얼 24종은 Emission이 켜져 있지만 맵(`Image_3`)이 검정이라 안 번짐. UI는 Screen Space Overlay라 영향 없음. 밤에만 더 세게는 `NightVolumeProfile`에 Bloom 추가(**Planned**). — **Reported implemented** (평소 화면 캡처로 뿌옇지 않음 확인; 스파크 번짐은 Play Mode 미확인).
- **사운드 (2026-11-01):** 모든 1회성 효과음은 `SfxPlayer.Play(clip 또는 clip[], 위치, 볼륨)` 하나로 재생
  (첫 사용 시 자동 생성, AudioSource 24개 풀, 같은 소리 최소 간격 기본 0.08초, 피치 ±10%, timeScale 0이면 무음,
  마스터 볼륨 = `AudioListener.volume`). 좀비 소리 칸은 `ZombieData`(emergeScream/hit/death/attackImpact, 비면 무음).
  플레이어 발소리는 `CharacterVisual`의 `PlayerFootsteps` — Walking/Running FBX import 설정의 애니메이션 이벤트
  (`AnimationEvent_Footstep`, 발 닿는 프레임)로 재생, 블렌드 중엔 가중치 > 0.5 클립만. 소리 파일은
  `Assets/Audio/` (원본은 `Raw/`, 사용자 제공, Freesound CC0). — **Verified** (발소리: Play Mode 확인 + 사용자 청취 OK;
  좀비 소리는 파일 없음).
  좀비 소리 (2026-11-02, `Assets/Audio/Zombie/`): `ZombieData` — `emergeScreams`(Scream1~4, Tank는 TankScream2·3),
  `attackSounds`(claw_strike1~3, 공격 명중 순간), `groanSounds`(ZombiePain1~4, 맞을 때 전 좀비 공용 3~7초 무작위 쿨다운으로
  가끔만), `hitSound`(모든 타격음 — 파일 아직 없음). 웨이브 시작 = `SimpleZombieSpawner.waveStartScreams`(WaveStartScream1~6,
  웨이브가 50m 밖이라 리스너에서 웨이브 방향 10m 지점에서 재생; 파일은 원본 대비 약 +10dB 키움(리미터로 최대 -1dB), 원본은 `Raw/`). — **Reported implemented** (Play Mode: pain/claw 재생
  확인; 웨이브 비명은 실제 밤 미확인).
  새총 소리 (2026-11-01): 발사할 때만 `WeaponData.releaseSounds`(Slingshot_Release_02 하나,
  `PlayerAutoCombat.TryAttack`). 당김·피격 소리는 사용자 요청으로 삭제. — **Reported implemented**
  (Play Mode 짧은 확인; 사용자 청취 전).
- **타격 이펙트 (2026-11-02):** `Pebble` 자식 `Trail`(TrailRenderer 0.15초, 도착 시 떼어내 `autodestruct`로 페이드).
  좀비는 데미지마다 `hitFlashSeconds`(0.1) 동안 머티리얼 배열 끝에 `Zombie.hitFlashMaterial`(`Art/VFX/Hit/HitFlash.mat`,
  투명 흰 Unlit)을 덧그림 — 세기 = 그 머티리얼 Base Color 알파(0.38, 사용자 조정; Linear 색공간이라 숫자보다 진해 보임). 플래시 중엔
  틴트 블록을 끄고 `ApplyLook`으로 재적용, 모든 데미지 소스 공통. 피 튀김은
  `Resources/BloodHit` — 2026-11-10부터 무기별 hitVfxPrefab 칸 삭제, `Zombie.TakeDamage(amount, knockDirection, hitPoint)`(방향 있는 모든 타격 = 새총·타워 화살)에서 `BloodHitFX.Play`가 공유 인스턴스 1개를 옮겨 Emit(생성/삭제 없음, 매번 크기 ×0.8~1.25 랜덤). 구성: 루트 = 핏방울(`BloodDrops.png` 2×2, Stretched Billboard), 자식 `Burst` = 피 덩어리(`BloodBurst.png`, 사용자 제공 `blood-png-7163.png` 기반 — 라이선스 확인 필요, `BloodBurstAim`이 날아온 방향으로 돌림), 자식 `Mist` = 붉은 안개. Burst/Mist는 쏜 쪽으로 0.15m 앞. — Reported implemented (사용자 확인 전).
  **죽는 타격 (2026-11-26):** `BloodHitFX.PlayDeath` — 같은 인스턴스로 크기 ×1.5·개수 ×2.5 + 루트 핏방울 40개를 위(4~8m/s)·사방(1.5~5m/s)으로
  분수처럼 뿜음(EmitParams velocity, 수명 0.8~1.2초). 수치는 `BloodHitFX` 상단 const. — Reported implemented (컴파일만 확인, 사용자 확인 전).
  — **Verified** (Play Mode 캡처 + 사용자 확인; 반투명 덧그리기는 2026-11-02 캡처 확인).
- **바닥 핏자국 (2026-11-10):** `BloodGroundStains`(첫 사용 시 자동 생성, 타일별 월드 파티클 4개 — startFrame을 emit마다 바꾸면 기존 파티클 전부 타일이 바뀌어 깜빡이므로 분리)가 방향 있는 타격마다
  (`Zombie.TakeDamage(amount, knockDirection)`) 좀비 발밑→투사체 방향으로 자국 3~4개(죽으면 큰 스프레이 + 4개)를 0.04초 간격으로 순서대로
  바닥에 붙임(레이캐스트, 경사 맞춤, 반투명 0.6이라 겹치면 진해짐). 아틀라스 `Resources/BloodGroundStains.png`(3×2, 위 줄부터: 가까운 자국/줄기/
  잔방울/처치 스프레이/죽음 웅덩이/죽음 사방 튀김. 앞 4칸 원본 `Art/VFX/Hit/BloodSpray/` — 사용자가 받은 무료 PNG, 상업 라이선스 미확인;
  뒤 2칸은 Texture Ninja CC0 `Texture/Blood/BloodFabric01`·`BloodFabricSpatter04`. 6칸 모두 RGB 흰색 + 알파만(색은 전부 스크립트
  startColor — 타일 밝기가 다르면 줄기 타일처럼 검붉게 나와 색이 안 맞음). 3072×2048 → Unity가 4096×2048로 늘려 DXT5,
  maxTextureSize 4096. 2026-11-26: 죽으면 몸 밑에 무작위 회전 사방 튀김(3~4m) → 0.1초 뒤 웅덩이(2.2~2.8m) 추가. ⚠️ 스크립트의 `startFrame`은 0~1 비율 — 예전엔 정수로 넣어 줄기/잔방울이 전부 마지막 타일로
  나왔음, 2026-11-26 `(tile+0.5)/Tiles`로 수정), 머티리얼
  `Resources/BloodGroundStains.mat`(Particles/Lit, 밤엔 어두워짐). 상한 타일당 1000개(넘으면 오래된 100개 삭제). 시스템은 Pause 상태로 둠(시뮬레이션 0, Emit/렌더만) — 순서는 startLifetime을 조금씩 줄여 표시. 다음 밤 시작·GameOver 재시도 때
  지움, 저장 안 함. 크기/거리/색 값은 스크립트 `Queue()`/`Add()` 안 상수. — **Reported implemented** (컴파일만 확인, 사용자 확인 전).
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
- **밤 수리 (2026-12-03, 패널 없음):** 밤에 E = 바로 망치질 수리(`PlayerInteractor.StartNightRepair` → `StartStructureWork`). `NightRepairPanelUI`는 삭제됨. 프롬프트는 가장 가까운 대상 1개 위에 수리 아이콘(`InteractionPromptUIRoot/RepairPrompt`: `RepairIcon` + E 키 배지 + 나무/고철 비용 줄, `InteractablePromptData.isRepair`)으로 뜨고, 비용이 모자라면 아이콘·비용이 빨갛고 E가 안 먹음. 아이콘은 임시 주황 원 — 스프라이트는 사용자가 넣음. — **Reported implemented** (컴파일 + 프리팹 렌더 확인만, Play Mode 미확인).
  **수리 미리보기 (2026-12-03):** HP 바 뒤에 `RepairPreviewFill`(Filled Image, 연한 초록 깜빡임 — 장식이라 규칙 6 예외, 못 사면 빨강)이 현재 HP~+회복량을 그림. 구조물 위 바 = `Placeholder Bar` 프리팹 자식 `RepairPreview`(`WorldGatherBar.SetRepairPreview`), 밤 수리 대상 1개만 — `PlayerInteractor.ShowRepairPreview`가 대상/구매 가능 여부가 바뀔 때만 켜고 끔. 수리 중엔 남은 회복량을 목표선으로 유지. 낮 패널 = `HpPreview`(빌더가 생성, `StructureActionPanelUI.hpPreview`). — **Reported implemented** (컴파일 + 패널 렌더 확인, Play Mode 미확인).
  **수리 진행 (2026-12-03):** 수리는 시작할 때 자원을 내고(기존 `TryRepair*` 호출 후 HP를 되돌림) 회복량을 `repairSeconds`(3초) 동안 일정 속도(1회 회복량 ÷ `repairSeconds`)로 조금씩 채우고 HP가 가득 차면 바로 끝남(15만 비었으면 1.5초; 비용은 그대로 전액). 수리 중엔 타격 퍼프(`PlayHit`) 없이 연기만 꾸준히, 끝날 때 `PlayFinish`로 한 번 팡. 취소되면 그때까지 찬 HP는 유지(자원은 이미 냄). — **Reported implemented** (컴파일만 확인).
- **펜스·타워 망치질 (2026-12-02, 사용자 요청으로 "즉시 설치" 설계 변경):** Day 패널 Upgrade/INSTALL·Repair와 밤 수리 패널 Repair는
  패널을 닫고 `PlayerInteractor.StartStructureWork(slot, isRepair, finish)` 코루틴으로 시간 동안 망치질 → 마지막 타격에 기존
  `TryUpgradeFence/TryUpgradeTower/TryRepairFence/TryRepairTower`를 그대로 호출(자원은 이때 소모, 시작 땐 패널 버튼 활성 조건만).
  수치는 `PlayerInteractor` 인스펙터: 펜스 `fenceBuildSeconds`(2)/`fenceBuildHits`(3), 타워 `towerBuildSeconds`(3)/`towerBuildHits`(4),
  수리 `repairSeconds`(3)/`repairHits`(4, 망치 소리 횟수만) — 간격 = 시간÷횟수, 망치 업그레이드는 횟수 줄이기(**Planned**). 이동 잠금 + 슬롯 바라보기,
  슬롯 위 `buildBarHeight`(2.2m)에 채집 게이지, 애니는 임시로 도끼질(GatherTypeLogging) — 망치 클립은 **Planned**.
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
- **구조물 피격 화면 흔들림 (2026-11-05):** `CameraFollow`가 `StructureDamageEvents.Damaged`를 구독해 trauma를 더함
  (BaseCore 0.6 / ArrowTower 0.45 / 펜스 0.35, 최대 1). 구조물마다 0.5초에 1번만, 플레이어에서 10m 안은 100% → 30m에서 0.
  흔들림 = trauma² × 0.25m 위치만(회전 없음), 초당 3씩 감소. 흔들리는 동안만 계산(규칙 6 장식 예외), timeScale 0·자유 카메라(F8)에선 없음.
  설정 `Screen Shake` 토글(`SettingsPanelUI`, PlayerPrefs `settings.screenShake`, 메인·일시정지 메뉴 둘 다). 부서질 때도 같은 세기
  — 부서질 때 더 세게는 **Planned**. — **Reported implemented** (Play Mode: 세기·쿨다운·거리 감쇠·끄기 값 확인; 체감은 사용자 확인 전).
- **좀비 피격 반응 (2026-11-02):** `Zombie.TakeDamage(amount, knockDirection)` — 방향이 있으면(돌멩이) 0.15초 동안
  `knockbackDistance`(0.3m) × `ZombieData.knockbackMultiplier`(Tank 0.3) 밀림, 그동안 이동·공격 안 함. 상체 젖히기는
  애니메이션 클립/레이어 없이 LateUpdate에서 Spine/Chest/Neck/Head를 미는 방향으로 `hitLeanAngle`(20°) 기울였다
  `hitLeanSeconds`(0.5)에 걸쳐 복귀 (방향 없는 데미지는 앞에서 맞은 것처럼 뒤로). 휴머노이드 Override 레이어는 빈
  상태에서도 기본 포즈로 덮어써서 클립 방식은 폐기 — `Zombie Reaction Hit(_Simple).fbx`는 미사용. 등장 중/Frozen/
  죽는 타격은 넉백·젖히기 없음. — **Reported implemented** (Play Mode: 넉백 0.304m, 네 방향 젖힘 방향 확인; 사용자 직접 확인 전).
- **플레이어 사격 애니메이션 (2026-11-01):** 사거리 안에 대상이 있으면 몸 전체가 대상 쪽으로 부드럽게 돌고
  (`PlayerAutoCombat.TryGetFacingDirection` → `PlayerMovement.Rotate`), 이동은 입력 방향 그대로, 다리는 걷기/idle.
  `PlayerLocomotion.controller`의 `UpperBodyShoot` 레이어(`UpperBodyMask` 상체만, Override, 대상 있을 때 weight 1로
  블렌드)에서 발사마다 `Shoot` 트리거 → Recoil → Draw (Mixamo `Longbow Aiming Pack`, Humanoid로 Hansoo 아바타 복사).
  Mixamo 활 클립은 골반이 ~90° 돌아 있어 `CharacterVisual`의 `BowAimTwist`가 LateUpdate에서 척추를 비틀어
  왼팔(어깨→손)을 정면에 맞춤. 새총은 왼손: `WeaponHoldPoint`가 `mixamorig:LeftHandIndex1` 밑(오른손 값의
  bone-local X 미러), 모양은 `PlayerWeaponController` Weapon Visual Offsets (게임 시작 시 생성되므로 Play 중엔
  `BirdShot(Clone)` Transform으로 맞춰 보고 오프셋에 옮겨 적을 것). 뒷걸음/옆걸음 애니는 보류(Planned).
  — **Verified** (Play Mode 확인 + 사용자가 조준 방향·손 위치 확인).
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

`Single_Scene_Migration_Proposal.md`는 이 마이그레이션이 완료되기 전에
작성된 계획 문서로, 지금은 **참조용 과거 작업물**이다 — 더 이상
"진행 중인 작업"이 아니므로 최우선으로 읽을 필요는 없다.

**알려진 확정 gap (구현 필요, 방향은 이미 설계 문서에 있음):**
- ~~`BaseCore.TakeDamage()`가 HP 0 도달 시 `Debug.Log`만 남기고 실제
  게임오버 처리/이벤트가 없음~~, ~~플레이어 사망 시 아무 처리 없음~~ —
  베이스 파괴(`BaseCore.OnBaseDestroyed`)와 플레이어 사망
  (`PlayerHealth.onDeath`, 예전엔 구독자 0명이었음) 둘 다
  `GameManager.EnterGameOver()`로 합류 → `GamePhase.GameOver`,
  원인별로 파괴/사망 직후 즉시 정지(플레이어 이동·상호작용·자동전투·
  음식섭취·Hunger 드레인 잠금, 좀비 `SetFrozen`으로 idle 정지,
  스포너/Day타이머 정지, Day/Night 패널 닫기) 후 2~2.5초 뒤에
  `GameOverPanelUI`가 원인별 타이틀("BASE DESTROYED"/"YOU DIED")로 뜸 —
  **Verified.** 베이스 파괴/플레이어 사망 둘 다 실제 플레이테스트로
  타이틀 정확히 뜨는 것 확인됨.
  - 재시도(`RetryCurrentDay()`)는 "Day 시작 시점으로 완전 복원" —
    **Verified.** 자원/Hunger/Fence/Tower 전부 전날 Day 시작 상태로
    복원되는 것 플레이테스트로 확인됨.
    `GameManager`가 매 Day 시작마다(`Start()`/`TransitionToDay()`)
    BaseCore HP, 자원(Wood/Scrap/Food), 플레이어 HP/Hunger, 모든
    Fence/Tower 슬롯의 설치 여부+HP를 PersistentId 기준으로 스냅샷
    (`DayCheckpoint`)해두고, Continue 시 전부 복원. 이 스냅샷/복원
    경로는 여러 시스템(`FenceSlot.RestoreFenceInternal`,
    `TowerSlot.RestoreTowerInternal` 등 새 메서드)에 걸쳐 있음.
    복원 후 플레이어는 `GameManager.playerRespawnPoint`(HomeBase 프리팹
    child `RespawnPoint`)로 이동(Rigidbody 위치 직접 설정) — **Verified.**
  - `GameOverPanelUI`의 Panel Root/Background Button/Continue Hint/
    `Title Text` 모두 씬에 연결됨 (2026-10-05 확인).
- ~~`TowerSlot.EnsureCurrentTowerReference()` 반경 기반 타워 자동 채택~~ — 2026-12-07 죽은 코드로 확인(필드가
  직렬화 안 돼 Awake에서 항상 즉시 리턴, 미리 놓인 타워 0개) 후 삭제. 최적화 감사 결과는 `Docs/Optimization_Audit.md`.
- Fence UI가 Damaged/Destroyed를 구분하지 못함 (`needsRepair`만 존재).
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

**절벽/언덕 툴 (2026-11-19, 에디터 전용):** `GameObject > Cute Carnage > Cliff Shape`로 만들고 Splines 패키지(2.8.4)의
Create Spline 도구로 점을 찍음 (Inspector `Draw Points` 버튼이 켜 줌, `Edit Points` = Spline 컨텍스트 + Move). 닫힌 스플라인 = 고원, 열린 스플라인 = `thickness` 폭 능선. `CliffShape`는 수치만 보관(런타임 코드 없음),
`CliffMeshBuilder`(Editor)가 윗면(잔디/자갈, `Cute Carnage/Cliff Top` 셰이더, 월드 XZ)+벽(URP Lit, `Texture/Seamless Faceted Cliff Rock Wall.png` + 그레이스케일에서 만든 `_Normal` 사본, Tiling 0.1 = 10m, UV는 미터 단위; 사용자가 GPT로 생성)
메시와 노이즈 없는 기둥 콜라이더를 만들어 `Assets/Generated/Cliffs/Cliff_<guid>.asset` 하나에 저장. 스플라인/수치/Undo 변경 0.3초 뒤
1회 재생성(`CliffRebuild`), `Tools/Cute Carnage/Rebuild All Cliffs`. 머티리얼 `Assets/Art/Materials/Cliff/`. 절벽 삭제 시 메시 asset은
남으므로 직접 지울 것. ⚠️ 좀비와 돌멩이 탄환은 transform 이동이라 절벽을 통과함 — 플레이어만 막힘 (NavMesh는 지역 좀비 작업 때 Planned).
점은 항상 지형에 붙음(추가/이동 시 카메라 광선이 지형과 만나는 곳, 멀면 수직 낙하). 윗면 가장자리는 바위 띠(`rimWidth`/`rimDrop`,
좁은 도형이면 자동 축소), 잔디는 그 안쪽만. Inspector `Add Lower Tier`(Drop/Spread) = 복제 후 높이↓·외곽 확장(열린 능선은 두께↑), 새 seed/새 asset.
돌 메시 자동 배치(C 단계)는 Planned. — **Reported implemented** (컴파일 + 테스트 고원/능선 생성·캡처 확인 후 삭제; 사용자 직접 사용 전).

**외곽 지형 자동 생성 (2026-11-24, 에디터 전용 1회성 툴):** `Tools/Cute Carnage/Build Perimeter Cliffs` (`Assets/Editor/PerimeterCliffBuilder.cs`).
1차(CliffShape 능선 띠)는 사용자가 "밋밋하다"고 해서 폐기 → **지형 heightmap 방식(A안)**으로 교체. 외곽선 = `MapTerrainMask.png` 외곽 경계를 HomeBase 중심
극좌표 720개 광선으로 읽고 옥타브 펄린으로 안 15m/밖 10m 흔들기 + 서쪽(Mall 쪽) 최대 40m 확장, 보호 구역(남쪽 마을 중 `Resources` 제외 전부,
`Map_Blockout/Roads`, HomeBase의 XZ 박스 + 8m) 안으로는 clamp. 외곽선 바깥 = 폴오프 경사(30m) × 2D 옥타브 노이즈 언덕(최대 16m, 남쪽은 카메라 때문에 5m)
× 계단형 높이 곡선(단 4m, 경사면 35%) — 영상(밥따뚜 절차적 맵 생성)의 펄린/옥타브/폴오프/높이 곡선 그대로. 발치 선도 노이즈로 ±7m 흔듦(보호 구역 쪽은
바깥으로만). 80~110m 밖에서 원래 지형으로 복귀. 물이 외곽에 닿는 곳(폭포·남쪽 호수·동쪽 강 끝)은 원래 테두리 유지(12광선에 걸쳐 섞음).
페인트: 경사 28°↑ 새 레이어 `TL_CliffRock`(절벽 바위 텍스처, 지형에 레이어 추가됨), 14~28° 자갈/흙, 평지는 풀 섞기. 급경사엔 풀 디테일 제거.
넓어진 땅은 옛 테두리 10m 안쪽 페인트·풀 복사(구조물 바닥 아래는 풀 복사 안 함). 바위/나무 자동 배치는 2026-11-25 사용자 요청으로 삭제
(외부 에셋이라 게임과 안 맞음 — 사용자가 자기 나무로 직접 꾸밈). 스크립트의 `BigRocks`/`SmallRocks`/`Trees` 경로 목록은 비어 있고, 비면 배치 안 함
(경로를 넣으면 급경사/발치/평평한 단에 다시 뿌림). `BoundaryWall`(외곽선 6m 밖 투명 양면 MeshCollider, 높이 -10~50m) = 실제 경계.
`RimRocks`(투명 박스 146개) + `RimRock_*_Visual` 비활성화. 수치는 스크립트 상단 const, 다시 실행하면 원래 지형에서 새로 생성(약 7초).
되돌리기 = `Tools/Cute Carnage/Remove Perimeter Cliffs` — 지형 원본(높이·페인트·풀)은 첫 실행 때 `EditorBackups/PerimeterTerrainOriginal.bytes`(Assets 밖)에 저장.
⚠️ Ctrl+Z는 믿지 말 것 — UIRoot의 "Driving RectTransform" Undo 기록이 끼어들어 한 번에 안 돌아감. 편집 영역(x -380~350, z -320~380)을 바꾸면
백업과 크기가 안 맞으므로 먼저 Remove → 백업 파일 삭제 → 수정 → Build. 작업 중 에디터에서 Mall(`Zone_West_MallStore` 자식들)이 x -29m / z +19m 옮겨져 있었음(툴이 한 것 아님, 미저장).
— **Reported implemented** (자동 확인: 남쪽 마을/HomeBase 아래 지형 높이·페인트 변경 0, 보호 콜라이더와 생성 콜라이더 겹침 0, 위/게임 각도 캡처;
사용자 직접 확인 전. Day.unity 저장 안 함).

**서쪽 마트 모듈 (2026-12-06):** 회색 박스 모듈 프리팹 `Assets/Prefabs/Map/Mart/Modules/` — `Wall_4m`/`Wall_2m`/`Wall_Window_4m`/
`Wall_WindowBroken_4m`/`Wall_Door_4m`(문 구멍 2.4×2.6)/`Wall_OpenFrame_4m`(3.4×3.2 개방)/`Corner_Pillar`(0.6)/`Shelf_Unit_2m`(아래 "마트 선반").
규격: 높이 4m, 두께 0.5m, 벽은 피벗 = 벽 중심선의 시작 끝(아래), 로컬 +X로 뻗음, 2m 격자. 모델이 오면 프리팹 안 큐브만 교체(배치된 인스턴스 자동 반영).
유리 `Art/Materials/Graybox/Mat_Graybox_Glass.mat`(URP Lit 투명). 씬: `Mall_1F/Shell`(인스턴스 72개) — 사용자 배치를 2m 격자에 맞춤: 본관 x -180~-132 × z 14~60,
동쪽 입구 z 42~50(OpenFrame×2), 남쪽 출구 x -138~-134, 내부 벽 x -180의 창고 통로 z 44~48, 창고 x -194~-180 × z 24~50, 창고 남쪽 뒷문 x -190~-186.
예전 벽은 `Mall_1F/Walls_Old`(비활성, 비교용 — 필요 없으면 삭제), Floor는 새 외곽에 맞춰 늘림. 카메라 쿼터뷰(yaw 회전)는 보류(사용자 결정).
식량 노드는 마트 프리팹/그룹 밖에 둘 것(Apply 시 PersistentId가 프리팹으로 올라감). — **Reported implemented** (Scene 캡처 확인, 사용자 확인 전).
**마트 벽 아트 (2026-12-06):** `Wall_4m` 프리팹의 큐브를 `Model`(`Art/Buildings/Mart/Mart_Wall_4m.fbx`, 38면/142삼각형, 로컬 x 4 — FBX가 x -4..0으로
미러되어 들어옴) + 루트 BoxCollider(4×4×0.5)로 교체. 사용자가 Tripo로 만든 벽을 단면 측정 → Blender 스크립트로 깨끗한 메시를 새로 만들고, Tripo 텍스처의
판자 8장(2m) 구간을 트림 시트로 구움: `Textures/T_MartWall_BaseColor.png`(1024×2580, 512px/m, 위쪽 4m = 정면 입면, U는 2m마다 반복, 아래 띠들 = 턱/윗면),
`T_MartWall_Normal.png`(Tripo 노멀이 지저분해 색 텍스처의 홈에서 생성), 머티리얼 `M_MartWall.mat`(URP Lit, smoothness 0.2). 단면은 앞뒤 대칭(안쪽 면도 같은 모양 —
그래서 벽 방향을 뒤집어도 됨). 구간 높이: 받침 0~0.16, 빨간 하단 ~1.02, 몰딩 ~1.08, 크림 ~3.33, 처마 턱 ~3.40, 상단 띠 ~3.816, 캡 ~3.88, 철골 홈 ~3.96, 레일 ~4.0.
원본/스크립트(저장소 밖): `OneDrive/Desktop/Cute Carnage/Art/Landscape/West_Mart/Mart_Wall/` — `build_mart_wall.py`(Blender 백그라운드 실행, 단면 SECTIONS가 기준값),
`Clean/Mart_Wall_Clean.blend`.
**7개 모듈 전부 (2026-12-06):** `build_mart_modules.py`(같은 폴더, `build_mart_wall`을 import — 다시 굽지 않음)가 같은 단면·같은 트림 시트로
`Art/Buildings/Mart/Models/Mart_*.fbx` 7개를 만듦. 창/문 구멍은 단면에 맞춤: 창 = 몰딩 위 1.08 ~ 처마 턱 3.33(창틀+가운데 세로살, 유리는 별도 오브젝트 `Glass` →
`M_MartGlass`), 깨진 창 = 유리 조각 4개, 문 = 0.8~3.2 × 높이 2.6(빨간 철문 두 짝: 왼쪽 활짝, 오른쪽 35°; 프리팹 자식 `DoorLeaf_L`/`DoorLeaf_R` BoxCollider 1.1×2.46×0.1 — 문 모양을 바꾸면 각도도 맞출 것), 개방 문틀 = 기둥 0.3 + 위 3.33부터 인방,
기둥 = 단면 깊이+0.03의 사각 기둥(0.63). 잘린 면(창턱 윗면/인방 밑면)과 틀은 회색 한 점 UV, 벽 끝면은 크림 한 점 UV. 프리팹 = `Model`(FBX, 로컬 x = 길이, 기둥 0) +
예전 회색 박스 큐브는 렌더러만 지우고 콜라이더로 남김(Wall_4m만 루트 BoxCollider). 모양을 바꾸려면 스크립트 수정 → 두 스크립트 다시 실행(벽 스크립트는 굽기만) → FBX 복사.
— **Reported implemented** (Scene 캡처: 연속 이음새, 창/입구/뒷문 확인; 사용자 확인 전).
**마트 지붕 (2026-12-07):** 천장 없음(카메라가 위에서 봄), 평지붕만 — 덱 3.5~3.7m(벽 꼭대기 4.0, 캡이 난간 역할), 콜라이더 없음.
타일 프리팹 `Prefabs/Map/Mart/Modules/Roof_4x4`/`Roof_4x2`/`Roof_2x2`/`Roof_Skylight_4x4`/`Roof_SkylightBroken_4x4`/`Roof_Hole_12x12`(3×3칸) — 피벗 = 바닥(y 0)의
최소 x/z 모서리, 타일이 벽 중심선까지 덮어 가장자리는 벽 속에 숨음. FBX `Art/Buildings/Mart/Models/Mart_Roof_*.fbx`(자식 `Roof` = `M_MartRoof`
— GPT 방수 시트 텍스처 `T_MartRoof_BaseColor.png`, 1장 = 4m, UV +0.25로 이음매가 2m 격자에 옴, Base Color 0.85; `Trim` = `M_MartWall` 회색 채광창 턱/빨간 철골;
`Glass` = `M_MartGlass`, 그림자 안 드리움). 채광창 = 2×2m 구멍 + 0.3m 턱 + 유리 피라미드(깨진 건 두 면 없음), 구멍 = 들쭉날쭉한 지름 ~10m(2026-12-07 사용자 요청으로 4배) + 빨간 보 4개(둘은 꺾여 처짐).
원본 스크립트(저장소 밖) `OneDrive/Desktop/Cute Carnage/Art/Landscape/West_Mart/Mart_Roof/build_mart_roof.py`(벽 스크립트의 트림 시트 UV를 import).
씬 `Mall_1F/Roof`: `Roof_Main`(136개, 채광창 5·깨진 채광창 1·구멍 1 = x -160..-148 × z 30..42)·`Roof_Storage`(28개, 오른쪽 열은 4x2를 90° 회전, 구석 2x2).
숨기기 = 기존 `HouseRoofVisibility`에 `keepShadows` 옵션 추가 — 켜면 SetActive 대신 렌더러를 **ShadowsOnly**로(그림자 안 드리우는 유리는 끔).
트리거 `RoofTrigger_Main`/`RoofTrigger_Storage`(Ignore Raycast, 높이 3.5, 벽에서 0.3m 안쪽)가 각자 자기 지붕만 숨김. 이벤트(트리거) 기반, 폴링 없음.
소품(실외기·환기구·해치·안테나·간판 틀)은 Tripo 모델 대기 — **Planned**. 사용자의 `Interior/Checkout_*` 회색 박스(6.7m)가 지붕을 뚫고 나옴.
— **Reported implemented** (Scene 캡처 확인; Play Mode·사용자 확인 전).
**마트 선반 (2026-12-08):** 사용자 GPT 이미지(빈 양면 선반)를 레퍼런스로 Blender에서 새로 만듦(Tripo 아님). 프리팹 `Prefabs/Map/Mart/Modules/`:
`Shelf_Unit_2m`(양면 곤돌라 2×1.2×1.8, 피벗 바닥 중앙 — 예전 회색 박스 프리팹을 같은 GUID로 덮어씀), `Shelf_EndCap`(1.2×0.6×1.8, 빨간 빈 사인판 포함),
`Shelf_Wall_2m`(벽면 2×0.6×2.2) — 한쪽 면 선반은 피벗 = 뒷면 가운데 바닥, 앞 = 로컬 +Z. 각 루트에 BoxCollider. 선반판: 곤돌라 바닥+0.75/1.3, 엔드캡 +0.6/1.05, 벽면 +0.6/1.05/1.5.
머티리얼 `M_MartShelf`(URP Lit, smoothness 0.3) = 트림 시트 `T_MartShelf_BaseColor/Normal.png`(1024×2048: 위 = 타공판 2m 가로 반복, 4cm 간격 사각 구멍 +
1m마다 홈 파인 세로 기둥; 가운데 = 옆판 높이별 크림+빨간 띠(꼭대기에서 0.106~0.29m); 아래 = 단색 칸). 색은 레퍼런스에서 샘플링해 스크립트로 그림, 노멀은 높이맵에서 생성.
상품은 없음(빈 선반) — 상품 색 블록·식량 노드는 따로 올릴 것. 곤돌라를 이어 붙이면 옆판이 두 겹(0.12m)이 됨.
원본(저장소 밖) `OneDrive/Desktop/Cute Carnage/Art/Landscape/West_Mart/Mart_Shelf/` — `shelf_atlas.py`(공용 레이아웃·색), `make_shelf_textures.py`(일반 python),
`build_mart_shelves.py`(Blender).
— **Reported implemented** (Scene 캡처: 근접·게임 시점; 사용자 확인 전).
**매장 선반 배치 (2026-12-08):** 사용자의 회색 박스 배치(`Interior/Shelf_*`)를 그대로 따라 `Mall_1F/Fixtures/<원래 이름>` 아래 108개로 교체 —
벽에서 1.5m 안 박스 = 벽면 선반(뒷면 = 벽 중심선 + 0.26m), 나머지 = 곤돌라 n개(round((길이-1.2)/2)) + 양끝 엔드캡. 교체한 회색 박스는 비활성(삭제 안 함).
창고 안 `Shelf_1 (3)/(4)/(5)`·마트 밖 `Shelf_2 (1)`·`Checkout_*` 박스는 그대로(창고 랙·계산대는 나중에). 겹침 검사 0(선반끼리·Interior·벽 콜라이더).
— **Reported implemented** (위 시점 캡처; Play Mode·사용자 확인 전).
**계산대 (2026-12-08):** 사용자 GPT 이미지 기준 Blender 제작. 프리팹 `Checkout_Counter`(3.04×1×0.95m 몸통 + 등록기 높이 1.62, 짙은 받침/빨간 띠/크림,
리브 벨트, 4×2 키 등록기·화면, 2×3칸 열린 서랍; 피벗 바닥 중앙, 등록기 = 로컬 -X, 계산원 쪽(서랍) = 로컬 +Z, BoxCollider 몸통만)·`Checkout_Stool`(0.42×0.65)·
`Checkout_Stanchion`(높이 1.0, 빨간 줄 끝만 짧게, CapsuleCollider). 머티리얼 `M_MartCheckout` = `T_MartCheckout_BaseColor/Normal.png`(512, 위 = 벨트 리브 1m 가로 반복, 아래 = 단색 칸).
원본 `OneDrive/.../West_Mart/Mart_Checkout/`(`checkout_atlas.py`, `make_checkout_textures.py`, `build_mart_checkout.py`).
씬 `Mall_1F/Fixtures/Checkouts/Lane_0~3` = `Interior/Checkout_0~3` 회색 박스 자리(z 18.6, 비활성으로 둠), 등록기는 남쪽(출구), 계산원은 서쪽, 의자·봉은 레인마다.
다른 `Checkout_0 (1)/(2)/(4)`(긴 박스)·`(5)~(8)`(6.7m 기둥)·`(3)`(창고)은 그대로. — **Reported implemented** (근접 캡처, 겹침 0; 사용자 확인 전).
**냉장고 (2026-12-08):** 사용자 GPT 이미지 기준 Blender 제작, 장식 전용(문 여닫기·손 뻗는 애니 없음 — 식량 노드는 냉장고 앞 바닥에 둘 것).
FBX `Mart_Fridge_2Door.fbx` 하나에 오브젝트 4개: `Body`(2×0.86×2.2m, 크림+빨간 띠 헤더, 짙은 문틀·손잡이, 철망 선반 4단), `Glass`(멀쩡한 유리 → `M_MartGlass`),
`GlassBroken`(들쭉날쭉 구멍 난 유리), `Light`(안쪽 위 조명 띠 → `M_MartFridgeLight`, Emission HDR 1.8~2.0이라 Bloom으로 번짐). 프리팹 `Fridge_2Door`(유리+조명 켬)·
`Fridge_2Door_Broken`(깨진 유리, 조명 꺼짐) — 같은 FBX에서 자식만 켜고 끔. 피벗 = 뒷면 가운데 바닥, 앞 = 로컬 +Z(벽면 선반과 같음), 루트 BoxCollider. 머티리얼 `M_MartFridge` =
64px 단색 칸 텍스처 `T_MartFridge_BaseColor.png`(Point 필터, 노멀 없음). 원본 `OneDrive/.../West_Mart/Mart_Fridge/build_mart_fridge.py`(텍스처까지 Blender 안에서 생성, 색은 상단 COLORS).
배치 안 함. — **Reported implemented** (근접·게임 시점 캡처; 사용자 확인 전).
**실내 기둥 (2026-12-08):** 사용자 GPT 이미지 기준. 프리팹 `Column`(0.4m 사각, 높이 3.5 = 지붕 덱 밑면, 크림 몸통 + 바닥 1.4m 빨간 보호판·모서리 금속 앵글 + 위 0.3m 회색 캡,
피벗 바닥 중앙, BoxCollider 0.45). FBX `Mart_Column.fbx`(110삼각형), `M_MartColumn` = 32px 단색 칸 `T_MartColumn_BaseColor.png`. 원본 `.../West_Mart/Mart_Column/build_mart_column.py`.
배치 안 함. — **Reported implemented** (근접 캡처; 사용자 확인 전).
**창고 랙 (2026-12-09):** 사용자 GPT 이미지(상자 실린 철제 랙) 기준, 상자는 빼고 빈 랙만 — 물건/상자는 사용자가 올려 파밍용으로 씀. 프리팹 `Rack_2m`
(2.0×1.0×2.4m, 짙은 회색 기둥 0.09m + 슬롯 구멍, 주황 보·연결판·볼트, 회색 철판 선반 3단(윗면 바닥+0.24/0.98/1.67) + 맨 위 2.26은 틀만, 받침판;
양쪽이 열림(앞뒤 대칭), 피벗 바닥 중앙, 긴 쪽 = 로컬 X, 루트 BoxCollider 2×2.4×1). FBX `Mart_Rack_2m.fbx`(1370삼각형), `M_MartRack`(M_MartColumn 사본, smoothness 0.35)
= 64px 단색 칸 `T_MartRack_BaseColor.png`. 원본 `.../West_Mart/Mart_Rack/build_mart_rack.py`. 선반 위 물건은 루트 콜라이더(전체 박스) 안에 들어가지만
`PlayerInteractor`는 OverlapSphere로 찾으므로 상호작용은 막히지 않음. 배치 안 함. — **Reported implemented** (근접·게임 시점 캡처; 사용자 확인 전).

**타워 T1~T4 (2026-12-03):** `TowerSlot.TryUpgradeTower` = 설치(빈 칸) 또는 현재 티어의 업그레이드 비용을 내고 `NextTower` 프리팹으로 교체, HP 비율 유지(펜스와 같은 방식, `SpawnTower`가 HP 바도 새 타워에 다시 연결). 티어는 `DayCheckpoint`(`TowerCheckpoint.tier`)와 저장 파일(`TowerSave.tier`, 예전 저장의 0 = T1)에 들어가고 `RestoreTowerInternal(has, tier, hp)`가 `TowerDataForTier`로 그 티어 프리팹을 놓음. 아트가 없어 임시로 기존 타워에 색만 입힘: `Art/Materials/Towers/ArrowTower_T1~4.mat`(원본 Image_0 복사 + Base Color 노랑/초록/파랑/보라), T1 = 기존 `ArrowTower.prefab`, T2~4 = 그 Prefab Variant `ArrowTower_T2~4.prefab`(머티리얼·숫자·towerData만 오버라이드), 머리 위 숫자 `TierLabel`(TextMeshPro 3D, 시작할 때 한 번 카메라를 향함). 데이터 `Data/Towers/ArrowTower_T1~4_Data`(임시 수치 — HP 80/120/170/230, 데미지 7/10/14/19, 간격 1.5/1.3/1.1/0.9초, 사거리 12/13/14/15, 수리 +20/30/40/50 · 비용 W1/W1S1/W2S1/W2S2, 업그레이드 T1→2 W4S2, T2→3 W6S4, T3→4 W8S6). T3부터 Evolve 버튼이 눌리지만 아직 아무것도 안 함(로그만). — **Reported implemented** (컴파일 + 데이터 체인/프리팹 렌더 확인, Play Mode 미확인).

**다음 작업 상태 (2026-11-05):** 좀비 종류 추가(Runner/Boss 등)는 나중에 — Planned. 타워(T2+ 등)는 사용자가 제작 중.

## 참고 문서 (우선순위 순)

1. `Cute_Carnage_GDD_2.0V.md` — 게임 디자인 문서, 확정 기준 문서
2. `Cute_Carnage_Game_Structure_Guide2.0V.md` — 기술 아키텍처 기준 문서, 확정
3. `CLAUDE.md` (이 문서) — 작업 규칙, 확정
- `VFX_Catalog.md` — 프로젝트의 모든 이펙트/파티클 팩 재료(텍스처·메시·머티리얼)와 조립 레시피. 이펙트 작업 시
   팩을 다시 조사하지 말고 이 문서부터 볼 것. 팩을 추가/삭제하면 갱신.
4. `PROJECT_HANDOFF.md`, `Single_Scene_Migration_Proposal.md` — **참조용
   과거 작업물.** 우선 문서 아님. 필요한 내용은 이미 위 세 문서에
   반영되어 있으므로, 위 세 문서와 내용이 충돌하면 위 세 문서를 따를 것.

## graphify (코드 지식 그래프) 사용 규칙

- graphify 그래프(`graphify-out/graph.json`)는 **탐색용**이다. 코드 구조 질문은
  `graphify query "..."`, `graphify explain`, `graphify affected`로 먼저 조회하되,
  코드를 수정하기 전에는 실제 파일을 반드시 읽는다.
- Inspector 연결, UnityEvent, SendMessage/Invoke 문자열 호출, 애니메이션 이벤트,
  Resources/Addressables 로드는 그래프에 나오지 않는다. 영향 범위를 분석할 때는
  해당 클래스명과 메서드명으로 `.unity`, `.prefab`, `.asset` 파일을 grep해서 보완한다.
- 커밋하지 않은 큰 변경 뒤에는 `graphify update .`로 그래프를 갱신한다. 대량 삭제
  후라서 갱신이 거부되면 `--force`를 쓴다.
- `graphify extract`는 항상 `--code-only`로 실행한다. 문서/이미지 분석(LLM 모드)이
  필요해 보이면 실행하지 말고 먼저 사용자에게 묻는다.
- 그래프 출력은 반드시 프로젝트 루트의 `graphify-out/`에 둔다 (`Assets/` 안에 생기면
  Unity가 에셋으로 import함). 추출은 항상 루트에서 `graphify extract . --code-only --out .`
  로 한다 — `Assets`를 스캔 루트로 쓰면 git 훅이 `Assets/graphify-out/`에 결과를 쓴다.
  제외 목록은 루트의 `.graphifyignore` (스캔 루트 폴더의 파일만 읽힘).

## Backlog (정리 후보, 아직 미착수)

- `HUDController.ResolveMissingSources()` (Assets/Scripts/UI/HUDController.cs)
  — `Update()`에서 ~1초 간격(`nextSourceResolveTime`)으로 self-heal 폴링 중.
  규칙 6 위반. 단일 씬 마이그레이션과 무관하게 별도 작업으로 리팩터할 것.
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

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- For codebase questions, first run `graphify query "<question>"` when graphify-out/graph.json exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- Graph refresh follows the Korean rule above (`graphify update .` only after large uncommitted changes; the post-commit hook handles the rest). Never run `cluster-only`/`label` without `--no-label` — they call an LLM.
