# 먹기 (Q)

- **규칙 (사용자 결정, 2026-12-23):** 음식 1개 = 20. 배고픔이 `최대 - 20/2`(= 90)보다 **높으면** 배고픔은 그대로 두고 체력 +20, 90 이하면 배고픔 +20(최대 100).
  배부르고 체력도 가득이면 음식을 쓰지 않는다. 코드 `PlayerConsume.FoodHeals`, 수치 `hungerRestoreAmount`(PlayerRoot).
- **모션:** `Chulsoo_Eat.fbx`(`Eat_Can`, 1초, 입에 닿는 프레임 9·15·21) — `PlayerLocomotion`의 `Eat` 레이어(상체 마스크)라 걸으면서 먹는다.
  레이어 무게는 `PlayerConsume`이 조절. 손에는 `Tools/HeldFoodCan.asset`. 먹는 1초 동안 자동 사격이 멈추고, 끝나야 다음 음식을 먹는다.
  채집·건설 중에 먹으면 효과만 나고 모션은 없다. 먹는 중 일을 시작하면 모션이 끊긴다.
- **소리 (사용자 선택):** 과자 씹는 "와사삭" `Audio/Player/Eating/EatCrunch_1~3`(발소리 녹음으로 만듦) → `PlayerConsume.eatSounds`, 입에 닿는 0.3초에 하나를 무작위 재생. Player 카테고리, 볼륨 0.35. 쩝쩝·꿀꺽은 튀어서 기각.
- 재생성: `ArtSource/Tools/Food/`(git 제외).
- 상태: **Reported implemented** (컴파일·에디터 렌더·규칙 계산 확인, Play Mode 미확인).
