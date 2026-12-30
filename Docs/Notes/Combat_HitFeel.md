# 전투 타격감 (발사 반동 · 궤적 · 처치 밀림)

관련 코드: PlayerAutoCombat, PlayerWeaponController, ArrowTower, SimpleProjectile, Zombie, BloodHitFX

2026-12-29 구현 — **Reported implemented** (컴파일·설정값 확인, 플레이 확인 전). 데미지·공격 간격·명중 판정은 그대로.

| 무엇 | 조절 위치 | 현재 값 |
|---|---|---|
| 죽을 때 밀리는 거리 | `Data/WeaponData` · `Data/Towers/ArrowTower_T1~4_Data`의 `killPushDistance` | 0.25m (0 = 제자리에서 쓰러짐) |
| 밀리는 시간 | 좀비 프리팹 `Zombie.killPushSeconds` | 0.25초 |
| 새총 반동 | `PlayerRoot`의 `PlayerAutoCombat.recoilDistance` / `recoilSeconds` | 0.15m / 0.18초 |
| 타워 머리 반동 | 타워 프리팹 `ArrowTower.recoilDistance` / `recoilSeconds` | 0.15m / 0.25초 |
| 발사체 궤적 | `Pebble`·`Arrow`·`T1_Stone` 자식 `Trail`의 Time / Width | 0.15초 / 0.2 |
| 궤적 밝기 | `Art/VFX/Hit/PebbleTrail.mat` Base Color (셋이 공유) | 0.95 |
| 피 파티클 한도 | `Resources/BloodHit` 핏방울 / Mist / Burst의 Max Particles | 512 / 48 / 24 |

- **밀림은 무기별 (사용자 결정):** 새총·화살은 약하게, 나중의 센 무기는 더 멀리(1m 안팎부터 시험). `ZombieData.knockbackMultiplier`가
  곱해져 Tank는 30%. 살아 있는 좀비의 넉백 0.3m는 별개이고 무기와 무관.
- 피 한도는 원래 50/4/4라 처치 한 번(핏방울 110~140개)도 다 못 그려 피 분수가 잘렸음.
- 타워 반동은 회전축(`aimYawPivot`)을 밀므로 모델을 바꿔도 그대로 동작. 발사체가 나간 뒤에만 움직임.
- 안 하기로 한 것 (사용자 결정): 발사체가 좀비를 따라가 정확히 맞기, 빗나간 발사체 흙먼지.
- 소리(플레이어 전용 발사음, 피격음 변형)는 미승인 — **Planned**.
