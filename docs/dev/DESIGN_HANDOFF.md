# Mika Engine 디자인 병합 인계

> 디자인 브랜치 당시의 인계 기록입니다. 아래 브랜치와 작업 폴더는 당시 기준입니다. 현재 작업은 [협업 안내](COLLAB.md)와 실제 Git 상태를 확인합니다.

디자인 브랜치 `codex/design`의 최종 커밋은 `959c693`입니다. 첫 시안의 3열 작업 공간과 아이콘 시스템이 이 브랜치에 있습니다. 최종 병합과 통합 검증은 Claude가 진행합니다.

## 작업 위치와 병합

| 작업 공간 | 경로 | 브랜치 |
|---|---|---|
| 원본 | `C:\Users\snowm\Desktop\Mika Engine` | `feature/full-mika-blocks` |
| 기술 작업 및 병합 | `C:\Users\snowm\Desktop\Mika Engine\.claude\worktrees\tech` | `claude/tech` |
| 디자인 | `C:\Users\snowm\Desktop\Mika Engine Design` | `codex/design` |

Claude의 기술 worktree에서 브랜치와 작업 상태를 확인합니다. 미커밋 작업이 있다면 보존할 변경을 커밋한 다음 병합합니다.

```powershell
Set-Location -LiteralPath 'C:\Users\snowm\Desktop\Mika Engine\.claude\worktrees\tech'
git branch --show-current
git status --short
git log -1 --oneline codex/design
```

현재 브랜치가 `claude/tech`이고 기술 변경이 정리됐으면 다음을 실행합니다.

```powershell
git merge --no-ff codex/design
mika --check src/main.mika
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -Test
git status --short --branch
```

인계 문서 작성 시 `claude/tech`는 `53d6203`이었습니다. 읽기 전용 병합 비교에서 양쪽 변경 파일은 아래 두 개였고 충돌 표시는 없었습니다. 실제 병합 후 두 파일의 동작을 확인합니다.

- `src/editor/workspace.mika`에서 Claude의 `store.sceneDir(app.p, app.scene())` 경로 계산과 디자인의 현재·직전 파일 탭 및 모드 전환을 함께 확인합니다.
- `src/editor/stageview.mika`에서 Claude의 최신 무대 동작과 디자인의 실행·정지·확대 버튼 및 새 레이아웃을 함께 확인합니다.

`tools\build.ps1`은 `docs/PROJECT_FORMAT.md`를 다시 생성하므로 빌드 후 문서 diff도 확인합니다. 사용자 확인 후 `main` 통합은 Claude가 진행합니다. 푸시는 사용자 요청 시 진행합니다.

## 구현 범위

| 영역 | 구현 | 주요 파일 |
|---|---|---|
| 레이아웃 | 왼쪽 도구 막대·계층·파일, 중앙 장면·게임과 편집기, 오른쪽 속성·AI | `editor.mika`, `topbar.mika`, `session.mika` |
| 파일 및 편집 모드 | 현재·직전 파일 탭, 코드·분할·블록 전환, 새 환경의 기본 코드 모드 | `workspace.mika`, `settings.mika`, `codeedit.mika` |
| 무대와 하단 | 실행·정지·확대, 장면 높이·속성 폭 조절, 접이식 콘솔, 상태 표시줄 | `stageview.mika`, `dockview.mika`, `chrome.mika` |
| 속성 및 AI | 변환·모양·물리 구역, AI 탭, 기존 편집기 AI에 연결된 Ask Mika | `inspector.mika`, `assistant.mika` |
| 아이콘 및 테마 | 24개 아이콘의 투명 PNG와 재생성 스크립트, MIKA 로고, 블록 가독성 개선 | `src/assets/icons/workspace.png`, `src/assets/icons/workspace.ps1`, `src/assets/workspace-logo.png`, `theme.mika`, `skin.mika`, `canvas.mika` |

보기 설정값은 기존대로 `0=블록`, `1=분할`, `2=코드`다. 파일 목록은 현재 장면의 오브젝트별 `.mika` 파일을 표시합니다. 자유 도킹과 여러 파일을 고정하는 기능은 이번 범위 밖입니다.

## 검증과 참고 자료

- 디자인 worktree에서 타입 검사와 편집기 빌드를 통과했습니다.
- 화면 시험 13개를 통과했습니다. 최종 경로 표시 조정 후 작업 공간, 블록·코드, 빌드 시험 3개를 다시 통과했습니다.
- `tests/ui_workspace.txt`는 최근 파일 전환, AI 탭, 패널 표시 전환, 1280×720에서의 편집 모드 전환을 검사합니다. 외부 AI 요청은 전송하지 않았습니다.
- 디자인 문서는 `codex/design:docs/design/README.md`, 시안은 `codex/design:docs/design/workspace.png`에 있습니다.
- 실제 실행 화면은 디자인 worktree의 `bin/merged-layout/ide_code.png`에서 확인할 수 있습니다.
