# 좀비 죽는 방식 (쓰러짐 / 터짐) — 설계 메모

관련 코드/에셋: Zombie(TakeDamage/Die), SimpleProjectile, WeaponData, TowerData, BloodHitFX, BloodGroundStains, SfxPlayer

상태: **Planned** (2026-12-13 설계 합의, 미구현). 센 타워(총·투석기·폭발형)를 추가할 때 구현한다.
지금은 효과음·UI 밸런싱이 먼저다.

## 목표

- 약한 무기(새총, 화살 타워)로 죽으면 지금처럼 **쓰러짐**(Fall).
- 센 무기(총, 투석기, 폭발형 타워)로 죽으면 **터짐**(Burst): 살점이 터져 흩어진다.
- 레퍼런스: 스타크래프트 2 저그가 시즈탱크 포격에 죽는 모습. YouTube "New Death Animations" (RlM2K-rHi9k) 처음 40초.
  - 한 번 포격에 여러 마리가 동시에 터진다.
  - 살점은 **높이 날지 않고** 낮게 흩어져 바닥에 깔린다.
  - 바닥에 검붉은 피 자국이 **넓게** 퍼지고 한동안 남는다.
  - 터지는 순간 짧은 폭발 플래시가 있다.

## 방법

**무기 데이터에서 죽는 방식을 고른다.** 피해량으로 자동 결정하지 않는다. 자동으로 하면 T4 화살처럼 피해가 큰
약한 무기로도 터져서, "화살로 터지면 이상하다"는 의도와 어긋난다.

```csharp
public enum ZombieDeathStyle { Fall, Burst }
```

1. `WeaponData`와 `TowerData`에 `deathStyle` 칸을 추가한다(기본 `Fall`).
   - 새총과 화살 타워는 `Fall`, 새 센 무기는 `Burst`.
2. 값을 전달하는 길: 무기/타워가 발사체를 만들 때 deathStyle을 넘김 → `SimpleProjectile.InitializeDeferred(..., deathStyle)` →
   `Zombie.TakeDamage(amount, knockDirection, hitPoint, deathStyle)` → `Die(deathStyle)`.
   좀비가 받는 피해는 전부 `Zombie.TakeDamage` 한 곳을 거치므로 4~5군데만 고치면 된다. 폭발형 타워의 범위 피해도
   이 함수를 부르면 된다.
3. `Die()` 안에서만 갈라진다.
   - **Fall:** 지금 그대로(Die 애니메이션 트리거, `BloodHitFX.PlayDeath` 피 분수, `BloodGroundStains` 죽음 스프레이, deathSound).
   - **Burst:** 몸 렌더러를 바로 숨기고 콜라이더 끔 → 살점 + 큰 피 튀김 + 넓은 바닥 자국 + 플래시 + 터지는 소리 →
     짧은 딜레이 후 Destroy. 신음/죽음 비명 대신 터지는 소리를 낼지는 그때 정한다.
4. 섞기(Burst 무기라도 일정 피해 이상일 때만 터짐)는 필요해질 때 추가한다.

## 필요한 것

| 항목 | 내용 | 비고 |
|---|---|---|
| 코드 | `ZombieDeathStyle` enum, 데이터 칸 2개, 전달 경로, `Die` 분기 | 작음 |
| 살점 이펙트 | 낮고 옆으로 짧게 튀어 바닥에 떨어지는 살점 파티클(메시 조각 또는 스프라이트) | **본 작업.** 만들기 전에 `VFX_Catalog.md`부터 볼 것 |
| 피 튀김 | `BloodHitFX` 공유 인스턴스 재사용, 크기·개수 키움. 지금 죽을 때 피 분수는 위로 4~8m/s인데 Burst는 그보다 **낮고 넓게** | |
| 바닥 자국 | `BloodGroundStains` 죽음 스프레이를 크게 재사용 | |
| 플래시 | 짧은 폭발 빛(파티클 또는 짧은 라이트) | 폭발형 타워 이펙트와 같이 쓸 수 있음 |
| 터지는 소리 | ElevenLabs로 생성 | 만들기 전에 카테고리·거리·중요도 설정을 사용자에게 승인받을 것 (예상: 새 `Explosion` 카테고리, 10m → 80m, 중요도는 Player와 Alert 사이) |
| 테스트 | Burst 무기가 생기기 전에는 새총을 임시로 `Burst`로 바꿔 확인 | |

## 성능 주의

- 여러 마리가 동시에 터진다. 좀비마다 이펙트를 생성/삭제하지 말고, `BloodHitFX`처럼 **공유 인스턴스 하나를 옮겨 Emit**하는
  기존 방식을 따른다.
- 살점 개수와 수명은 const나 데이터 칸으로 두어 조절할 수 있게 한다.
