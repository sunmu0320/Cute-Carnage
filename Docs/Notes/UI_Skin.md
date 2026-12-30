# UI 종이 스킨 (9번 시안)

관련 코드/에셋: `PaperUISkin`(Editor), `PaperHudTheme`, `UIButtonFeel`, `Art/UI/Paper/`, `Art/UI/Fonts/`, `HUDCanvas.prefab`, `UIRoot.prefab`, `MainMenu.unity`

상태: 1~3단계(버튼·HUD·타워 창) **Verified** (2026-12-29 사용자 플레이 확인). 4단계 메뉴 화면 **Verified** (같은 날 사용자 플레이 확인).
타이틀 3D 배경 + 줌아웃 시작, 버튼 소리 = **Planned** (따로 승인).

- **바꾸는 법:** 프리팹을 손으로 고치지 말고 빌더를 고쳐 다시 실행(이름으로 찾아 덮어씀). `Tools/Cute Carnage/UI Skin/`
  1 스프라이트·폰트 → 2 버튼 → 3 HUD → 4 메뉴 화면(2를 다시 돌리면 로고 테두리가 풀리니 4도 다시), 펜스/타워 창은 `Tools/UI Builders/Build Structure Action Panel`.
  ⚠️ 예전 `Tools/Cute Carnage/HUD/2·3`(`HUDArtSetup`)을 실행하면 HUD가 옛 모양으로 돌아감.
- **종이 판 `Paper`:** Shadow / Sheet(9-slice + Mask) / 그 안에 Cloud(타일)·Blot 3개·CupRing / Tape. 얼룩이 종이와 따로라 판 크기를 바꿔도 안 늘어남.
  그림은 시안 px의 2배 → `pixelsPerUnitMultiplier = 2 / 배율`(HUD 1.2, 창 1.15).
- **버튼:** Main(주황)/Normal(종이)/Danger(빨강) + SpriteSwap(hover/press/disabled), `UIButtonFeel`이 1.04배/0.97배. Update 없음.
- **밤 색:** `PaperHudTheme`가 `OnPhaseChanged`에서 한 번만 종이·얼룩·글자색을 바꿈. GameOver/Victory는 그대로 둠.
  밤 얼룩 세기 = `nightCloudTint` 알파(0.35).
- **HUD 위치:** 왼쪽 위 = 체력·배고픔, 아래 가운데 = 기지 체력(판 없음, 사용자 요청), 가운데 위 = 낮/밤(시계 양옆 종이표 `LabelTag`·`DetailTag`, 게이지는 시계 아래 — 사용자 선택, 시계가 글자·게이지를 가리면 안 됨), 오른쪽 위 = 자원.
- **EventSystem은 `UIRoot.prefab` 안에 있음** (2026-12-29). `063acd7`에서 `Day.unity`의 것이 지워져 게임 안 버튼이 호버·클릭을 못 받았음.
  `Day.unity`에 또 만들지 말 것(두 개면 경고). `MainMenu.unity`는 자기 것을 따로 가짐.
- **폰트:** Fredoka SemiBold(OFL, `Fredoka-OFL.txt`). 가변 폰트라 faceIndex `4<<16`으로 뽑음. Static이고 ASCII + `· — – × ’`만 있음 —
  `→`는 기본 LiberationSans에서 빌려 옴(그래서 그 Fallback 에셋이 바뀜). 한글은 없음.
- **타워 창:** 업그레이드 뒤 수치(`7 → 10`)는 `TowerSlot.NextTierData`에서 읽음. 안 바뀌는 값·최고 티어는 화살표 없음.
- **타워·펜스 창 위치:** 대상의 오른쪽 옆에 열리고 카메라를 따라감. 오른쪽이 모자라면 왼쪽, 항상 화면 안. 간격은 `StructureActionPanelUI`의
  `TargetGap`/`ScreenMargin`(24). LateUpdate는 위치만 계산(상태 안 읽음).
- **홈베이스 창·건설 안내:** `TowerPlacementSetup`이 만듦(`Tower_Placement.md`). 타워 창의 MOVE/REMOVE 줄은 창 빌더가 만듦.
- **철거 확인 창** `RemoveConfirmUI`(UIRoot `RemoveConfirm`): REMOVE를 누르면 타워 창이 닫히고 가운데 "Really Remove?" + 돌려받는 자원.
  X / Esc 또는 버튼. 다시 만들기 = `Tower Placement/2 Build Home Base Window`. — **Reported implemented** (버튼 흐름만 실행 확인, 키 입력·사용자 플레이 전).
- 아직 안 바꿈: 월드 안내 글자(`[E]`, 수리)는 폰트만. `Day.unity`는 안 건드림.
- **메뉴 화면(4단계):** 각 패널 안 `Window`(종이+테이프)에 기존 버튼·글자를 옮겨 넣음. 켜고 끄기는 그대로 패널이 함.
  타이틀·설정 창은 왼쪽(`MenuCorner`), 일시정지·확인·게임오버는 가운데. 로고는 `MenuCanvas/Logo` 하나(항상 켜짐). 창이 로고를 덮지 않게 할 것.
  배경 단색 = MainMenu 카메라 색(`MenuBackground`), 3D 배경이 오면 교체. 메뉴 CanvasScaler는 높이 기준(넓은 화면에서 창이 안 잘리게).
- 메뉴의 `Day N / Saved`는 `MainMenuUI`가 저장 파일에서 한 번 읽음. 저장이 없으면 `No saved game` + Continue 꺼짐.

## 끝 화면 3종 (사망 → 기지 파괴 → 승리 순서로 하나씩, 사용자 확인 후 다음)

- **사망 `YOU DIED` — Reported implemented** (2026-12-29, 짧은 실행 확인: 연출·다시하기 복구 숫자 정상. 사용자 플레이 전).
  - 월드: `PlayerDeathScene`(UIRoot의 GameOverPanelUI와 같은 오브젝트). 쓰러짐·피·카메라 접근·색 빠짐·조명, 가까운 좀비 3마리는 물고
    최대 9마리는 둘러쌈. `Zombie.cs`는 안 건드리고 `PlayableGraph`로 클립만 덮음. 단계가 GameOver가 아니게 되면 전부 원복.
    주변에 좀비가 없으면(굶어 죽음) 피가 안 나옴. 펜스·건물에 막힌 좀비는 안 옴.
  - 누운 클립들은 엉덩이가 원점이라 땅에 0.45m 묻힘 → `lyingLift`로 올림.
  - 카메라: `CameraFollow.Focus / ClearFocus`.
  - UI: `DeathContent`(`DeathScreenUI`), 종이 창 없음, HUD 숨김. 피 그림 = `Art/UI/EndScreens/`, R 명암 / G 흐름이 닿는 시각 / A 모양,
    `UI/BloodFlow` 셰이더가 Image 알파를 흐름 진행도로 씀(색 데이터가 아니라 sRGB 끔).
  - 만드는 곳: `PaperUISkin.BuildDeathScreen`(메뉴 4 `BuildMenus`에 포함).
- **기지 파괴, 승리 — Approved design** (시안 승인 2026-12-29, 미구현. 지금은 종이 창). 소리는 세 화면 모두 따로 승인 필요.
