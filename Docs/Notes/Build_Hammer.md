# 건설 망치 · 망치질 동작

- **건설 망치·동작 (2026-12-23):** `Tools/Hammer.asset` → `PlayerStructureWork.hammer`, 작업 시작/끝(취소 포함)에 `PlayerGatherEquipment`로 장착/해제.
  `Chulsoo_Hammer.fbx`의 `Build_Hammer` = 0.8초 구간 3개 반복(오른쪽 4타 → 왼쪽 3타 → 가운데 3타), 발 고정. 가운데 비틀기("끼릭")는 어색해서 뺌(사용자 결정).
  작업 시간이 길면 느려지는 게 아니라 구간 수가 늘어남: 구간 수 = 반올림(시간 ÷ 0.7초), `GatherSpeed`로 끝을 구간 경계에 맞춤(`HammerClipSpeed`) — 펜스 2초 = 3구간, 타워·수리 3초 = 4구간.
  닿는 프레임(30fps): 6 11 16 21 / 31 36 41 / 55 60 65 — `AnimationEvent_HammerTap` 이벤트 → `PlayerChopEventRelay` → `PlayerStructureWork.OnHammerTap`이 소리 재생.
  재생성: `ArtSource/Tools/Hammer/`의 스크립트 2개(git 제외 폴더), 편집용 리그 `Chulsoo_Rig_Hammer.blend`. 소리 = `Audio/Building/HammerTap_1~3`(후보 C, 사용자 선택), Player 카테고리, 볼륨 0.35.
  — **Reported implemented** (컴파일·에디터 렌더 확인, Play Mode 미확인).
- 밤 수리 중에도 자동 사격은 계속된다(`PlayerAutoCombat`은 채집 때만 멈춤). 이때 상체 사격 레이어가 망치질을 덮는다 — 처리 방식 미정.
- 고르지 않은 소리 후보 A·B: `ArtSource/Audio/HammerCandidates/`(git 제외).
