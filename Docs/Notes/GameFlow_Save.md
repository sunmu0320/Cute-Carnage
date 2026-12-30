# 게임 흐름 · 저장 · 일시정지 · GameOver/재시도

## 2026-12-15 채집 체크포인트

Day 씬의 GameManager만 캠페인 체크포인트를 읽고 쓰거나 승리 시 삭제한다. Gym은 메모리에서만 테스트한다. 기지 체력이 0 이하이고 울타리와 포탑 슬롯이 모두 없는 이전 Gym 저장은 이어하기에서 제외한다. 버전 1에 선택 필드 partialNodes를 추가했다. 파일을 교체할 때 이전 파일 한 개를 save.json.bak으로 남긴다. 자동 복구는 하지 않는다.

관련 코드/에셋: GameManager, SaveSystem, DayCheckpoint, MainMenuUI, PauseMenuUI, GameOverPanelUI, SettingsPanelUI

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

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

**알려진 확정 gap (구현 필요, 방향은 이미 설계 문서에 있음):**
- ~~`BaseCore.TakeDamage()`가 HP 0 도달 시 `Debug.Log`만 남기고 실제
  게임오버 처리/이벤트가 없음~~, ~~플레이어 사망 시 아무 처리 없음~~ —
  베이스 파괴(`BaseCore.OnBaseDestroyed`)와 플레이어 사망
  (`PlayerHealth.onDeath`, 예전엔 구독자 0명이었음) 둘 다
  `GameManager.EnterGameOver()`로 합류 → `GamePhase.GameOver`,
  원인별로 파괴/사망 직후 즉시 정지(플레이어 이동·상호작용·자동전투·
  음식섭취·Hunger 드레인 잠금, 좀비 `SetFrozen`으로 idle 정지,
  스포너/Day타이머 정지, Day/Night 패널 닫기) 후 2~2.5초 뒤에
  `GameOverPanelUI`가 원인별 타이틀("BASE DESTROYED"/"YOU DIED")로 뜸
  (2026-12-29부터 사망은 전용 화면 + `PlayerDeathScene`, `UI_Skin.md`) —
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

