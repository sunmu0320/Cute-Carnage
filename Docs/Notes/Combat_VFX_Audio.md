# 전투 · 이펙트 · 사운드

관련 코드/에셋: PlayerAutoCombat, CharacterVisual, BowAimTwist, Pebble, BloodHitFX, BloodGroundStains, SfxPlayer, DefaultVolumeProfile

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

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

- **플레이어 사격 애니메이션 (2026-11-01):** 사거리 안에 대상이 있으면 몸 전체가 대상 쪽으로 부드럽게 돌고
  (`PlayerAutoCombat.TryGetFacingDirection` → `PlayerMovement.Rotate`), 이동은 입력 방향 그대로, 다리는 걷기/idle.
  `PlayerLocomotion.controller`의 `UpperBodyShoot` 레이어(`UpperBodyMask` 상체만, Override, 대상 있을 때 weight 1로
  블렌드)에서 발사마다 `Shoot` 트리거 → Recoil → Draw (Mixamo `Longbow Aiming Pack`, Humanoid로 Hansoo 아바타 복사).
  Mixamo 활 클립은 골반이 ~90° 돌아 있어 `CharacterVisual`의 `BowAimTwist`가 LateUpdate에서 척추를 비틀어
  왼팔(어깨→손)을 정면에 맞춤. 새총은 왼손: `WeaponHoldPoint`가 `mixamorig:LeftHandIndex1` 밑(오른손 값의
  bone-local X 미러), 모양은 `PlayerWeaponController` Weapon Visual Offsets (게임 시작 시 생성되므로 Play 중엔
  `BirdShot(Clone)` Transform으로 맞춰 보고 오프셋에 옮겨 적을 것). 뒷걸음/옆걸음 애니는 보류(Planned).
  — **Verified** (Play Mode 확인 + 사용자가 조준 방향·손 위치 확인).

