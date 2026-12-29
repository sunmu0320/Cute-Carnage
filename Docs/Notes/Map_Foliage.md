# 덤불·꽃

상태: **Reported implemented (2026-12-28)** — 모양은 사용자 확정, 마트 + 마을 전체 배치, 캡처 확인, 플레이 확인 전.

- 에셋 `Art/Nature/Foliage/`: `Bush_Leaf`(기본, 많이), `Bush_HydrangeaPink/Blue`(집 앞 포인트만), `Flower_Daisy/Poppy/Lavender`.
- 접힌 3D 잎(안쪽 어둡게, 끝은 노란 연두) + 굵은 줄기 + 땅에 붙은 밑동 잎. 풀과 색이 같으면 묻히고, 줄기가 얇으면 꽃이 떠 보임(사용자 피드백).
- 가까이: 불투명 `Mat_FoliagePalette`(256×64 팔레트), 232~743 tris. 카메라 약 26m부터(크기 1 기준): 이미지 한 장 `Mat_FoliageFar`/`T_FoliageFar`, 24 tris. 콜라이더 없음, 그림자는 가까운 덤불만.
- 생성: `ArtSource/Foliage/build_foliage_v2.py`(Blender, git 제외 폴더라 로컬에만 있음).
- 배치: 마트 `West/Verge`·`West/Islands` 덤불 46개(잎 33, 수국 13), 꽃 101개. 옛 rpgpp 덤불·꽃은 맵에서 모두 교체.
- **돌 위(분수대 등)에는 덤불·꽃을 심지 않음(사용자).** 틈새에 작은 꽃만: `Fountain/PlazaProps/CrackFlowers` 6개, 틈새 풀 66 → 22.
- 피할 색: 주황 꽃(자원 상자와 헷갈림).

## 마을 배치와 색 (2026-12-28)
- 씬 `Zone_South_RuinedVillage/Plants`: 덤불 271, 수국 15(9집 문 옆만), 꽃 867(한 무리에 한 종류). `ArtSource/Foliage/plant_village.cs.txt`(로컬)로 다시 심으면 손으로 옮긴 건 사라짐.
- 자리: 덤불 = 울타리·벽 옆 뭉치. 꽃 = 덤불 옆, 흙길 가장자리, 빈터 조금. 교회 공터는 가장자리에 드문드문. 도로·흙길·분수 23m 안·자원 2m 안·문 앞은 비움.
- 크기 0.65~1.0에 드문드문 심으면 기본 카메라에서 안 보였음 → 덤불 1.1~1.5, 꽃 0.85~1.25, 무리당 5~10.
- 꽃 색은 쨍하지 않게(사용자): `mute_colors.py`가 `bright/` 원본에서 두 텍스처를 낮춤. `build_foliage_v2.py`를 다시 돌리면 이것도 다시. 마트 꽃도 같은 텍스처라 함께 바뀜.
- 렌더 시간: 켬/끔 차이가 측정 흔들림보다 작음(에디터, 밤 좀비 없음).

## Planned: 원거리 최적화 (사용자: 데모 완성 뒤)
- 줌아웃 때 멀리 있는 잔디·건물의 삼각형과 텍스처 줄이기. 시작 전에 Profiler로 밤 좀비 상황부터 재서 실제로 무거운 것부터.
- 이미 있는 것: 덤불·꽃 LOD, 풀 거리 80m, 잡초 24m 칸 나눔. 잡초(76만 tris)는 LOD 없음.

마을 흙길은 `Map_Village_Paths.md`.
