# Cute Carnage — VFX 카탈로그

> 2026-12-01 작성. 프로젝트에 들어와 있는 모든 파티클 이펙트와 재료(텍스처·메시·머티리얼)를 한 번에 조사한 결과.
> 새 이펙트를 만들 때 **팩을 다시 뒤지지 말고 이 표에서 재료를 고른다.** 팩을 새로 받거나 지우면 이 문서를 갱신할 것.
> 조사 스크립트: Unity에서 `Assets/SimpleFX`, `Assets/UnityTechnologies/ParticlePack`, `Assets/Resources`, `Assets/Prefabs`의
> 모든 프리팹 ParticleSystem을 덤프 (렌더 모드 / 머티리얼(셰이더) / 텍스처 / 켜진 모듈).

## 0. 팩 목록과 라이선스

| 팩 | 경로 | 라이선스 | 상태 |
|---|---|---|---|
| 우리 이펙트 | `Assets/Resources`, `Assets/Art/VFX` | 자체 제작 (단, 아래 ⚠️ 표시한 핏자국 원본은 라이선스 미확인) | 게임에서 사용 중 |
| Particle Pack \| Starter Assets 3.3 (Unity) | `Assets/UnityTechnologies/ParticlePack` (160MB) | Unity Companion License — 게임에 넣어 판매 OK, 에셋 단독 재배포 X | 임포트됨, 미사용 |
| Simple FX - Cartoon Particles 1.2 (Synty) | `Assets/SimpleFX` (235KB) | Asset Store 표준 EULA — 게임 포함 판매 OK | 임포트됨, 미사용 |
| Cartoon FX Remaster Free (JMO) | — | Asset Store 표준 EULA | **받기만 하고 임포트 안 됨** (Package Manager에 ↓ 표시) |
| RPG Poly Pack Lite / Low Poly Environment Nature | — | 이펙트 아님 | — |

**셰이더 주의 (URP 프로젝트):**
- `Standard`, `Legacy Shaders/Particles/*`를 쓰는 머티리얼은 URP에서 **분홍색**으로 나온다 → 가져다 쓸 때 머티리얼을
  `Universal Render Pipeline/Particles/Lit` 또는 `Unlit`으로 바꿀 것. 해당: SimpleFX `FX_Glow`, `FX_Rubble`, `FX_Water`,
  ParticlePack `SandSwirls`, `GoopMist`.
- SimpleFX `Simple/Unlit Vertex Color_Alpha`는 커스텀 unlit 셰이더 — URP에서 그려질 가능성이 높지만 **미확인**.
- 팩 머티리얼을 직접 고치지 말고 `Assets/Art/VFX/<용도>/`로 복사해서 쓴다 (팩을 나중에 지워도 안 깨지게).

---

## 1. 우리 이펙트 (게임에서 사용 중)

| 이펙트 | 위치 | 구성 (자식 / 렌더 / 재료) | 코드 | 비고 |
|---|---|---|---|---|
| 피 튀김 (피격) | `Resources/BloodHit` | 루트 핏방울: Stretched, `BloodDrops.png` 2×2 / `Burst`: Billboard, `BloodBurst.png` / `Mist`: Billboard, `BloodMist.png`. 전부 URP Particles/Unlit | `BloodHitFX.Play / PlayDeath` | 공유 인스턴스 1개에 Emit. `BloodBurst`는 ⚠️ `blood-png-7163.png` 기반(라이선스 확인 필요) |
| 바닥 핏자국 | 런타임 생성 (`BloodGroundStains`) | 타일별 월드 파티클 4개, `Resources/BloodGroundStains.png` 3×2 아틀라스 + `.mat`(Particles/Lit) | `BloodGroundStains` | 아틀라스 앞 4칸 원본 ⚠️ `Art/VFX/Hit/BloodSpray/`(라이선스 미확인), 뒤 2칸 CC0 |
| 피격 플래시 | `Art/VFX/Hit/HitFlash.mat` | 머티리얼 덧그리기 (파티클 아님) | `Zombie.hitFlashMaterial` | 세기 = Base Color 알파 |
| 돌멩이 궤적 | `Pebble` 프리팹 자식 `Trail` | TrailRenderer 0.15초, `PebbleTrail.mat` | `Pebble` | |
| 나무 베기 / 쓰러짐 | `Resources/TreeChop` | `Chips`: Mesh Cube, `TreeChips.mat`(Lit, 텍스처 없음) / `Twigs`: 긴 Cube / `Leaves`: Mesh Quad, `Leaf.png`(알파클립, 양면) / `Dust`: Billboard, `Art/VFX/Tree/SmokeySteam.tif` 8×8 무작위 1칸 (2026-12-01, Particle Pack 복사본). 전부 Particles/Lit, 충돌·노이즈 사용 | `TreeChopFX.PlayChop / PlayFall` | Leaf 텍스처는 스크립트 생성(흰색+알파), 색은 전부 startColor |
| 고철 뒤지기 / 획득 | `Resources/ScrapRummage` | `Bits`: Mesh Cube(판/막대/알갱이 크기·색은 Emit마다), `Art/VFX/Scrap/ScrapBits.mat`(Particles/Lit 금속, 충돌) / `Sparks`: Stretched, `ScrapSparks.mat`(Unlit 가산, Base Color 3 HDR → Bloom) + `SparkParticle.tif`(PP 복사) / `Dust`: `TreeDust.mat` 회색 | `ScrapFX.PlayPull / PlayCollect` | 획득 때 고철 더미 복사본 팡 쪼그라듦 |
| 음식 줍기 / 반짝임 | `Resources/FoodPickup` + 캔 프리팹 자식 `Glint` | `Dust`: `TreeDust.mat`(갈색/흰색은 Emit마다) / `Stars`: Billboard, `Art/VFX/Food/FoodStars.mat`(Unlit 가산) + `Twinkle.png`(PP 복사) / `Glint`: 같은 별, 로컬 루프 | `FoodFX.PlayPull / PlayCollect`, `FoodGlint` | 캔 복사본이 찌그러졌다 튀어올라 별과 함께 팡 |
| 펜스·타워 망치질 (동물의 숲 제작 구름) | `Resources/BuildCloud` (Cloud/Pops) + `ScrapRummage` Sparks + `TreeChop` Chips | Cloud/Pops: Billboard, `Art/VFX/Build/BuildCloud.mat`(TreeDust 사본, SmokeySteam 8×8 무작위 칸, 알파 0.75), 크기 곡선 0.6→1→0.7, 알파 1→0, 색은 Emit마다 흰색/갈색 / Sparks: `ScrapFX.PlaySparks`(색 지정, 노랑) / Chips: `TreeChopFX.PlayChips` | `BuildFX.Measure / Tick / PlayHit / PlayFinish` | 구조물 모양의 타원 기둥 안에서 끓는 구름, 타격마다 부풂+칩/불꽃 군데군데, 완성 시 크게 터짐+노란 불꽃 |
| 자원 획득 (공통) | 런타임 생성 `ResourcePickupFX` | 3D 토큰(기본 도형: 나무 갈색 원기둥 / 고철 회색 원판 / 음식 빨간 구, URP Lit) → 플레이어로 빨려듦 → 2D HUD 아이콘이 슬롯으로 비행 + 슬롯 튕김 | `ResourcePickupFX.Play` (ResourceNode.OnInteract) | HUD 숫자는 아이콘 도착 때 오름 (`PendingDisplay`) |
| 좀비 등장 흙/먼지 | `Prefabs/Systems/SimpleZombieSpawner` 자식 `ZombieEmergeFX` | `Debris`: Mesh(흙덩이), `EmergeDebris`(URP Lit) / `Dust`: Billboard, `EmergeDust`(Particles/Unlit, 기본 원형) | `Zombie` 등장 | `Art/VFX/Emerge/` |
| 밤 안개 | `PlayerRoot` 자식 `NightMist` | Billboard, `NightMist.mat` + `NightMist.shader`(soft particle, 화면 중앙 구멍), `FogPuff.png` | `PhaseLighting` | |
| 화면 흔들림 | 코드 | — | `CameraFollow.Shake(pos, strength)` | 모든 이펙트에서 호출 가능 |

**우리 쪽 공용 패턴 (새 이펙트도 이렇게):** `Resources/<Name>.prefab` + static `<Name>FX.Play(...)`가 공유 인스턴스 1개에
`Emit(EmitParams)` — Instantiate/Destroy 없음. 루프 on·emission off·world space로 Play 상태 유지.

---

## 2. Particle Pack (Unity) — 프리팹

렌더: B=Billboard, S=Stretched, H=Horizontal, V=Vertical, M=Mesh. 모듈: sheet=Texture Sheet(칸수), coll=충돌, sub=서브이미터,
trail=트레일, light=라이트, noise=노이즈.

### 폭발 / 불 (`Fire & Explosion Effects/Prefabs`)
| 프리팹 | 들어있는 레이어 (재료) | 쓸 만한 곳 |
|---|---|---|
| BigExplosion | 폭발 B `Explosion.tif` 6×6 · 라이트 · 불씨 S ×2 · 연기 B `SmokePuff01.tif` 5×5 · 충격파 `shockwave.tif` · 파편 B `Debris.png` 2×2(충돌·서브) · 연기 꼬리 | 베이스 코어 파괴, 보스 사망 |
| SmallExplosion / TinyExplosion | 폭발 6×6 · 불씨 · (연기) · 충격파 | 폭탄 타워 명중, 좀비 자폭 |
| DustExplosion | 먼지 B `SmokePuff02.png` 5×5 · 불씨 · 작은 폭발 · 모래 B `TinyStones.png` 2×2 · 충격파 | **구조물 붕괴, 좀비 땅 착지, 무거운 착지** |
| EnergyExplosion | `EnergyEffect.tif` 6×6 · 번개 `Lightning.tif` 2×2 · 충격파 | 마법/전기 타워 |
| FireBall | `Fireball.tif` 7×7 · 불씨 | 불 투사체 |
| FlameStream / FlameThrower | `FireExplosion.tif` 6×6(충돌) / `Fireball.tif` 7×7 + 연기 5×5 | 화염 타워 |
| Large/Medium/TinyFlames, WildFire | `LargeFlame01/02.tif` 8×8, `MediumFlame01/03.tif` 10×10·12×6, `TinyFlame.tif` 11×11 | 횃불, 모닥불, 불타는 건물 |

### 연기 / 증기 (`Smoke & Steam Effects/Prefabs`)
| 프리팹 | 재료 | 쓸 만한 곳 |
|---|---|---|
| SmokeEffect | B `SmokePuff.png` 5×5 (Lit, 충돌·노이즈) | 굴뚝, 불탄 자리 |
| Steam / PressurisedSteam | B/S `smokeysteam.tif` **8×8** (Lit) | 증기, 수증기, 펑 연기 |
| PoisonGas | `wispySmoke.tif` 8×8(Unlit) + `smokeysteam` B/H | 독 좀비, 독 구름 |
| RisingSteam | `wispySmoke.tif` 8×8 | 옅게 피어오르는 김 |
| GroundFog | `SmokeLoop02.tif` 6×6 (수명 10) | 바닥 안개 |
| RocketTrail | `SmokeLoop01.tif` 6×6 · 반짝 `Twinkle.png` · 불 `Flame01.tif` 7×7 · `smokeysteam` | 로켓/투사체 꼬리 |
| DustStorm | B `SmokePuff.png` 5×5 · 돌 M `RockDebris_Low` · 모래 `TinyStones.png` | 모래바람, 넓은 먼지 |
| HeatDistortion | 머티리얼 없음 (빈 껍데기) | — |

### 타격 (`Weapon Effects/Prefabs`) — 전부 `HitEffect`(서브이미터 묶음) 구조
| 프리팹 | 레이어 (재료) | 쓸 만한 곳 |
|---|---|---|
| WoodImpacts | 나뭇조각 B `woodSplintersAlbedo.tif` 2×2 · 먼지 `DustPuffSmallParticleSheet.png` 2×2 · 탄흔 데칼 | 펜스(나무) 피격, 나무 상자 |
| StoneImpacts | 먼지 S · 데칼 · 돌 부스러기 `TinyStones.png` 2×2 | **돌/바위 채집, 돌멩이 탄환이 땅/벽 맞을 때** |
| MetalImpacts | 불꽃(트레일) · 먼지 · 데칼 | **스크랩 채집, 금속 구조물 피격** |
| SandImpacts | 데칼 · 먼지 S/B | 흙바닥 명중 |
| FleshImpacts | 데칼 · 안개(Legacy 셰이더 ⚠️) · 줄기(트레일) | 좀비 피격 (이미 BloodHit 있음) |
| MuzzleFlash | `MuzzleFlashFront.tif` 2×2 S/B | 총/석궁 발사 섬광 |

### 기타 (`Misc Effects`, `Magic Effects`, `Goop`, `Water`, `Legacy`)
| 프리팹 | 레이어 (재료) | 쓸 만한 곳 |
|---|---|---|
| Dissolve / EllenDissolve | 조각 M `Flake01` + `DissolveChunks.tif` 2×2 · 불씨 · 연기 B `SmokePuff.png` **6×6** | **좀비 시체 사라짐**, 아이템 소멸 |
| Respawn / EllenRespawn | 링(트레일) · 불씨 · 연기 6×6 | 리스폰, 건물 설치 완료 "펑" |
| DustMotesEffect | `DustMote.png` (Simple Lit, 노이즈, 수명 5) | 실내/숲 공기 중 먼지, 분위기 |
| FireFlies | M `FireFly` + `FireFlyAlbedo.tif` 3×3 + 라이트 | 밤 반딧불 분위기 |
| SandSwirlsEffect | `DustPuffSmall.png` 2×2 (Legacy ⚠️) | 회오리 먼지 |
| Candles | `CandleFlame.tif` 16×8 | 촛불 |
| ElectricalSparks / SparksEffect | 머티리얼 없음, 트레일+충돌 불꽃 | 전기 타워, 고장난 기계 |
| HeatDistortion (Misc) | Shader Graph `HeatDisstortionWobble` | 열기 일렁임 |
| EarthShatter | 바위 가시 M `RockSpike_Low` · 돌 M `RockDebris_Low` + `RocksAlbedo.tga` · 먼지 B `SmokePuff.png` 5×5 · 땅 균열 `EarthCrackAlbedo.tif` | 보스 내려찍기, **좀비 땅에서 솟기 강화** |
| IceLance | Shader Graph 얼음 메시 + 파편 + 안개 `DustPuffSmall.png` | 얼음/감속 타워 |
| GoopSpray / GoopStream | `GoopSprayAlbedo.tif` 2×2 · `GoopDropAlbedo.tif` · 웅덩이 `GoopPoolAlbedo.tif` | 독 좀비 침/웅덩이, 녹색 피 |
| BigSplash / Shower / WaterLeak | `SplashDropAlbedo.tif` 7×7 · `SphereAlbedo.tif` · `SplatAlbedo.tif` · 물결 `RippleAlbedo.png` | 물 웅덩이 밟기, 분수 |
| RainEffect / WaterFall / LightnigStormCloud | 빗방울 + 물결 / 폭포 / 폭풍 구름 `SmokePuff01.tif` + 라이트 | 날씨, 맵 폭포 |
| PlasmaExplosionEffect | `FlameRoundGreyParticleSheet.tif` 10×5 · 번개 트레일 · 연기 | 에너지 폭발 |

## 3. Particle Pack — 재사용 가치 높은 텍스처 (마스크/플립북)

| 텍스처 | 크기 / 칸 | 생김새 | 추천 용도 |
|---|---|---|---|
| `Misc Effects/Textures/SmokeySteam.tif` (= `Smoke & Steam/…/smokeysteam.tif`) | 2048, **8×8** | 또렷한 몽글몽글 구름 덩어리 64개 | ⭐ **만화풍 먼지·연기 (동물의 숲 펑)**. 시작 프레임 무작위 |
| `Misc Effects/Textures/SmokePuff.png` | 2048, 6×6 | 뭉쳤다 커지며 흩어지는 연기 플립북 | 한 덩이 연기 수명 애니메이션 |
| `Smoke & Steam/…/SmokePuff.png`, `Magic/…/SmokePuff.png`, `Fire & Explosion/…/SmokePuff02.png` | 2048, 5×5 | 더 사실적인 연기 플립북 | 폭발 연기, 먼지 폭발 |
| `Fire & Explosion/…/SmokePuff01.tif` (+ `SmokePuffNormal`) | 2048, 5×5 | 어두운 연기 + 노멀 | 검은 연기, 불탄 연기 |
| `SmokeLoop01/02.tif` | 2048, 6×6 | 루프 연기 | 안개, 꼬리 연기 |
| `wispySmoke.tif` | 2048×4096, 8×8 | 매우 옅고 가는 연기 | 김, 독가스 |
| `DustPuffSmall.png` / `DustPuffSmallParticleSheet.png` (같은 파일) | 256, 2×2 | 흐릿한 둥근 먼지 | 작은 타격 먼지 (지금 `Puff.png`와 비슷) |
| `TinyStones.png` | 256, 2×2 | 작은 돌 부스러기 | 돌 채집, 땅 명중 |
| `woodSplintersAlbedo.tif` | 1024, 2×2 | 나뭇조각 스프라이트 | 펜스 피격 (나무 베기는 메시 큐브 사용 중) |
| `Debris.png` | 256, 2×2 | 파편 | 건물 붕괴 |
| `Explosion.tif` 6×6, `Fireball.tif` 7×7, `FireExplosion.tif` 6×6 | 2048 | 불/폭발 플립북 | 폭발·화염 |
| `Large/Medium/TinyFlame*.tif`, `Flame01~04.tif`, `CandleFlame.tif` | 2048 | 불꽃 루프 | 횃불·모닥불 |
| `shockwave.tif` | 512 | 링 | 충격파, 착지 링 |
| `Twinkle.png` | 512 | 반짝 별 | 아이템 획득, 업그레이드 반짝 |
| `RoundSoftParticle.tif` | 512 | 부드러운 원 | 범용 글로우 |
| `SparkParticle.tif` | 256 | 불꽃 점 | 금속 불꽃 |
| `Lightning.tif` 2×2, `LightningTrail.tif` | 512/128 | 번개 | 전기 |
| `DustMote.png` | 256 | 작은 점 | 공기 중 먼지 |
| `RippleAlbedo.png`, `SplashDropAlbedo.tif` 7×7, `SphereAlbedo.tif`, `SplatAlbedo.tif` | | 물결·물방울·튀김 | 물 |
| `GoopSprayAlbedo.tif`, `GoopDropAlbedo.tif`, `GoopPoolAlbedo.tif` | 512 | 끈적한 액체 | 독/녹색 피 |
| `EarthCrackAlbedo.tif` (+Emissive/Normal) | 1024 | 땅 균열 | 내려찍기 자국 |
| `noise.tif`, `Stripes.png`, `Ramp0x.png` | | 노이즈·줄무늬·그라데이션 램프 | 셰이더 재료 |
| `Clouds01.tif`, `Clouds02.png` | | 구름 노이즈 (그레이스케일) | 안개 셰이더 |

메시: `RockSpike_Low`, `RockDebris_Low`(+`RocksAlbedo.tga`), `Flake01`, `IceLance_Low`, `IceShardTiny`, `FireFly`, `DropSplash`.

## 4. Simple FX (Synty) — 텍스처 없는 로우폴리 큐브 파티클

전부 **Mesh 렌더(유니티 기본 Cube)** + 버텍스 컬러 머티리얼, 텍스처 0장. 모듈은 공통으로 속도·크기·색·회전.
값(색/크기 곡선/속도)만 참고하거나, 로우폴리 스타일이 필요할 때 통째로 쓴다.

| 프리팹 | 머티리얼 | 메모 / 쓸 만한 곳 |
|---|---|---|
| FX_BloodSplatter | `FX_Base` (Simple/Unlit Vertex Color_Alpha) | 1회 1.5초. 로우폴리 피 |
| FX_DirtSplatter | `FX_Base` | 루프. 흙 튀김 — 좀비 걷기/채집 흙 |
| FX_Dust_Prefab_01/02/03 | `FX_Glow` (**Standard ⚠️ 분홍**) | 루프, 수명 5~15. 떠다니는 먼지 |
| FX_Explosion_Rubble | 돌 M `SA_FX_Rubble` (`FX_Rubble` **Standard ⚠️**) + 불 + 연기 큐브 | 로우폴리 폭발+잔해 |
| FX_Fire / FX_FlameThrower | `FX_Base` | 큐브 불 |
| FX_Fireworks_{Blue,Green,Yellow}_{Large,Small} | `FX_Base`, max 5000 | 불꽃놀이 — **7일 생존 Victory 연출** |
| FX_Smoke / FX_Steam / FX_TireSmoke | `FX_Base` | 큐브 연기 |
| FX_WaterSplash | 메시 `SA_FX_PoolSplash_03` (`FX_Water` **Legacy ⚠️**) | 물 튀김 메시 |
| FX_WaterSplatter | `FX_Base` | 물 튀김 큐브 |
| FX_GunFlash / FX_Lightray / FX_PoolSplash_01~03 / FX_Rubble | 메시 프리팹 (파티클 아님) | 총구 섬광 메시, 빛줄기 메시 |

---

## 5. 빠른 조립 레시피 (앞으로 만들 이펙트 → 재료)

| 만들 이펙트 | 시작점 | 재료 |
|---|---|---|
| 동물의 숲식 갈색 "펑" 먼지 | 우리 `TreeChop/Dust` | `SmokeySteam.tif` 8×8, 시작 프레임 무작위, startColor 갈색 |
| 돌 채집 | `TreeChop` 구조 복사 | 조각 = `TinyStones.png` 2×2 또는 `RockDebris_Low` 메시, 먼지 = `SmokeySteam` 회색 |
| 스크랩 채집 | `MetalImpacts` | 불꽃(트레일) + 작은 금속 큐브 메시 + 먼지 |
| 음식 채집 | `TreeChop/Leaves` 방식 | 작은 Quad + 색만 바꿈, `Twinkle.png` 반짝 |
| 펜스 피격/파괴 | `WoodImpacts` + `DustExplosion` | `woodSplintersAlbedo.tif`, `SmokePuff02.png`, `Debris.png` |
| 타워 화살 명중 | `StoneImpacts`/`SandImpacts` | `DustPuffSmall` + `TinyStones` (좀비 명중은 기존 BloodHit) |
| 폭탄/화염 타워 | `SmallExplosion`, `FlameThrower` | `Explosion.tif`, `Fireball.tif`, `shockwave.tif` |
| 전기/마법 타워 | `EnergyExplosion`, `SparksEffect` | `Lightning.tif`, `SparkParticle.tif` |
| 얼음/감속 타워 | `IceLance` | Shader Graph 얼음 + `DustPuffSmall` 안개 |
| 좀비 시체 사라짐 | `Dissolve` | `Flake01` + `DissolveChunks.tif`, `SmokePuff.png` 6×6 |
| 좀비 땅에서 솟기 강화 | 우리 `ZombieEmergeFX` + `EarthShatter` | `EarthCrackAlbedo.tif` 바닥, `RockDebris_Low` |
| 독 좀비 | `PoisonGas`, `GoopSpray` | `wispySmoke.tif`, `GoopPoolAlbedo.tif` |
| 베이스 코어 파괴 | `BigExplosion` | 전체 레이어 + `CameraFollow.Shake` |
| 건물 설치/업그레이드 완료 | `Respawn` | 링 + `SmokePuff.png` 6×6 + `Twinkle.png` |
| Victory 불꽃놀이 | SimpleFX `FX_Fireworks_*` | 그대로 (셰이더 URP 확인) |
| 밤 분위기 | `FireFlies`, `DustMotesEffect` | 반딧불, 공기 먼지 |
| 횃불 (Planned) | `MediumFlames`/`TinyFlames` | `MediumFlame01.tif`, `TinyFlame.tif` + Point Light |

**성능 메모:** 팩 프리팹은 대부분 max 1000·loop 기본값이라 그대로 Instantiate하면 낭비 — 우리 패턴(공유 인스턴스 + Emit)으로
옮기고 max를 실제 필요량으로 줄인다. 2048 플립북은 Import에서 Max Size 1024로 낮춰도 화면상 차이가 거의 없다.
팩 전체(160MB)는 필요한 텍스처를 `Art/VFX/`로 복사한 뒤 지워도 된다.
