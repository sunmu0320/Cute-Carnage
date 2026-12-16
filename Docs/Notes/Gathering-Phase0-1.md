# 철수 채집 시스템 개발 기록 · Phase 0–1

2026-12-14 · Unity 6000.3.11f1

## 기존 동작과 복구 기준

- 공통 PlayerRoot는 ChulsooAvatar와 PlayerLocomotion을 사용한다. Root Motion은 꺼져 있다.
- Base Layer의 Locomotion에서 IsGathering과 GatherType으로 분기한다. 1은 GatherPickup(1배속), 2는 GatherLogging(1.5배속)이며 작업 종료 시 Locomotion으로 돌아간다. 건설과 수리도 2를 사용한다. UpperBodyShoot의 Empty, Draw, Recoil은 별도 레이어다.
- 기존 PlayerInteractor는 목재 3회(이벤트 누락 시 2.5초 대체), 고철 5회(0.6초), 음식 2회(0.5초)로 동작한다. Gym의 자원 15개는 목재 6개, 고철 7개, 음식 2개이며 ID 15개가 서로 다르다.
- SaveSystem 버전 1은 Day 시작 시점의 단일 체크포인트를 JSON으로 저장한다. 고갈된 자원의 ID와 재생성 날짜는 저장하지만 부분 채집 체력은 아직 저장하지 않는다. 이번 단계에서 세이브 파일은 변경하지 않았다.
- 로컬 복구본은 EditorBackups/Gathering-Phase0-20261214/baseline.zip이다. manifest.csv는 변경 전 328개 파일의 경로와 SHA-256을 기록한다. 기존 미커밋 변경을 포함한 관련 파일의 스냅샷이며 프로젝트 전체 백업은 아니다.
- 복구 시 ZIP을 별도 폴더에 풀고 manifest와 대조한 뒤 필요한 파일과 대응하는 .meta만 원래 상대 경로에 복원한다. Phase 1 추가분은 Assets/Data/Gathering 및 Assets/Scripts/Gathering과 해당 폴더의 .meta이다. 이전 파일 복원만으로 신규 파일이 사라지지 않는다.

## Inspector에서 관리하는 데이터

Assets/Data/Gathering/Actions의 각 에셋에서 Required Tool을 따라 Tools의 도구 설정을 확인한다. 새 에셋은 Create → Cute Carnage → Gathering에서 생성한다. 도구 ID는 향후 저장 키에 사용하므로 표시 이름과 분리한다.

| 동작 | 도구 | 클립 및 시점 | 준비 상태 |
|---|---|---|---|
| GatherWood | axe | Gather_Wood_Chop, 0.5초 이벤트 | AxeSocket 기준 위치·회전 0, 크기 (1.21, 1.18, 1) |
| GatherScrap | pickaxe | PickUp 임시, 0.6초 간격 | 모델 빈 참조 허용 |
| GatherFood | tongs | PickUp 임시, 0.5초 간격 | 집게 FBX 연결, 손 위치 및 크기는 추후 보정 |

세 도구 모두 작업량 2, 작업 속도 1.0으로 초기화했다. 속도 계수는 채집에만 한 번 적용한다. Timed Hit Interval이 0이면 애니메이션 이벤트를 사용하고 양수이면 임시 타이머만 사용한다. 기본 타격음 배열은 기존 프리팹과 같이 비어 있고 완료음은 각각 3개, 1개, 1개다. 아이콘은 미지정이다.

ResourceType은 Wood, Food, Scrap 순서이고 새 GatherActionType은 None, Wood, Scrap, Food 순서다. 형변환 대신 GatherActionData.ActionType을 사용한다. 이 ID는 기존 Animator 파라미터에 아직 전달하지 않는다. 플레이어와의 연결, 도구 충돌 제거 및 보이기 전환은 후속 단계에서 진행한다.

## 검증

- Gym 플레이 모드에서 기존 채집 코루틴을 직접 호출했다. 변경 전후 Tree3, Barrel2, TunaCan은 각각 자원 1개를 지급하고 비활성화됐다. E키 입력과 Day 전투는 이 테스트 범위에 포함되지 않는다.
- Gym 시작점의 Barrel2 인근에서 FindNearestInteractable을 50회 예열 후 1,000회 호출했다. 에디터 메인 스레드 기준 변경 전 3.797ms, 변경 후 3.842ms, 측정 구간의 관리 힙 할당은 모두 0B였다. 각각 단일 표본이므로 전체 프레임 성능 판단에는 별도의 Profiler 측정이 필요하다.
- 세 동작을 다시 임포트하고 연결, 기본값, 작업량 +2 및 속도 +25% 적용 결과(4, 1.25), 음수 보너스의 하한과 원본 불변을 확인했다.
- Phase 2에서 ResourceNode의 최대 체력을 목재 6, 고철 10, 음식 4로 설정한다. 이번 단계는 플레이 중 기존 채집 처리와 별도로 데이터만 정의한다.
