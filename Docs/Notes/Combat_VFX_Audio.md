# 전투 · 이펙트 · 사운드

관련 코드/에셋: PlayerAutoCombat, CharacterVisual, BowAimTwist, Pebble, BloodHitFX, BloodGroundStains, SfxPlayer, AmbiencePlayer(환경음), DefaultVolumeProfile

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
  가끔만), `hitSound`(모든 타격음 — `ZombieHit.mp3`, ElevenLabs SFX v3 후보 B, 2026-12-13 좀비 데이터 4개 모두 연결, Combat). 웨이브 시작 = `SimpleZombieSpawner.waveStartScreams`(WaveStartScream1~6,
  웨이브가 50m 밖이라 리스너에서 웨이브 방향 10m 지점에서 재생; 파일은 원본 대비 약 +10dB 키움(리미터로 최대 -1dB), 원본은 `Raw/`). — **Reported implemented** (Play Mode: pain/claw 재생
  확인; 웨이브 비명은 실제 밤 미확인).
  **3D 사운드 1+2단계 (2026-12-10):** `AudioListener`를 카메라에서 떼어 Day 씬 루트 `AudioListener` 오브젝트로 옮김 — `CameraFollow.audioListener`가 LateUpdate에서 플레이어 머리(+`listenerHeight` 1.5m)·카메라 yaw로 맞춤(줌과 무관한 거리감, 화면 좌우 = 스피커 좌우). `SfxPlayer.Play(SfxCategory, ...)` — 카테고리 필수, 모든 소리 spatialBlend 1·Linear rolloff·doppler 0. 거리/중요도는 `Resources/SfxSettings.asset`(ZombieVoice 2~20m, Combat 4~35m, Alert 10~80m, Player 3~20m; 중요도 Zombie<Combat<Player<Alert). 24칸이 꽉 차면 덜 중요한 카테고리 소리를 끊고 재생, 같거나 높으면 새 소리 버림. 매핑: 좀비 비명·신음·죽음=ZombieVoice, 좀비 공격·피격·새총·타워=Combat, 웨이브 비명=Alert(2026-12-10 Loud에서 이름 변경: 크게가 아니라 멀리서 들리게 — `lowpassHz` 2500 + `Alert` 믹서 그룹 야외 SFX Reverb Decay 2.5s·Dry -3dB, `waveStartScreamVolume` 1→0.7(씬 값). 폭발음은 나중 폭발형 타워의 별도 `Explosion` 카테고리, UI 카테고리는 2026-12-15 추가(아래 참고). 소리 추가 전 카테고리 설정을 사용자에게 먼저 승인받을 것), 발소리·채집·망치·나무 쓰러짐=Player. **3+4단계 (2026-12-10):** `Audio/Mixer/GameMixer.mixer` = Master → SFX(ZombieVoice·Combat·Alert·Player·Indoor) / Music — `SfxSettings.mixer`로 연결, 카테고리 이름과 같은 그룹으로 출력(Music은 빈 그룹, 볼륨 슬라이더용 exposed parameter는 아직 없음). `IndoorAudioZone`(콜라이더 없는 박스, center/size, 선택 시 기즈모) — 소리가 시작될 때 한 번만 검사: 존 안에서 난 소리 → `Indoor` 그룹(SFX Reverb, Decay 1.6s, 값은 Audio Mixer 창에서 조절; 이때 카테고리 그룹 페이더는 안 거침), 소리와 리스너가 서로 다른 공간(안/밖, 다른 건물) → `AudioLowPassFilter` `muffleCutoffHz` 1200 + 볼륨 ×`muffleVolume` 0.6. 씬: `IndoorAudioZone_Mart`(루트, `Mall_1F/Shell` 렌더러 경계 = 중심 (-163,2,37), 크기 62.6×4×46.6, 창고 포함). 존별 리버브 프리셋 없음(Indoor 그룹 하나 공유). — Reported implemented (컴파일 확인, Play Mode 미확인; 기존 볼륨 재조정 필요할 수 있음).
  **채집·건설 결과음 (2026-12-13):** ElevenLabs 생성, 게임적 톤. `PlayerRoot` 프리팹 `PlayerInteractor` — `treeFallSounds` = `Audio/Gathering/TreeFall_1~3`(둔탁한 통나무 쿵 — 2026-12-13 풀숲 느낌에서 교체), `scrapCollectSounds` = `ScrapCollect_1` 하나(금속 팅+반짝 — 느낌 다른 두 소리는 혼란스러워 통일, 변화는 피치 ±10%로), `foodCollectSounds` = `FoodCollect_1` 하나(톡+올라가는 반짝, 통일), `buildCompleteSounds` = `Audio/Building/BuildComplete_1`(나무 탁+성공 차임). 모두 Player 카테고리, 볼륨 0.5(기존 0.8~0.9에서 낮춤), -18 LUFS로 맞춤. 도끼질·고철/식량 당기기·망치질 소리는 Blender 애니 작업 뒤 애니 이벤트 타이밍에 맞춰 추가 예정(Planned). — Reported implemented (프리팹 저장 확인, Play Mode 미확인). **2026-12-15:** 소리 칸이 `Data/Gathering/Actions/Gather*.asset`의 `hitSounds`/`completeSounds`로 옮겨짐(채집 리팩터). `GatherFood.hitSounds` = `Audio/Gathering/FoodHit_Low/Mid/High`(통조림 톡, ±2음 변형, -18 LUFS), `hitVolume` 0.5 — Reported implemented.
  **UI 카테고리 (2026-12-15):** `SfxCategory.UI` — 2D(spatialBlend 0, 위치 무시), 실내 존·벽 먹먹함 검사 안 함, `GameMixer` `Master→UI` 그룹, 중요도 4(최고, `SfxSettings.ui`), `ignoreListenerPause`·`timeScale` 0에서도 재생. `SfxPlayer`의 같은 클립 최소 간격은 이제 `Time.unscaledTime` 기준. 채집 소리 칸은 3단계: `GatherActionData.hitSounds`(칠 때마다, Player) → `completeSounds`(노드 다 캤을 때 노드에서, Player) → `arrivalSounds`/`arrivalVolume`(HUD 아이콘이 슬롯에 도착해 커지고 숫자가 오르는 순간, UI). `PlayerGatherController.PlayCompletion`이 `ResourcePickupFX.SetArrivalSound(type, ...)`로 등록. 도끼질 `GatherWood.hitSounds` = `AxeStrike1/2_Low/High`(사용자 제작 AxeStrike1·2를 각각 ±2음). 나무 쓰러짐 `GatherWood.completeSounds` = `WoodFall_1~2`(2026-12-15 사용자 제작 WoodFall·WoodFall2로 교체, 50Hz 저음 쿵 + ~4.7초 여운, 앞뒤 무음 제거, -18 LUFS). 현재: 식량 `completeSounds` = `FoodCollect_1`(노드에서 띠링, 원래대로), `arrivalSounds` = `FoodArrival_1`(사용자 제작 FoodUI1), 고철 = `ScrapArrival_1~2`(사용자 제작 ScrapUI1·2, 앞 무음 제거, -18 LUFS), 나무 = `WoodArrival_1~2`(사용자 제작 WoodObtain1·2, 저음 위주 ~2초, 앞뒤 무음 제거, -18 LUFS). — Reported implemented (컴파일 확인, Play Mode 미확인).
  좀비 죽음 소리 (2026-12-13): `ZombieData.deathSoundChance`(0.4) + `deathSoundGap`(0.25s, 전 좀비 공용) — `Zombie.TryDeathSound`, 신음과 같은 방식. 2026-12-13 사용자가 C(꾸르륵+털썩) 선택 → `deathSounds` 배열(죽을 때마다 무작위 1개)로 바꿈, C + 변형 C1~C4 = 5개를 4개 데이터 모두 연결. 비교용 A·B 파일은 남아 있음(연결 안 됨). ZombieVoice. — Reported implemented (컴파일 확인).
  타워 발사 소리 (2026-12-10): `TowerData.fireSound`/`fireVolume`(기본 0.5) — `ArrowTower.TryFireAtTarget`에서 화살 생성 직후 1회. 당김+팅 2단계는 타워 8개가 1초 안쪽으로 쏘면 시끄러워 사용자가 기각, 화살 슈욱 하나만. 파일 `Audio/Tower/ArrowWhoosh.wav`(ElevenLabs SFX v3 후보 3번 "후웅+휘파람", 앞 무음 잘라 0.55초, 2026-12-13 사용자 선택), Combat 카테고리, T1~T4 데이터 모두 연결·볼륨 0.5. — Reported implemented (컴파일·연결 확인, Play Mode 미확인).
  새총 소리 (2026-11-01): 발사할 때만 `WeaponData.releaseSounds`(Slingshot_Release_02 하나,
  `PlayerAutoCombat.TryAttack`). 당김·피격 소리는 사용자 요청으로 삭제. — **Reported implemented**
  (Play Mode 짧은 확인; 사용자 청취 전).
- **타격 이펙트 (2026-11-02):** `Pebble` 자식 `Trail`(TrailRenderer 0.15초, 도착 시 떼어내 `autodestruct`로 페이드). 화살 타워(2026-12-10): `Arrow.prefab`(모델 프리팹 변형)에도 같은 설정(0.1초, `PebbleTrail.mat`) `Trail` 자식을 추가해 `SimpleProjectile.trail`에 연결 — 스크립트 변경 없음, 위치는 화살 깃 뒤끝·축 위(root local (-0.0225, 0, 0.00245); 메시 축이 피벗에서 z로 0.00245 벗어나 있음). Reported implemented (Play Mode 확인 전).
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

- **환경음 (2026-12-29, Reported implemented — 플레이 확인 전):** Day 씬 루트 `Ambience`의 `AmbiencePlayer`. 바람은 2D 반복음 2개
  (낮 0.2 / 밤 0.35, `OnPhaseChanged`에 3초 교차, 실내는 절반 크기+700Hz, 0.5초마다 실내 검사), SfxPlayer 24채널 밖.
  새소리 7개는 낮에만 4~13초 간격, 플레이어 주변 8~20m, `SfxCategory.Ambience`(5~30m, 중요도 -1, 크기 0.3). 믹서 `Master→Ambience`.
  파일 `Assets/Audio/Ambience/`, 자르는 코드 `ArtSource/Audio/Ambience/cut_ambience.py`. 출처 OpenGameArt CC0: ambient-bird-sounds,
  bird-chirping-sounds, park-ambiences. (storm-arwen-2022는 빗소리로 들려 제외.) 배경 음악은 보류, 까마귀는 `Map_Fill_Plan.md`.
