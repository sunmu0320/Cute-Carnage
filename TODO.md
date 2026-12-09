# Cute Carnage TODO (2026-11-26)

## A. 바로 할 수 있는 것 (작고 독립적)
- [ ] 바닥 핏자국 — 구현은 됨, 플레이 확인 + 라이선스(상업 이용) 확인
- [ ] 구조물 부서질 때 화면 흔들림 더 세게 (`CameraFollow`, 부서질 때 trauma 별도 값)
- [ ] 다른 사운드 이펙트들 (`ZombieData.hitSound` 등 빈 칸, 건설/수리/업그레이드/UI 클릭 등) — `SfxPlayer.Play` 하나로

## B. 자원 연출 (한 묶음)
- [ ] 나무 채집: 나무 흔들림 → 밑동 남기고 윗부분 쓰러지는 모션
  - ⚠️ 소진/재생성(`ResourceNodeRegistry`, 저장, GameOver 재시도 복원)과 연결됨: 밑동 상태 복원, 재생성 시 원복 필요
  - ⚠️ 나무 메시가 통짜면 밑동/윗부분 분리 필요 (사용자 나무 에셋 확인)
- [ ] 자원 획득 팝오프 UI → 자원 HUD로 날아가며 사운드 (이벤트 기반, Update 폴링 금지)

## C. 구조물 콘텐츠 (설계 먼저)
- [ ] 타워 업그레이드들 (T2+ `TowerData`, `TowerUpgradeConfirmPanel`)
- [ ] 펜스 업그레이드들
- [ ] 부서진 구조물 모델링 뽑기 (AI 3D 파이프라인) — 업그레이드 티어가 정해진 뒤에 (티어마다 필요할 수 있음)

## D. 좀비
- [ ] 좀비 다양성 (Runner/Boss 등) — 종류/특징 먼저 정하기, 이후 `NightSchedule` 밸런스 재측정

## E. UI (큰 작업, 방향 먼저)
- [ ] 전체적인 UI 제작 (스타일 방향 결정 후)
- [ ] 메인 페이지 화면
- [ ] Defeated 화면 (`GameOverPanelUI`)

## F. 정리 (기존 backlog)
- [ ] 아직 플레이 확인 안 된 항목들(Esc 일시정지, 좀비 피격 반응, 웨이브 비명, 외곽 지형, 절벽 툴)
- [ ] `HUDController.ResolveMissingSources()` Update 폴링 제거
- [ ] `TowerSlot.EnsureCurrentTowerReference()` 죽은 코드 여부
- [ ] 커밋 안 한 변경 정리
- [ ] Fence UI Damaged/Destroyed 구분
- [ ] 보류: 뒷걸음 애니, 홈베이스 횃불, 절벽 돌 배치/NavMesh, 긴 도로 랜드마크
