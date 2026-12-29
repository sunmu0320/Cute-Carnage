# 마을 흙길과 잔디

상태: **Reported implemented (2026-12-28)** — 마을 전체 적용, 캡처 확인, 플레이 확인 전. 꽃·덤불 심기는 다음 단계(Planned, `Map_Foliage.md`).

## 흙길
- 규칙: 모든 현관(68)에서 도로/광장까지 실제 걷는 경로. 1집 1.95m / 2집 2.6m / 3집 이상 골목 3.5m (처음 1.25/1.75/2.6은 얇다는 피드백), 현관 앞 닳은 흙(약 1/3은 넓은 앞마당). 안 이어진 흙은 풀로.
- 손으로 그린 곳(`build_paths.py`): 집 5채 골목, 밭 사이 십자길, 서쪽 끝 집(-155,-59) 앞길.
- 교회 앞(`LOT`) = 버려진 공터: 테두리 없이 mask B(불투명도)로 흙이 서서히 옅어짐 + 마른 색 작은 풀(detail 7, `CC_GrassClump_Dry`). 테두리 있는 덩어리 + 진한 초록 큰 풀은 늪·정글 같다는 피드백으로 폐기.
- 씬: `Zone_South_RuinedVillage/DirtPaths` = `Path`(높이 0.015 판) + `Pebbles`(잔돌 230개를 메시 하나로). 콜라이더 없음. 메시는 `Art/Nature/Paths/VillagePaths.asset`.
- **`Path`를 옮겨도 길은 안 움직임** (모양이 월드 좌표 mask라 잘려 보이기만 함).
- `DirtPath.shader` + `M_DirtPath`(가장자리 거칠기, 마른 풀 폭, 가운데 색). `T_PathMask`: R=가장자리까지 거리(±2m), G=닳은 정도, B=불투명도. 평평한 땅 전용.
- 연석: 길이 닿는 곳만 `VillageCurbs.asset` 꼭짓점을 낮춤.
- 돌 색: `M_PathPebble`(회색). 마을 안 `DecorRocks` 흰 돌 86개도 이 재질로 교체.

## 잔디
- 카메라가 74.5° 내려다봐서 높이만 바꾸면 안 보임 → 색도 같이 바꿈. `CC_GrassClump` 셰이더는 지형 Healthy/Dry Color를 쓰지 않으니 색은 재질에서.
- 길가 짧은 풀(detail 5), 보통(4, `Mat_GrassClump_Village`), 키 큰 풀 무리(6, `CC_GrassClump_Tall`): 벽·울타리 옆과 빈터. 현관 2.6m, 자원 2.2m 안에는 없음.
- **색은 두 가지(사용자 확정):** 초록 `Mat_GrassClump_Village`(바탕) + 마른 풀 `Mat_GrassClump_Tall`=`Mat_GrassClump_Dry`(키 큰 풀, 잡초 일부, 공터). 새 풀도 이 둘 중 하나로. 맵 공용 진초록(detail 1)은 마을 안에서 4번으로 바꾸고 경계 12m만 섞음: `two_colors.cs.txt`(`apply_terrain` 뒤 다시).
- **맵 전체로 확장 (2026-12-28):** 마을 밖 풀 `Mat_GrassClump` 색 = `Mat_GrassClump_Village`, 바닥 `TL_GroundGreen` 그림 = 마을 `Grass.png`. 한쪽 색을 바꾸면 둘 다 바꿀 것.
- 짧은 풀(detail 5)을 잔디 땅 전체에 촘촘히(2026-12-28). 빈 칸이 19%였고, 있어도 폭 0.35~0.55m는 맨땅처럼 보였음 → 폭 0.5~0.8m, 높이 0.2~0.4. 빈 칸만 채우는 건 효과 없었음. 흙길로 갈수록 성글게, 열 군데 중 하나는 일부러 성글게(관리된 잔디밭처럼 보이지 않게). `build_short_grass.py` → `short_grass.cs.txt`; `apply_terrain`을 다시 돌리면 이것도 다시. 비용 약 +0.1~0.5ms(에디터, 흔들림 큼).
- 흙길은 지형 위에 깐 판이라 그 밑 지형은 잔디로 칠해져 있음 → 풀을 뿌릴 땐 `T_PathMask`로 길을 빼야 함.
- 지형 에셋을 강제 reimport하면 땅이 검게 보일 수 있음(데이터는 정상) → Terrain의 terrainData를 다시 연결하면 돌아옴.
- 렌더 시간(에디터, 1920x1080, 길+키 큰 풀 켬/끔): 기본 화면 +0.1ms, 최대 줌아웃 +0.5~0.9ms.

## 잡초 (마을 전체, 2026-12-28)
- 씬 `Zone_South_RuinedVillage/Weeds`: `Cracks`(추가한 균열 90개) + `Tufts`(`WeedField` 컴포넌트).
- `WeedField.cs`가 위치 파일 `Art/Nature/Paths/VillageWeeds.bytes`(12,312포기: x, z, 폭, 높이, 회전, 마른풀 0/1 float)를 읽어 켜질 때 한 번만 24m 칸 메시를 만든다. 만든 메시는 저장하지 않음 — 저장하면 약 170MB(샘플만 22MB였음).
- 포기 메시 `WeedTuft.asset`은 Read/Write가 켜진 복사본. 원본 FBX는 꺼져 있어 Play/빌드에서 합칠 수 없음.
- 규칙: 뿌리내릴 자리에만. 아스팔트 = 균열 선 위 + 연석 틈, 흙길 = 가장자리 + 가운데 줄. 현관 2.1m·자원 1.3m 안, 교회 공터, 분수 18.5m 안은 비움. 도로 위에 떠 있던 지형 풀은 지움.
- 양: 광장 근처 0.35배 → 외곽 1.35배. 포기 폭 0.35~0.95m (0.5m 이하만 쓰면 기본 카메라에서 안 보임).
- 성능(에디터 1920×1080, 밤 좀비 없음): 끄고 켠 차이 약 0~1ms, 측정 오차 수준. 켜질 때 생성 약 0.1초.
- 다시 만들기: `build_weeds.py <VillageWeeds.bytes> <작업 폴더>` → `apply_weeds.cs.txt`. `apply_terrain`을 다시 돌리면 도로 위 풀이 되살아나므로 그 뒤 이것도 다시.

## 다시 만들기 (`ArtSource/VillagePaths/`, git 제외라 로컬에만)
- `build_paths.py`(길 모양) → `apply_terrain.cs.txt`, `apply_scene.cs.txt`(Unity 적용). 백업 지형에서 다시 칠하므로 여러 번 돌려도 같지만, 연석 위치 데이터는 낮추기 전 원본에서 뽑아야 함(낮춘 연석으로 뽑으면 길 끝이 휨). **그 뒤 마을에 손칠한 내용은 덮어씀**.
- 원본 백업: `ArtSource/Backups/`의 `New Terrain 3.before_paths…`, `VillageCurbs.before_paths…`.
- `SouthVillageGroundDresser` 메뉴 7은 쓰지 말 것: 옛 얼룩 흙으로 덮고, 집 경로도 바뀌어 집을 못 찾음.

## 기지 바닥 (2026-12-28, Reported implemented, 플레이 확인 전)
- 씬 `Zone_HomeBase/GroundWear`: 바퀴 자국·닳은 길·발자국(안쪽 신발, 펜스 밖 좀비 맨발)·재·기름·톱밥·흙 얼룩을 메시 하나로(4,160 tris, 콜라이더 없음). 에셋 `Art/Props/BaseGround/`.
- 핏자국 밑에 그려야 해서 `M_BaseGround`는 `_QueueOffset -10`(2990). `renderQueue`만 바꾸면 URP가 3000으로 되돌림.
- 길은 펜스 슬롯 사이 틈(동 z=29.7, 북 x=-2.7, 서 z=29, 남 x=0.4)을 지나고 타워 슬롯을 피함. 슬롯을 옮기면 `hubs`도 수정.
- 지형: 칼로 자른 듯한 자갈 부채꼴과 잔디 경계를 흐트러뜨림(반경 36m). 풀도 경계에 맞춤.
- 다시 만들기 `ArtSource/BaseGround/`(로컬만): `build_base_ground.py` → `apply_scene.cs.txt`, `apply_terrain.cs.txt`(원본 `.bin`에서 다시 칠해 그 범위의 손칠은 덮어씀). 지형 백업 `ArtSource/Backups/New Terrain 3.before_base_ground.asset`.
