# 타워·펜스 자유 설치 · 기지 강화

관련: `Scripts/Building/`(TowerPadRegistry, BuildModeController, BuildOverlay, BaseWalkPath, HomeBaseInteractable), `CarryArms`, `HomeBasePanelUI`, `BuildHintUI`, `RemoveConfirmUI`, `IPlacedSlot`(둘의 공통 인터페이스), `TowerPad.prefab`, `FenceSpot.prefab`, `HomeBase.prefab`
설계: `Docs/superpowers/specs/2026-12-29-homebase-tower-placement-design.md`

상태 (2026-12-30): 타워 설치·옮기기 = **Verified** (사용자 플레이). 줄인 빨간 구역(`clearSide`)과 펜스 자유 설치 = **Reported implemented** (자동 검사와 Play 한 번 통과, 실제 키·마우스와 모양은 사용자 확인 전).

- **조작(낮):** `B` → 클릭 → 걸어가서 3초 망치질 → 받침대 생성, 타워 창 열림 · `G` 타워 들기 → 클릭 → 걸어가서 내려놓기(먼지) · `R` 45° 회전 · `Esc`/이동 키 = 걷기 중단 · 홈베이스 `E` = 강화 창 · 타워 창 `X` = 철거 확인 창(`RemoveConfirmUI`).
- **펜스(사용자 결정: 한 번에 완성):** `B` → `2`(타워는 `1`) → 클릭 → 걸어가서 2초 망치질 → T1 완성, 이때 나무 2 소모. 창 없이 바로 다음 펜스. 최대 17개(`maxFences`). `G`·`X`는 타워와 같음.
  **이어 붙이기(`FencePose`):** 비어 있는 펜스 끝에서 4.5m(`snapDistance`) 안이면 그 끝에 붙고 마우스 쪽으로 돌아감. `Ctrl` = 안 붙음. 안 붙을 땐 앞면이 기지를 향하고 `R` = 15°. 펜스끼리는 양 끝 0.6m(`fenceEndOverlap`)만 겹칠 수 있음 — 남은 틈이 약 4.8m보다 좁으면 못 막으니 옆 펜스를 옮길 것.
- **막힌 땅 표시(`BuildOverlay`):** 빨강 = 못 짓는 땅, 주황 = 다른 타워·펜스(옮기면 됨). 타워 = 중심을 놓을 수 없는 땅, 펜스 = 판자가 지나갈 수 없는 땅. 막는 물체는 붉게, 이유는 힌트에 표시. 칠하기는 전체 약 50ms라 프레임당 4ms씩 나눔.
- **걷기(`BaseWalkPath`):** 클릭할 때 콜라이더로 NavMesh를 새로 만들고(최대 약 35ms) 바로 지움.
- **받침대·펜스 = 실행 중 만든 `TowerSlot`·`FenceSlot`.** 생성·제거·저장·복원은 `TowerPadRegistry`만 한다. 새 ID는 놓을 때 한 번 만들고 유지.
- **수치:** `HomeBase.prefab`의 `TowerPadRegistry`(범위 18.1m, 간격 2.5m, 받침대 자리 `padSide` 2.4m = 타워끼리, `clearSide` 2.0m = 펜스·물체와의 여유, 레벨별 개수·비용), `BuildModeController`(키, 색, 원 깜빡임, `standOff` 2.2m, `carryLift` 0.55m, 들기 0.3초, 내려놓기 0.4초), `PlayerStructureWork`(`padBuildSeconds` 3, `padBuildHits` 4).
- **범위 18.1m** = 씬의 실제 펜스 거리 평균 13.4m × 1.35. 프리팹 좌표가 아니라 씬에서 잴 것 — `Day.unity`가 슬롯 위치를 덮어씀.
- **불가 판정:** 물리 콜라이더 + 펜스 선(6m × 0.3m, 실제 판자 두께, 지은 펜스만). 펜스 상호작용 트리거는 안쪽으로 몇 m 넓어서 쓰면 안 됨. 콜라이더 없는 장식은 못 막음.
- **환불:** 설치 + 업그레이드 비용의 75%, 자원별 반올림. `TowerSlot.GetRefund`.
- **저장:** `TowerSave`·`FenceSave`의 `placed/position/yaw`, `SaveData.baseLevel`. 버전 1 유지. `placed = false`(예전 저장)는 같은 ID의 옛 슬롯 위치로 옮김.
  그래서 `HomeBase/TowerSlots`·`FenceSlots`(비활성)와 그 ID는 **지우지 말 것**.
- **밤·게임오버·창 닫기:** `GameManager.CloseDayOnlyPanels`가 건설 모드를 끝냄. 들고 있던 타워·펜스는 원래 자리로 돌아감(이미 내려놓는 0.4초 중이면 새 자리에 놓임).
- **다시 만들기:** `Tools/Cute Carnage/Tower Placement/1`(받침대·펜스·홈베이스), `2`(창). 타워 창 버튼은 `Build Structure Action Panel`.
- 받침대 = 기존 슬롯 모델 `CC_Base_TowerSlot`(지름 1.14m), 옛 슬롯에서 복사. 두 번째 타워 계열을 추가할 때 종류 선택 창과 저장 필드를 함께 넣는다(없는 값 = 지금 계열).
