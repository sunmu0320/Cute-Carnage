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

**게임 흐름:** `MainMenu.unity`(빌드 0) → `Day.unity`(단일 씬). 씬 로드는 메뉴 UI(`MainMenuUI`, `GameOverPanelUI`)만 하고
`GameManager`는 `LoadScene`을 호출하지 않는다. 7번째 밤 클리어 = Victory(저장 삭제). 자동 저장 1슬롯(`SaveSystem`, 매 Day 시작의
`DayCheckpoint`). GameOver(베이스 파괴/플레이어 사망) → Continue = `RetryCurrentDay()`로 Day 시작 상태 완전 복원.

**자주 걸리는 주의점:**
- `Day.unity` 저장 시 UIRoot RectTransform 오버라이드 ~170개가 0으로 바뀌는 diff는 정상(LayoutGroup driven 속성) — 되돌리지 말 것.
- 에디터에서 Day 씬을 직접 Play하면 새 게임 취급 → 기존 저장을 Day 1로 덮어씀 (저장 테스트는 MainMenu에서).
- 규칙 6 예외(허용): 상태를 읽지 않는 장식 애니메이션만 매 프레임 갱신 가능 — 구름/러너, 화면 흔들림, 경고 UI 표시 중 LateUpdate,
  망치질 연기, 수리 미리보기 깜빡임, 건설 모드 중 미리보기·범위 원.
- 자원 노드를 새로 배치하면 `Tools/Cute Carnage/Assign Resource Node PersistentIds` 실행. 식량 노드는 마트 프리팹/그룹 밖에 둘 것.
- **Approved design, 미구현:** Tower T1→T2+ 업그레이드 전 `TowerUpgradeConfirmPanel` 확인 팝업 (지금은 바로 업그레이드됨).
- Play Mode 테스트는 사용자가 함.

## 상세 문서 (`Docs/Notes/`) — 건드릴 때만 읽기

**CLAUDE.md 상한 10KB.** 여기엔 규칙·확정 아키텍처·주의점·이 목차만 둔다. 기능/에셋 상세는 아래 주제 문서에 적는다.
작업 전에 건드리는 코드/에셋에 해당하는 문서**만** 읽고, 바꾼 뒤 그 문서를 갱신한다. 새 주제면 표에 한 줄 추가.
문서 하나가 15KB를 넘으면 더 잘게 나눈다 (예: `Map_WestMart_Fixtures.md`).

| 건드리는 것 | 읽을 문서 |
|---|---|
| GameManager, SaveSystem, DayCheckpoint, 메뉴/일시정지/GameOver UI, 설정 | `GameFlow_Save.md` |
| 밤 조명·안개, DayNightHUD, SimpleZombieSpawner, Zombie, ZombieCrowd, 경고 UI, HomeFogZone | `Night_Zombies.md` |
| PlayerAutoCombat, 사격 애니, Pebble, BloodHitFX, BloodGroundStains, SfxPlayer, Bloom | `Combat_VFX_Audio.md`, `Combat_HitFeel.md` |
| ResourceNode(Registry), PlayerInteractor 채집, TreeChopFX/ScrapFX/FoodFX, ResourcePickupFX | `Gathering.md` |
| FenceSlot, TowerSlot, PlayerInteractor 망치질/수리, BuildFX, StructureActionPanelUI, CameraFollow 흔들림, 타워 티어 | `Structures.md` |
| 타워 설치·이동·철거, 기지 강화 | `Tower_Placement.md` |
| 건설 망치, `Build_Hammer` 클립, 망치질 박자 | `Build_Hammer.md` |
| PlayerConsume, 먹는 모션·소리, 체력 회복 | `Eating.md` |
| CliffShape/CliffMeshBuilder, PerimeterCliffBuilder, 절벽 바위 | `Map_Tools.md` |
| `Prefabs/Map/Mart/`, `Art/Buildings/Mart/`, `Mall_1F` | `Map_WestMart.md` |
| 마트 지붕 재질·때 | `Map_WestMart_Roof.md` |
| 마트 뒷마당(창고·하차장·컨테이너), `MartYard/` | `Map_WestMart_Yard.md` |
| 마트 주차장(아스팔트 모양·인도·화단·안전봉·카트), `MartFront/` | `Map_WestMart_Lot.md` |
| 빈 공간 채우기(지형·랜드마크·나무 군락·숨은 요소), 북/동 차단 | `Map_Fill_Plan.md` |
| 덤불·꽃(`Art/Nature/Foliage/`) | `Map_Foliage.md` |
| 마을 흙길·잔디·기지 바닥(`Art/Nature/Paths/`) | `Map_Village_Paths.md` |
| UI 모양(종이 판·버튼·폰트·HUD 배치) | `UI_Skin.md` |
| git 설정, 병합 드라이버, 하위 에이전트/Codex 분업 | `Agent_Workflow.md` |
| 좀비 죽는 방식 쓰러짐/터짐(Planned, 센 타워 추가 때) | `Zombie_Death_Styles.md` |

`Single_Scene_Migration_Proposal.md`는 이 마이그레이션이 완료되기 전에
작성된 계획 문서로, 지금은 **참조용 과거 작업물**이다 — 더 이상
"진행 중인 작업"이 아니므로 최우선으로 읽을 필요는 없다.

## 참고 문서 (우선순위 순)

1. `Cute_Carnage_GDD_2.0V.md` — 게임 디자인 문서, 확정 기준 문서
2. `Cute_Carnage_Game_Structure_Guide2.0V.md` — 기술 아키텍처 기준 문서, 확정
3. `CLAUDE.md` (이 문서) — 작업 규칙, 확정
- `Docs/Notes/*.md` — 기능/에셋 상세 기록 (위 표).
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

- `HUDController` 폴링 제거 — **Reported implemented** (2026-12-23, 값 변경 이벤트로만 갱신. 플레이 확인 전).
- 원거리 최적화 — **Planned**(데모 뒤), `Map_Foliage.md`.


## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- For codebase questions, first run `graphify query "<question>"` when graphify-out/graph.json exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- Graph refresh follows the Korean rule above (`graphify update .` only after large uncommitted changes; the post-commit hook handles the rest). Never run `cluster-only`/`label` without `--no-label` — they call an LLM.
