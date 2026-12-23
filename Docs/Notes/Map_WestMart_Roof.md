# 서쪽 마트 지붕 표면

기본 구조(타일·숨기기)는 `Map_WestMart.md`의 "마트 지붕". 이 문서는 2026-12-22 표면 변경만. — Reported implemented(캡처 확인, 플레이 확인 전)

- 2m 격자 → 폭 4m 긴 판(이음매는 남북 방향만). 사용자: 작은 격자·반복 얼룩은 보기 싫음.
- `M_MartRoof` = `T_MartRoof_BaseColor` + `T_MartRoof_Normal`. **지붕 타일을 90° 돌리면 줄이 어긋남** → 창고의 돌린 `Roof_4x2` 6개는 `Roof_2x2` 12개로 교체.
- 때 = 반복 없는 noise 한 장 `T_MartRoof_Grime`(x -194..-132 × z 14..60, 구멍·채광창은 뚫림). `Roof_Main/RoofGrime_Main`, `Roof_Storage/RoofGrime_Storage`(y 3.73, 그림자 끔 → 지붕과 함께 숨음).
- 채광창·구멍을 옮기면 `Art/Buildings/Mart/Source~/make_roof_textures.py`의 `SKYLIGHTS`/`HOLE`을 고치고 다시 실행.
