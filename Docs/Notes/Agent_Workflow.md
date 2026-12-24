# Agent Workflow (Claude lead + sub-agents + Codex)

상태: 1~3 **적용됨** (2026-12-21, `d9dfdf6`). 4~7 Proposed.
주의: `*.asset`에 `text`를 강제하지 말 것 — Terrain/Lighting `.asset`은 바이너리라 깨진다. `text=auto` 감지에 맡김.

## 현재 (2026-12-21 확인)
- `.gitattributes` = `* text=auto` 뿐. `core.autocrlf=true`. LFS 설치됨, 추적 없음.
- UnityYAMLMerge: `C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data/Tools/UnityYAMLMerge.exe` 있음, 드라이버 미설정.
- Codex 플러그인 ready (ChatGPT 로그인). 리뷰 게이트 off.

## 제안
1. `.gitattributes`
   ```
   * text=auto eol=lf
   *.unity  merge=unityyamlmerge
   *.prefab merge=unityyamlmerge
   *.asset  merge=unityyamlmerge
   *.fbx binary
   *.png binary
   *.wav binary
   ```
2. git config (local, 모든 worktree 공유)
   ```
   git config core.autocrlf false
   git config merge.unityyamlmerge.name "Unity SmartMerge"
   git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
   git config merge.unityyamlmerge.recursive binary
   ```
3. 깨끗한 트리에서 `git add --renormalize .` → 확인 → 단독 커밋. 그 다음에 에이전트 시작.
4. LFS: 보류. 레포가 실제로 무거워지면 큰 바이너리만 선택 적용, 히스토리 마이그레이션 X.
5. 리뷰 게이트: Codex는 켜기 권장. Claude 의견: 게이트는 매 턴 종료마다 리뷰 → Codex 사용량 큼. 평소 off, 에이전트 결과 통합 diff에만 `/codex:review` 수동.
6. **최대 위험 = `Day.unity` 동시 수정.** 씬 작성자는 한 번에 하나: `world-dresser`가 돌 때 lead는 씬을 안 건드림. 다른 에이전트는 프리팹/스크립트/SO만.

## 에이전트 (`.claude/agents/`, 2026-12-21 생성, 미사용)
| 이름 | 모델 | 역할 | 쓰기 범위 |
|---|---|---|---|
| `world-dresser` | opus | 지형 텍스처·데칼·배치 | `Day.unity`, `Assets/Scripts/World/`, `Assets/Editor/World/` |
| `asset-maker` | haiku→**Codex** | Codex에 전달만 (Blender 5.2 CLI + AI 파이프라인 프롭) | `Assets/Art/Props/`, `Assets/Prefabs/Props/` |
| `world-research` | sonnet | 기법 조사 노트 (≤3KB) | `Docs/Research/` |
| `scout` | haiku | 읽기 전용 탐색 | 없음 |

Blender MCP 미설치 → Codex가 Blender CLI(`--background --python`) 사용. 에셋은 Codex 담당(타워 T1~T4 비주얼도 Codex 작업). 순서: ①미리보기 이미지 1장(승인 대기) → ②정투영 뷰 → ③모델: 각진 물건(선반·냉장고·상자)은 Codex가 Blender 스크립트로 직접 제작(마트 방식), 사람·좀비·곡면은 사용자가 Tripo 웹 → ai-3d-pipeline 정리 → ④프리팹. 스타일 기준: `Docs/StyleRefs/README.md`(로우폴리, 이미지 7장).

**에셋 자동 검수 (2026-12-21 사용자 결정)** — 단계(미리보기·뷰·모델)마다 사용자 승인 대신:
1. lead(Claude)가 결과 이미지/캡처를 보고 100점 채점: 요청 형태 30 · 스타일(StyleRefs) 30 · 위 ~65° 가독성 20 · 기술(크기·tris·피벗) 20.
2. Codex가 같은 기준으로 따로 채점 (`codex-companion.mjs task`, `--write` 없이, 이미지 경로 전달).
3. 둘 다 ≥80 → 자동 승인, 다음 단계. 미달 → 두 채점 이유 합쳐 수정 요청. 단계당 재시도 2회, 그래도 미달이면 사용자에게 질문.
4. 점수·이유는 에셋 `Reference~/Review.md`에 한 줄씩 기록, 이미지는 버전별 보존.
5. **최종 승인은 사용자** — 프리팹 캡처 + Review.md 요약을 보여 줌. 승인 전엔 커밋 안 함. Codex 스킬: `cute-carnage-visual-director`, `preview-to-model-views` (`~/.codex/skills/`). 사용량은 ChatGPT 플랜에서 차감. 좀비/타워 에이전트는 나중에.
7. SmartMerge는 보조 수단. 병합된 씬/프리팹은 Unity에서 Missing 참조·오버라이드 확인.
- 주의: `AssetDatabase.CopyAsset`과 `EditorSceneManager.SaveScene`은 저장 안 된 다른 에셋까지 디스크에 저장한다(2026-12-23 확인). 사용자가 에디터에서 값을 바꾸는 중이면 `SaveAssetIfDirty`만 쓸 것.
