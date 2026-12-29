# 서쪽 마트 뒷마당

상태: **Reported implemented** (캡처·겹침·길 막힘 검사 완료, Play 확인 전).

- `Prefabs/Props/MartYard/` 12개. 메뉴 `Tools/West Mart/Build MartYard Prefabs`(재실행하면 덮어씀 — 내부 ID가 바뀌므로 안 바뀐 프리팹은 git으로 되돌릴 것). -Z가 카메라.
- 왼쪽 창고 `YardWarehouse_Dock`: 1.2m 받침, 3.4m 문 2개, 하차장 `YardDock_West`(비탈길 서쪽 — 동쪽이면 숨은 마당 길목이 막힘). 창고 안은 못 들어감(사용자 결정, 나중에 열 수 있음).
- 오른쪽 창고 `YardWarehouse_Damaged`는 땅 높이. 숨은 마당 컨테이너는 닫힌 것만(열면 입구 막힘).
- 하차장 위 파밍: ToolPile1, BeanCan, TunaCan (`Zone_West_MallStore/Resources`).
- 예전 자동차 상자 10개 = `Outside/Cars/Old_Boxes`(비활성). 폐차 7대는 `Props/BrokenCars`, 컨테이너 3개는 `Outside/Cars`.
- 마트 바닥은 `Floor` + `Floor_Storage`(건물 밖으로 튀어나온 부분 제거). 텐트, 울타리는 `WestRoad` 프리팹으로 교체(`Map_Fill_Plan.md`).
- 급수탑 = `CC_prop_WaterTower`(사용자 Tripo 모델, AI 파이프라인 `clean.py`로 높이 10.8m, 5,000 tris + LOD 2단계). 충돌은 전체 상자 하나 — 다리 사이로 못 지나감.
