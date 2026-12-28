# Claude와 Codex의 협업 규칙

| | Codex | Claude |
|---|---|---|
| 맡은 일 | 디자인 기획과 디자인 | 기술 기획과 구현, 최종 병합 |
| 브랜치 | `codex/design` | `claude/tech` |
| 폴더 | 따로 둔 작업 폴더 | `.claude/worktrees/tech` |

아래 시작 커밋과 작업 경로는 초기 디자인 분리 당시의 기록입니다. 새 작업 전에는 실제 브랜치와 작업 폴더를 확인합니다.

두 브랜치 모두 `fe624a9`(`feature/full-mika-blocks`)에서 시작했습니다. 편집기 파일을 나눈 뒤이므로, Codex는 코드를 고치기 전에 `claude/tech`를 `codex/design`에 합칩니다.

## 파일 나누기
- Codex: `src/editor/theme.mika`(색), `skin.mika`(블록 모양), `src/assets`, `ui.mika`의 부품 모양, `docs/design`
- Claude: `src/core`, `src/MikaEngine.mika`, `tools`, `tests`, `tools\build.ps1`, 편집기의 동작
- 함께 쓰는 파일: 화면 파일(`topbar`, `hierarchy`, `stageview`, `inspector`, `workspace`, `dockview`, 창과 메뉴), `editor.mika`의 배치, `canvas.mika`, `ui.mika`. Codex는 그리는 부분(색, 간격, 크기, 배치)만, Claude는 동작만 고칩니다. 함수를 옮기거나 이름을 바꾸는 일은 Claude만 합니다.
- 새 색이 필요하면 `theme.mika`에 이름을 더해서 씁니다.

## 주고받기
- 새 동작이 필요한 디자인은 `docs/design`에 화면, 상태, 크기, 색을 적어 커밋합니다. Claude가 읽고 구현합니다.
- 같은 폴더에서 두 AI가 브랜치를 바꾸지 않습니다. 상대 브랜치에는 커밋하지 않습니다.
- 커밋은 작게, 한 가지씩 합니다.

## 병합
1. 각자 `mika --check src/main.mika`와 관련 화면 시험을 통과시킵니다.
2. Claude가 `codex/design`을 `claude/tech`에 합치고 `tools\build.ps1 -Test`를 돌립니다.
3. 사용자가 확인하면 `main`에 합칩니다. 푸시는 사용자가 말할 때만 합니다.
