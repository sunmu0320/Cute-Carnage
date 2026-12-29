# 맵 채우기 계획 (데모)

상태: **Approved design** (2026-12-21 사용자 결정), 서쪽만 록아웃 완료(아래).

- 범위: 데모는 남쪽 마을·서쪽 마트 + 기지에서 두 곳으로 가는 길 주변만. 북·동은 울타리+안개로 막음(안 보이거나 못 감).
- 순서: 큰 것 → 작은 것. ①지형(언덕·절벽) ②랜드마크(오두막·폐가·차) ③군락(나무·바위 흩뿌리기) ④작은 디테일(풀·잔해·데칼).
- 나무: 보이는 나무는 전부 채집 가능 (`Tree1~5`, `NoLeafTree`). 장식 `PT_Pine` 금지. 배치 후 `Assign Resource Node PersistentIds`.
- 샛길: 큰길 중간에 갈라지는 작은 길.
- 숨겨진 요소: **지금은 공간만 비워 둠** (빈 `HiddenSpot_<번호>` 오브젝트로 위치 표시). 내용은 후보 중 나중에 결정.
  - 후보(Planned): ①자원 은닉처(고물·식량 묶음, 며칠 뒤 재생) ②생존자 캠프 흔적(쪽지=세계관) ③잠긴 상자/창고(도구 필요) ④얕은 동굴 입구·협곡(지붕 없음, 카메라 가림 방지) ⑤추락 차량/헬기 잔해 ⑥작은 위험 지대(낮 좀비 소수+좋은 보상) ⑦전망대(맵 밝힘·안개 걷힘).
- 계층: `Map_Blockout/Filler/<지역>/{Terrain, Landmarks, Trees, Rocks, Props}`.
- 제약: 기지 반경 ~20m 비움, 좀비 경로·큰길 막지 않기.

## 서쪽 길·마트 록아웃 (2026-12-22) — 배치는 사용자 확인(캡처), 플레이 확인 전
- `Map_Blockout/Filler/West/{Roads,Markings,Buildings,Landmarks,Props,Graybox}`. 인도·표시는 `Prefabs/Props/StreetKit`, `BO_*` = 임시 박스(전부 교체됨, 꺼 둠).
- 구조 참고: `Docs/Concepts/West_Mart/`(그대로 베끼지 않음, 기존 에셋 우선). 주유소는 보류, 자리 = `Reserved_GasStation` (-73.5, 73.2).
- 편의점은 (-59.8, 46)으로 이동. 아스팔트 z 25.1~31.1, 연석 사이 6.25m. 표시는 y 0.02(0.01은 멀리서 사라짐).
- 편의점 정문 막힘은 해결(2026-12-22, 사용자): 높이 y -0.56, 콜라이더 180도 회전. 캡슐 캐스트로 정문 통과 확인, 플레이 확인 전.
- **도로 정리·얼룩 (2026-12-22)** — Reported implemented(캡처 확인, 플레이 확인 전). 마을길 입구 아스팔트를 연석까지 넓힘, 도로·인도 위 지형 풀 제거(`New Terrain 3.asset`).
  얼룩 = `Filler/West/Stains` 105개, 프리팹 `Prefabs/Props/GroundStains/Stain_*` 8종(바닥 y 0.03 평면, 콜라이더 없음, 재질 진함/`_Faint`). 크기를 섞고 noise로 배치할 것(같은 크기 반복 금지 — 사용자).
  그림은 `Art/Props/GroundStains/Source~/make_ground_stains.py`. Decal Renderer Feature는 꺼져 있어 안 씀.
- **표면 때 (2026-12-22)** — Reported implemented(캡처 확인, 플레이 확인 전). `Art/Materials/SurfaceGrime/`: 셰이더 1개 + 재질 `M_Grime_{Pavement,Wall,Fixture}`.
  프리팹 23개(마트 벽·기둥·선반·계산대·냉장고·랙·매대, StreetKit 인도)의 렌더러 아래 자식 `Grime`(같은 메시 한 번 더 그림). 월드 좌표 noise라 모듈마다 무늬가 다름. 모델 메시를 바꾸면 `Grime` 메시도 바꿀 것.
  조절: `_Coverage`(양), `_Strength`(진하기), `_Size`(큰 얼룩 크기 m), `_Streaks`(벽 흘러내림).
- **회색 상자 교체 (2026-12-28)** — Reported implemented(캡처·길 막힘 검사, 플레이 확인 전). 프리팹 `Prefabs/Props/WestRoad/`, 원본(git 제외) `ArtSource/WestRoad/`(`RoadBlocks/build_roadblocks.py`의 함수를 빌려 씀).
  타이어 수리점 `Buildings/TyreShop_Lot`(5.1k tris, 못 들어감, 셔터 앞 흙 진입로), 정류장 `Props/BusShelter_Stop`(유리만 투명 재질), 캠프 `TentYard`(천막·모닥불·고철 울타리, 입구 3m). 앞면은 -Z(카메라 쪽).
  `place.cs.txt`를 다시 돌리면 이 세 그룹을 새로 만들어 손으로 옮긴 건 사라짐.
- 투명 URP Lit 얼룩은 `Preserve Specular`를 끌 것 — 켜면 판 전체가 희미한 네모로 비침.
- **서쪽 언덕 (2026-12-22)** — Reported implemented(캡처·길 막힘 검사, 플레이 확인 전). `Filler/West/Terrain/Hill_*` 7개: `CliffShape` 3~4개를 크기·높이 다르게 비껴 겹침(마을 `Hills/Cliff2` 방식). 둘레에 `Filler/West/Trees` 41그루(채집 가능, ID 있음), `Rocks` 40개.
- 얼룩 추가: 마트 뒤편 `Filler/West/Stains/BackLot` 62개, 마을 도로 `Zone_South_RuinedVillage/Stains` 110개.

## 남쪽 마을 (2026-12-23) — Reported implemented (캡처·물리 검사, 플레이 확인 전)
- **길 경계석:** `Zone_South_RuinedVillage/VillageCurbs`(61조각), 메시 `Art/Props/StreetKit/VillageCurbs.asset`. 칠해진 `TL_Road` 가장자리를 따라 뽑음(높이 0.15, 폭 0.3), 흙길·광장 입구는 비움. 지형은 안 건드림.
  플레이어 캡슐로 11곳 양방향 넘기 확인. 끄려면 이 오브젝트만 비활성화. 마을 길 자료 `village_roads.json`은 지금 칠해진 길과 다르니 쓰지 말 것.
- **분수 광장 소품:** `Fountain/PlazaProps` — 수레·탁자·상자·벤치·가로등·자전거·화초. 네 방향 길목은 비워 둠.
- **자원:** 음식 51 → 34(몰린 곳부터), 스크랩 53 → 69(`Resources/Scraps`).

## 북·동 차단: 부서진 다리 (2026-12-28) — Reported implemented (캡처·길 막힘 검사, 플레이 확인 전)
- `Terrain_Features/Bridges/BrokenBridge_{North,East}`(기지 북 z 78, 동 x 45). 프리팹 `Prefabs/Props/BrokenBridge/BrokenBridge_{A,B}`, 3.7~3.9k tris, 재질 하나(2048 색·노멀, 1024 AO). 물 위 잔해는 징검다리로 보여 줄임.
- 끊긴 데까지 걸을 수 있고, 가운데는 투명 `GapBlocker`가 막음. 옛 회색 `Bridge_0/1`은 꺼 둠(`MapGreyboxBuilder`로 다리를 다시 만들면 되살아남). `Bridge_2`(82, 162)는 그대로.
- 원본(git 제외): `ArtSource/BrokenBridge/build_bridge.py`.
- **마을 동쪽 우회로 3곳도 막음 (2026-12-28):** `Map_Blockout/RoadBlocks/{PondRoad_North, PondRoad_South, EastField}`. 도로 (87, -36)·(136, -66) = 차·바리케이드·콘크리트, 빈 땅 (165~201, -104) = 바위 능선 + 부서진 차. 나무는 캘 수 있으므로 길을 막는 데 쓰지 않음(사용자).
  틈마다 투명 `GapBlocker`가 있음. 길 검사로 북·동 전체가 닫힌 것 확인(그쪽 자원 190개는 데모에서 못 감, 마을·서쪽 자원은 잃은 것 없음).
- 장애물 프리팹 `Prefabs/Props/RoadBlocks/RoadBlock_{Jersey, JerseyBroken, Tooth, Barricade, Spikes}`: 104~660 tris, 재질 하나(1024). 원본(git 제외) `ArtSource/RoadBlocks/`: `build_roadblocks.py`, `place_blocks.cs.txt`(다시 돌리면 `RoadBlocks` 그룹을 새로 만들어 손으로 옮긴 건 사라짐).
- 다시 열려면 `RoadBlocks`와 `BrokenBridge_*`를 끄면 됨.

## 까마귀 무리 (2026-12-29, Reported implemented — 플레이 확인 전)
- 씬 `Map_Blockout/Crows`: 무리 10개(34마리) + 앉을 자리 `Spots` 43곳(`CrowSpot`). 장식일 뿐 충돌체·저장 없음.
- `CrowFlock`(트리거 구, Ignore Raycast 레이어): 매 Day·재시도마다 빈 자리를 무작위로 고름. 플레이어가 약 12m(지붕 14m) 안에 오거나 50~140초 쉬면
  날아가고, 12~30초 뒤 다른 자리에 내려앉음(절반은 플레이어 16~32m 근처). 밤에는 없음. 50m보다 멀면 바로 앉아 있고, 가까우면 화면 밖에서 날아옴.
- 자리 추가: `Spots`의 `CrowSpot`을 복제해 옮김(발 위치는 `Perches`, 나무·소품·자원 노드 피하기).
- `Crow`: 앉아 있을 땐 0.8~3.5초마다 쪼기/두리번/방향 틀기, 화면 밖이면 쉼. 날아가면 4.5초 뒤 사라짐, 착지는 약 6초. 조절값은 `Prefabs/Animals/Crow`.
- 모델 `Art/Animals/Crow/`(앉음 964·비행 1164 tris, 재질 1개), 소스 `ArtSource/Crow/build_crow.py`. 마을 집 지붕은 충돌체가 없고 숨겨지므로 새를 두지 않음.
- 날갯짓 소리 `Audio/Animals/CrowTakeOff_01~03`(OpenGameArt large-wings-flap, CC0): `SfxCategory.Ambience`, 크기 0.5, `distanceScale` 0.6 = 3~18m.
  원본이 휘두르는 소리라 새처럼 들리는 점수는 낮음 — 진짜 녹음을 구하면 `Crow` 프리팹의 `Take Off Sounds`만 교체.
