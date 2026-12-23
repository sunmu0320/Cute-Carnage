# 서쪽 마트 주차장 (아스팔트·인도·화단·마트 앞 소품)

상태: **Reported implemented** (캡처, 길 막힘, 경계석 넘기 물리 검사 완료 / Play 확인 전). 2026-12-22.

- **아스팔트 모양:** 컨셉 `Mart_Concept_v02`처럼 둥글게, 빈 아스팔트 약 25% 감소. 지형 `New Terrain 3.asset`의 알파맵(1칸 ≈ 1m)과 풀 디테일 1번을 다시 칠함.
- **경계석·인도:** `Filler/West/Roads/LotCurbs`, 메시 `Art/Props/StreetKit/LotCurbs.asset`. StreetKit 단면(높이 0.15, 인도 폭 2m)을 곡선 따라 뽑음. 북동·남서 끝은 폭이 0.2m로 줄어 경계석에 합쳐지고, 동쪽은 도로 인도와 이어짐. 모양 바꾸기: `StreetKit/Source~/lot_outline.py`(윤곽·폭·칠 값) → `lot_curbs.cs.txt`(에디터에서 실행, 경로 수정 필요).
- 플레이어 캡슐(반지름 0.46, `MovePosition`)은 0.15m 턱을 넘음 — 임시 물리 공간에서 9곳 확인.
- **화단:** `Filler/West/Islands/{NE,NW,SE,SW}`, 채집 가능한 나무 5그루. 바깥 덤불 `Verge`, 틈새 잡초 `Weeds`, 얼룩 `Stains/Lot`.
- **마트 앞 소품:** `Prefabs/Props/MartFront/` 8개(안전봉 3, 얼음 냉장고 2, 카트 2, 카트 보관대). 메뉴 `Tools/West Mart/Build MartFront Prefabs`. 배치 `Filler/West/Props/MartFront`(가로등 8개 포함, 불빛 없음). 출입문 앞은 비워 둠.
