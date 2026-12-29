# 덤불·꽃

상태: **Reported implemented (2026-12-28)** — 모양은 사용자 확정, 캡처 확인, 플레이 확인 전. **마을 전체 배치는 흙길 정리 뒤 (Planned).**

- 에셋 `Art/Nature/Foliage/`: `Bush_Leaf`(기본, 많이), `Bush_HydrangeaPink/Blue`(집 앞 포인트만), `Flower_Daisy/Poppy/Lavender`.
- 접힌 3D 잎(안쪽 어둡게, 끝은 노란 연두) + 굵은 줄기 + 땅에 붙은 밑동 잎. 풀과 색이 같으면 묻히고, 줄기가 얇으면 꽃이 떠 보임(사용자 피드백).
- 가까이: 불투명 `Mat_FoliagePalette`(256×64 팔레트), 232~743 tris. 카메라 약 26m부터(크기 1 기준): 이미지 한 장 `Mat_FoliageFar`/`T_FoliageFar`, 24 tris. 콜라이더 없음, 그림자는 가까운 덤불만.
- 생성: `ArtSource/Foliage/build_foliage_v2.py`(Blender, git 제외 폴더라 로컬에만 있음).
- 배치: 마트 `West/Verge`·`West/Islands` 덤불 46개(잎 33, 수국 13), 꽃 101개. 옛 rpgpp 덤불·꽃은 맵에서 모두 교체.
- **돌 위(분수대 등)에는 덤불·꽃을 심지 않음(사용자).** 틈새에 작은 꽃만: `Fountain/PlazaProps/CrackFlowers` 6개, 틈새 풀 66 → 22.
- 피할 색: 주황 꽃(자원 상자와 헷갈림).

마을 흙길은 `Map_Village_Paths.md`.
