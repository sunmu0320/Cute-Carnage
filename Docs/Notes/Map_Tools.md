# 맵 에디터 툴

관련 코드/에셋: CliffShape, CliffMeshBuilder, PerimeterCliffBuilder

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

**절벽/언덕 툴 (2026-11-19, 에디터 전용):** `GameObject > Cute Carnage > Cliff Shape`로 만들고 Splines 패키지(2.8.4)의
Create Spline 도구로 점을 찍음 (Inspector `Draw Points` 버튼이 켜 줌, `Edit Points` = Spline 컨텍스트 + Move). 닫힌 스플라인 = 고원, 열린 스플라인 = `thickness` 폭 능선. `CliffShape`는 수치만 보관(런타임 코드 없음),
`CliffMeshBuilder`(Editor)가 윗면(잔디/자갈, `Cute Carnage/Cliff Top` 셰이더, 월드 XZ)+벽(URP Lit, `Texture/Seamless Faceted Cliff Rock Wall.png` + 그레이스케일에서 만든 `_Normal` 사본, Tiling 0.1 = 10m, UV는 미터 단위; 사용자가 GPT로 생성)
메시와 노이즈 없는 기둥 콜라이더를 만들어 `Assets/Generated/Cliffs/Cliff_<guid>.asset` 하나에 저장. 스플라인/수치/Undo 변경 0.3초 뒤
1회 재생성(`CliffRebuild`), `Tools/Cute Carnage/Rebuild All Cliffs`. 머티리얼 `Assets/Art/Materials/Cliff/`. 절벽 삭제 시 메시 asset은
남으므로 직접 지울 것. ⚠️ 좀비와 돌멩이 탄환은 transform 이동이라 절벽을 통과함 — 플레이어만 막힘 (NavMesh는 지역 좀비 작업 때 Planned).
점은 항상 지형에 붙음(추가/이동 시 카메라 광선이 지형과 만나는 곳, 멀면 수직 낙하). 윗면 가장자리는 바위 띠(`rimWidth`/`rimDrop`,
좁은 도형이면 자동 축소), 잔디는 그 안쪽만. Inspector `Add Lower Tier`(Drop/Spread) = 복제 후 높이↓·외곽 확장(열린 능선은 두께↑), 새 seed/새 asset.
돌 메시 자동 배치(C 단계)는 Planned. — **Reported implemented** (컴파일 + 테스트 고원/능선 생성·캡처 확인 후 삭제; 사용자 직접 사용 전).

**외곽 지형 자동 생성 (2026-11-24, 에디터 전용 1회성 툴):** `Tools/Cute Carnage/Build Perimeter Cliffs` (`Assets/Editor/PerimeterCliffBuilder.cs`).
1차(CliffShape 능선 띠)는 사용자가 "밋밋하다"고 해서 폐기 → **지형 heightmap 방식(A안)**으로 교체. 외곽선 = `MapTerrainMask.png` 외곽 경계를 HomeBase 중심
극좌표 720개 광선으로 읽고 옥타브 펄린으로 안 15m/밖 10m 흔들기 + 서쪽(Mall 쪽) 최대 40m 확장, 보호 구역(남쪽 마을 중 `Resources` 제외 전부,
`Map_Blockout/Roads`, HomeBase의 XZ 박스 + 8m) 안으로는 clamp. 외곽선 바깥 = 폴오프 경사(30m) × 2D 옥타브 노이즈 언덕(최대 16m, 남쪽은 카메라 때문에 5m)
× 계단형 높이 곡선(단 4m, 경사면 35%) — 영상(밥따뚜 절차적 맵 생성)의 펄린/옥타브/폴오프/높이 곡선 그대로. 발치 선도 노이즈로 ±7m 흔듦(보호 구역 쪽은
바깥으로만). 80~110m 밖에서 원래 지형으로 복귀. 물이 외곽에 닿는 곳(폭포·남쪽 호수·동쪽 강 끝)은 원래 테두리 유지(12광선에 걸쳐 섞음).
페인트: 경사 28°↑ 새 레이어 `TL_CliffRock`(절벽 바위 텍스처, 지형에 레이어 추가됨), 14~28° 자갈/흙, 평지는 풀 섞기. 급경사엔 풀 디테일 제거.
넓어진 땅은 옛 테두리 10m 안쪽 페인트·풀 복사(구조물 바닥 아래는 풀 복사 안 함). 바위/나무 자동 배치는 2026-11-25 사용자 요청으로 삭제
(외부 에셋이라 게임과 안 맞음 — 사용자가 자기 나무로 직접 꾸밈). 스크립트의 `BigRocks`/`SmallRocks`/`Trees` 경로 목록은 비어 있고, 비면 배치 안 함
(경로를 넣으면 급경사/발치/평평한 단에 다시 뿌림). `BoundaryWall`(외곽선 6m 밖 투명 양면 MeshCollider, 높이 -10~50m) = 실제 경계.
`RimRocks`(투명 박스 146개) + `RimRock_*_Visual` 비활성화. 수치는 스크립트 상단 const, 다시 실행하면 원래 지형에서 새로 생성(약 7초).
되돌리기 = `Tools/Cute Carnage/Remove Perimeter Cliffs` — 지형 원본(높이·페인트·풀)은 첫 실행 때 `EditorBackups/PerimeterTerrainOriginal.bytes`(Assets 밖)에 저장.
⚠️ Ctrl+Z는 믿지 말 것 — UIRoot의 "Driving RectTransform" Undo 기록이 끼어들어 한 번에 안 돌아감. 편집 영역(x -380~350, z -320~380)을 바꾸면
백업과 크기가 안 맞으므로 먼저 Remove → 백업 파일 삭제 → 수정 → Build. 작업 중 에디터에서 Mall(`Zone_West_MallStore` 자식들)이 x -29m / z +19m 옮겨져 있었음(툴이 한 것 아님, 미저장).
— **Reported implemented** (자동 확인: 남쪽 마을/HomeBase 아래 지형 높이·페인트 변경 0, 보호 콜라이더와 생성 콜라이더 겹침 0, 위/게임 각도 캡처;
사용자 직접 확인 전. Day.unity 저장 안 함).


## 절벽 바위 (`Art/Nature/CliffRocks/`) — Reported implemented (2026-12-28)

- 바위 8종(판석 2, 큰 바위 2, 중간 2, 턱, 잔돌). LOD0 224~545 tris, LOD1 42%, LOD2 16%(그림자 없음). 재질 하나 `M_CliffRock`
  (1024 색·노멀, 512 AO). 색은 `CliffWall`에 맞춘 갈회색. 밝기는 재질 Base Color, 요철은 Normal 세기(0.6)로 조절.
- 배치: `Map_Blockout/CliffRocks/{Hills, Perimeter}` 총 2440개. 잔돌 외에는 LOD1 convex collider. 강가 돌은 그대로.
- 원본(git 제외) `ArtSource/CliffRocks/`: `build_rocks.py`(Blender, 모델+텍스처) → `find_edges.py`(지형 낭떠러지 찾기, `h.bin` 필요) →
  `place_rocks.cs.txt`(@MODE = Hills/Perimeter) → `cleanup.cs.txt`(묻히거나 뜬 바위 삭제).
  다시 배치하면 그 그룹을 지우고 새로 만드므로 손으로 옮긴 바위도 사라진다.
- 배치 스크립트는 길·흙길·자원 노드·다른 물체를 피한다. 언덕이나 외곽 지형을 바꾸면 바위도 다시 배치할 것.
