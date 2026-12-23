# 서쪽 마트

관련 코드/에셋: Prefabs/Map/Mart/, Art/Buildings/Mart/, Day.unity Mall_1F, HouseRoofVisibility(keepShadows)

상태 표기(Verified / Reported implemented / Approved design / Planned)는 CLAUDE.md 규칙 2와 같다. 이 주제를 수정하면 이 파일을 갱신한다.

**서쪽 마트 모듈 (2026-12-06):** 회색 박스 모듈 프리팹 `Assets/Prefabs/Map/Mart/Modules/` — `Wall_4m`/`Wall_2m`/`Wall_Window_4m`/
`Wall_WindowBroken_4m`/`Wall_Door_4m`(문 구멍 2.4×2.6)/`Wall_OpenFrame_4m`(3.4×3.2 개방)/`Corner_Pillar`(0.6)/`Shelf_Unit_2m`(아래 "마트 선반").
규격: 높이 4m, 두께 0.5m, 벽은 피벗 = 벽 중심선의 시작 끝(아래), 로컬 +X로 뻗음, 2m 격자. 모델이 오면 프리팹 안 큐브만 교체(배치된 인스턴스 자동 반영).
유리 `Art/Materials/Graybox/Mat_Graybox_Glass.mat`(URP Lit 투명). 씬: `Mall_1F/Shell`(인스턴스 72개) — 사용자 배치를 2m 격자에 맞춤: 본관 x -180~-132 × z 14~60,
동쪽 입구 z 42~50(OpenFrame×2), 남쪽 출구 x -138~-134, 내부 벽 x -180의 창고 통로 z 44~48, 창고 x -194~-180 × z 24~50, 창고 남쪽 뒷문 x -190~-186.
예전 벽은 `Mall_1F/Walls_Old`(비활성, 비교용 — 필요 없으면 삭제), Floor는 새 외곽에 맞춰 늘림. 카메라 쿼터뷰(yaw 회전)는 보류(사용자 결정).
식량 노드는 마트 프리팹/그룹 밖에 둘 것(Apply 시 PersistentId가 프리팹으로 올라감). — **Reported implemented** (Scene 캡처 확인, 사용자 확인 전).
**마트 벽 아트 (2026-12-06):** `Wall_4m` 프리팹의 큐브를 `Model`(`Art/Buildings/Mart/Mart_Wall_4m.fbx`, 38면/142삼각형, 로컬 x 4 — FBX가 x -4..0으로
미러되어 들어옴) + 루트 BoxCollider(4×4×0.5)로 교체. 사용자가 Tripo로 만든 벽을 단면 측정 → Blender 스크립트로 깨끗한 메시를 새로 만들고, Tripo 텍스처의
판자 8장(2m) 구간을 트림 시트로 구움: `Textures/T_MartWall_BaseColor.png`(1024×2580, 512px/m, 위쪽 4m = 정면 입면, U는 2m마다 반복, 아래 띠들 = 턱/윗면),
`T_MartWall_Normal.png`(Tripo 노멀이 지저분해 색 텍스처의 홈에서 생성), 머티리얼 `M_MartWall.mat`(URP Lit, smoothness 0.2). 단면은 앞뒤 대칭(안쪽 면도 같은 모양 —
그래서 벽 방향을 뒤집어도 됨). 구간 높이: 받침 0~0.16, 빨간 하단 ~1.02, 몰딩 ~1.08, 크림 ~3.33, 처마 턱 ~3.40, 상단 띠 ~3.816, 캡 ~3.88, 철골 홈 ~3.96, 레일 ~4.0.
원본/스크립트(저장소 밖): `OneDrive/Desktop/Cute Carnage/Art/Landscape/West_Mart/Mart_Wall/` — `build_mart_wall.py`(Blender 백그라운드 실행, 단면 SECTIONS가 기준값),
`Clean/Mart_Wall_Clean.blend`.
**7개 모듈 전부 (2026-12-06):** `build_mart_modules.py`(같은 폴더, `build_mart_wall`을 import — 다시 굽지 않음)가 같은 단면·같은 트림 시트로
`Art/Buildings/Mart/Models/Mart_*.fbx` 7개를 만듦. 창/문 구멍은 단면에 맞춤: 창 = 몰딩 위 1.08 ~ 처마 턱 3.33(창틀+가운데 세로살, 유리는 별도 오브젝트 `Glass` →
`M_MartGlass`), 깨진 창 = 유리 조각 4개, 문 = 0.8~3.2 × 높이 2.6(빨간 철문 두 짝: 왼쪽 활짝, 오른쪽 35°; 프리팹 자식 `DoorLeaf_L`/`DoorLeaf_R` BoxCollider 1.1×2.46×0.1 — 문 모양을 바꾸면 각도도 맞출 것), 개방 문틀 = 기둥 0.3 + 위 3.33부터 인방,
기둥 = 단면 깊이+0.03의 사각 기둥(0.63). 잘린 면(창턱 윗면/인방 밑면)과 틀은 회색 한 점 UV, 벽 끝면은 크림 한 점 UV. 프리팹 = `Model`(FBX, 로컬 x = 길이, 기둥 0) +
예전 회색 박스 큐브는 렌더러만 지우고 콜라이더로 남김(Wall_4m만 루트 BoxCollider). 모양을 바꾸려면 스크립트 수정 → 두 스크립트 다시 실행(벽 스크립트는 굽기만) → FBX 복사.
— **Reported implemented** (Scene 캡처: 연속 이음새, 창/입구/뒷문 확인; 사용자 확인 전).
**마트 지붕 (2026-12-07):** 천장 없음(카메라가 위에서 봄), 평지붕만 — 덱 3.5~3.7m(벽 꼭대기 4.0, 캡이 난간 역할), 콜라이더 없음.
타일 프리팹 `Prefabs/Map/Mart/Modules/Roof_4x4`/`Roof_4x2`/`Roof_2x2`/`Roof_Skylight_4x4`/`Roof_SkylightBroken_4x4`/`Roof_Hole_12x12`(3×3칸) — 피벗 = 바닥(y 0)의
최소 x/z 모서리, 타일이 벽 중심선까지 덮어 가장자리는 벽 속에 숨음. FBX `Art/Buildings/Mart/Models/Mart_Roof_*.fbx`(자식 `Roof` = `M_MartRoof`
— GPT 방수 시트 텍스처 `T_MartRoof_BaseColor.png`, 1장 = 4m, UV +0.25로 이음매가 2m 격자에 옴, Base Color 0.85; `Trim` = `M_MartWall` 회색 채광창 턱/빨간 철골;
`Glass` = `M_MartGlass`, 그림자 안 드리움). 채광창 = 2×2m 구멍 + 0.3m 턱 + 유리 피라미드(깨진 건 두 면 없음), 구멍 = 들쭉날쭉한 지름 ~10m(2026-12-07 사용자 요청으로 4배) + 빨간 보 4개(둘은 꺾여 처짐).
원본 스크립트(저장소 밖) `OneDrive/Desktop/Cute Carnage/Art/Landscape/West_Mart/Mart_Roof/build_mart_roof.py`(벽 스크립트의 트림 시트 UV를 import).
씬 `Mall_1F/Roof`: `Roof_Main`(136개, 채광창 5·깨진 채광창 1·구멍 1 = x -160..-148 × z 30..42)·`Roof_Storage`(28개, 오른쪽 열은 4x2를 90° 회전, 구석 2x2).
숨기기 = 기존 `HouseRoofVisibility`에 `keepShadows` 옵션 추가 — 켜면 SetActive 대신 렌더러를 **ShadowsOnly**로(그림자 안 드리우는 유리는 끔).
트리거 `RoofTrigger_Main`/`RoofTrigger_Storage`(Ignore Raycast, 높이 3.5, 벽에서 0.3m 안쪽)가 각자 자기 지붕만 숨김. 이벤트(트리거) 기반, 폴링 없음.
소품(실외기·환기구·해치·안테나·간판 틀)은 Tripo 모델 대기 — **Planned**. 사용자의 `Interior/Checkout_*` 회색 박스(6.7m)가 지붕을 뚫고 나옴.
— **Reported implemented** (Scene 캡처 확인; Play Mode·사용자 확인 전).
**마트 선반 (2026-12-08):** 사용자 GPT 이미지(빈 양면 선반)를 레퍼런스로 Blender에서 새로 만듦(Tripo 아님). 프리팹 `Prefabs/Map/Mart/Modules/`:
`Shelf_Unit_2m`(양면 곤돌라 2×1.2×1.8, 피벗 바닥 중앙 — 예전 회색 박스 프리팹을 같은 GUID로 덮어씀), `Shelf_EndCap`(1.2×0.6×1.8, 빨간 빈 사인판 포함),
`Shelf_Wall_2m`(벽면 2×0.6×2.2) — 한쪽 면 선반은 피벗 = 뒷면 가운데 바닥, 앞 = 로컬 +Z. 각 루트에 BoxCollider. 선반판: 곤돌라 바닥+0.75/1.3, 엔드캡 +0.6/1.05, 벽면 +0.6/1.05/1.5.
머티리얼 `M_MartShelf`(URP Lit, smoothness 0.3) = 트림 시트 `T_MartShelf_BaseColor/Normal.png`(1024×2048: 위 = 타공판 2m 가로 반복, 4cm 간격 사각 구멍 +
1m마다 홈 파인 세로 기둥; 가운데 = 옆판 높이별 크림+빨간 띠(꼭대기에서 0.106~0.29m); 아래 = 단색 칸). 색은 레퍼런스에서 샘플링해 스크립트로 그림, 노멀은 높이맵에서 생성.
상품은 없음(빈 선반) — 상품 색 블록·식량 노드는 따로 올릴 것. 곤돌라를 이어 붙이면 옆판이 두 겹(0.12m)이 됨.
원본(저장소 밖) `OneDrive/Desktop/Cute Carnage/Art/Landscape/West_Mart/Mart_Shelf/` — `shelf_atlas.py`(공용 레이아웃·색), `make_shelf_textures.py`(일반 python),
`build_mart_shelves.py`(Blender).
— **Reported implemented** (Scene 캡처: 근접·게임 시점; 사용자 확인 전).
**매장 선반 배치 (2026-12-08):** 사용자의 회색 박스 배치(`Interior/Shelf_*`)를 그대로 따라 `Mall_1F/Fixtures/<원래 이름>` 아래 108개로 교체 —
벽에서 1.5m 안 박스 = 벽면 선반(뒷면 = 벽 중심선 + 0.26m), 나머지 = 곤돌라 n개(round((길이-1.2)/2)) + 양끝 엔드캡. 교체한 회색 박스는 비활성(삭제 안 함).
창고 안 `Shelf_1 (3)/(4)/(5)`·마트 밖 `Shelf_2 (1)`·`Checkout_*` 박스는 그대로(창고 랙·계산대는 나중에). 겹침 검사 0(선반끼리·Interior·벽 콜라이더).
— **Reported implemented** (위 시점 캡처; Play Mode·사용자 확인 전).
**계산대 (2026-12-08):** 사용자 GPT 이미지 기준 Blender 제작. 프리팹 `Checkout_Counter`(3.04×1×0.95m 몸통 + 등록기 높이 1.62, 짙은 받침/빨간 띠/크림,
리브 벨트, 4×2 키 등록기·화면, 2×3칸 열린 서랍; 피벗 바닥 중앙, 등록기 = 로컬 -X, 계산원 쪽(서랍) = 로컬 +Z, BoxCollider 몸통만)·`Checkout_Stool`(0.42×0.65)·
`Checkout_Stanchion`(높이 1.0, 빨간 줄 끝만 짧게, CapsuleCollider). 머티리얼 `M_MartCheckout` = `T_MartCheckout_BaseColor/Normal.png`(512, 위 = 벨트 리브 1m 가로 반복, 아래 = 단색 칸).
원본 `OneDrive/.../West_Mart/Mart_Checkout/`(`checkout_atlas.py`, `make_checkout_textures.py`, `build_mart_checkout.py`).
씬 `Mall_1F/Fixtures/Checkouts/Lane_0~3` = `Interior/Checkout_0~3` 회색 박스 자리(z 18.6, 비활성으로 둠), 등록기는 남쪽(출구), 계산원은 서쪽, 의자·봉은 레인마다.
다른 `Checkout_0 (1)/(2)/(4)`(긴 박스)·`(5)~(8)`(6.7m 기둥)·`(3)`(창고)은 그대로. — **Reported implemented** (근접 캡처, 겹침 0; 사용자 확인 전).
**냉장고 (2026-12-08):** 사용자 GPT 이미지 기준 Blender 제작, 장식 전용(문 여닫기·손 뻗는 애니 없음 — 식량 노드는 냉장고 앞 바닥에 둘 것).
FBX `Mart_Fridge_2Door.fbx` 하나에 오브젝트 4개: `Body`(2×0.86×2.2m, 크림+빨간 띠 헤더, 짙은 문틀·손잡이, 철망 선반 4단), `Glass`(멀쩡한 유리 → `M_MartGlass`),
`GlassBroken`(들쭉날쭉 구멍 난 유리), `Light`(안쪽 위 조명 띠 → `M_MartFridgeLight`, Emission HDR 1.8~2.0이라 Bloom으로 번짐). 프리팹 `Fridge_2Door`(유리+조명 켬)·
`Fridge_2Door_Broken`(깨진 유리, 조명 꺼짐) — 같은 FBX에서 자식만 켜고 끔. 피벗 = 뒷면 가운데 바닥, 앞 = 로컬 +Z(벽면 선반과 같음), 루트 BoxCollider. 머티리얼 `M_MartFridge` =
64px 단색 칸 텍스처 `T_MartFridge_BaseColor.png`(Point 필터, 노멀 없음). 원본 `OneDrive/.../West_Mart/Mart_Fridge/build_mart_fridge.py`(텍스처까지 Blender 안에서 생성, 색은 상단 COLORS).
배치 안 함. — **Reported implemented** (근접·게임 시점 캡처; 사용자 확인 전).
**실내 기둥 (2026-12-08):** 사용자 GPT 이미지 기준. 프리팹 `Column`(0.4m 사각, 높이 3.5 = 지붕 덱 밑면, 크림 몸통 + 바닥 1.4m 빨간 보호판·모서리 금속 앵글 + 위 0.3m 회색 캡,
피벗 바닥 중앙, BoxCollider 0.45). FBX `Mart_Column.fbx`(110삼각형), `M_MartColumn` = 32px 단색 칸 `T_MartColumn_BaseColor.png`. 원본 `.../West_Mart/Mart_Column/build_mart_column.py`.
배치 안 함. — **Reported implemented** (근접 캡처; 사용자 확인 전).
**창고 랙 (2026-12-09):** 사용자 GPT 이미지(상자 실린 철제 랙) 기준, 상자는 빼고 빈 랙만 — 물건/상자는 사용자가 올려 파밍용으로 씀. 프리팹 `Rack_2m`
(2.0×1.0×2.4m, 짙은 회색 기둥 0.09m + 슬롯 구멍, 주황 보·연결판·볼트, 회색 철판 선반 3단(윗면 바닥+0.24/0.98/1.67) + 맨 위 2.26은 틀만, 받침판;
양쪽이 열림(앞뒤 대칭), 피벗 바닥 중앙, 긴 쪽 = 로컬 X, 루트 BoxCollider 2×2.4×1). FBX `Mart_Rack_2m.fbx`(1370삼각형), `M_MartRack`(M_MartColumn 사본, smoothness 0.35)
= 64px 단색 칸 `T_MartRack_BaseColor.png`. 원본 `.../West_Mart/Mart_Rack/build_mart_rack.py`. 선반 위 물건은 루트 콜라이더(전체 박스) 안에 들어가지만
`PlayerInteractor`는 OverlapSphere로 찾으므로 상호작용은 막히지 않음. 배치 안 함. — **Reported implemented** (근접·게임 시점 캡처; 사용자 확인 전).
**채소 매대 (2026-12-09):** 사용자 GPT 이미지 기준, 빈 매대(상품은 사용자가 올림). 프리팹 `ProduceBin`(2.0×1.2m, 윗면이 앞 0.6m → 뒤 1.0m로 기울어짐, 붉은 나무 몸통 + 0.15m 간격 판자 홈 + 모서리 기둥, 크림 테두리·칸막이로 3×2칸, 칸 바닥(밝은 나무)은 기운 면에서 0.09m 아래, 앞 위 가장자리 빨간 띠; 피벗 바닥 중앙, 앞 = 로컬 +Z, 루트 BoxCollider 2×1×1.2). FBX `Mart_ProduceBin.fbx`(184삼각형), `M_MartProduceBin`(M_MartColumn 사본, smoothness 0.25) = 64px 단색 칸 `T_MartProduceBin_BaseColor.png`. 원본 `.../West_Mart/Mart_ProduceBin/build_mart_produce_bin.py`(기운 면 좌표계 `P3(u, v, n)`으로 칸을 만듦). 배치 안 함. — **Reported implemented** (근접·게임 시점 캡처; 사용자 확인 전).


**소품 폴더 정리 (2026-12-10):** 씬 맨 위에 흩어져 있던 소품 59개를 구역 `Props` 아래 종류별 그룹으로 이동(월드 위치 유지, 부모는 단위 변환).
마트 = `Zone_West_MallStore/Props/{BrokenCars 12, Pallets 9, WoodenBoxes 5, Benches 2, Misc 2, Racks 10, ProduceBins 1}`,
마을 = 기존 `Zone_South_RuinedVillage/Props/*`에 합침. `Mall_1F` 안쪽 구조와 이름은 그대로. 밭 프리팹(`Farm2&Props`)도 그대로.
**반쯤 열린 상자 (2026-12-22):** `Prefabs/Props/HalfOpenCardboardBox`(0.60×0.31×0.33m, LOD 204/108/26 tris, 덮개 40°, 앞왼쪽 윗모서리 찌그러짐, 얼룩 없음 — 데칼로 나중에). Codex가 Blender 스크립트로 제작(`Art/Props/HalfOpenCardboardBox/Source~/build_half_open_box.py`, OneDrive 사본), Unity 확인은 `Tools/West Mart/Verify and Capture HalfOpenCardboardBox`. 검수 기록 `Reference~/Review.md`, 이미지는 OneDrive. — **Verified**(Unity 캡처, 사용자 최종 승인). 씬 배치 전.
**마트 간판 (2026-12-22):** `Prefabs/Props/MartSigns/MartSign_Facade`(12×2m, 1400 tris, 피벗 = 벽에 닿는 뒷면 아래 가운데) / `MartSign_Pole`(6×8m, 1858 tris, 피벗 = 두 기둥 사이 바닥). 정면은 +Z를 등지고 -Z(카메라)를 봄. 불 꺼진 상태(사용자 결정) — 발광·깜빡임·불꽃 없음, 광원은 사용자가 나중에 추가. `BrokenSign`(Scripts/Environment)은 매달린 T/조명 흔들림만 담당, 게임 상태는 안 읽음. 스크립트 `Source~/build_mart_signs.py`, 메뉴 `Tools/West Mart/Build MartSigns Prefabs`. — **Reported implemented**(씬 조명 캡처만 확인, Play 미확인). 배치: `Filler/West/Landmarks` 정면 (-141, 3.1, 13.71), 기둥 (-95, 0, 34.5). 소리 없음.
**마당 키트 (2026-12-22):** `Prefabs/Props/MartYard/` 10개 — `YardWarehouse_{Closed,Damaged}`(12×14m, 못 들어감), `YardDock`, `YardContainer_{Red,Teal}_{Closed,Open}`, 지붕·셔터. -Z가 카메라. 메뉴 `Tools/West Mart/Build MartYard Prefabs`(재실행하면 덮어씀). 숨은 마당 컨테이너는 닫힌 것만(열면 입구 막힘). — **Reported implemented**(캡처 확인, 사용자 승인, Play 미확인). 씬의 임시 도형 교체 전.
