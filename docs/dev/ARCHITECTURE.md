# Mika Engine 구조

## 한 줄 요약
블록과 Mika 코드를 함께 편집하고 바로 실행하는 Windows용 2D, 3D 게임 엔진. 편집기와 게임 모두 Mika로 만듭니다.

## 구성요소
| 구성요소 | 경로 | 역할 | 기술 | 실행·빌드 |
|---|---|---|---|---|
| 편집기 | `src/main.mika`, `src/editor` | 계층, 무대, 속성, 블록, 코드, 콘솔 화면 | Mika, OpenGL | `tools\build.ps1` -> `Mika Engine.exe` |
| 핵심 | `src/core` | 그리기, 블록 목록, 블록과 코드 변환, 저장, 즉시 실행, 물리 | Mika | 편집기와 게임에 포함 |
| 게임 모듈 | `src/MikaEngine.mika` | 게임이 `import MikaEngine`으로 쓰는 공개 API | Mika | 게임 빌드에 포함 |
| 3D 수학과 메시 | `src/MikaMath.mika` | 벡터, 회전, 행렬, 광선, 잡음, 직접 만드는 메시. `docs/3d/MESH_AND_MATH.md` | Mika | 엔진과 게임 빌드에 포함 |
| 3D 지형 | `src/MikaTerrain.mika` | 시드 지형, 조각과 세밀함, 심기, 길 찾기. `docs/3d/TERRAIN.md` | Mika | 엔진과 게임 빌드에 함께 들어감 |
| CLI | `tools/cli` | 터미널에서 AI와 게임 만들기 | C#/.NET 10 | `Mika Engine CLI.exe` |
| 시험 도구 | `tools/tester`, `tests` | 숨은 데스크톱에서 화면 시험 | C#/.NET 10 | `tools\build.ps1 -Test` |

## 주요 기능과 위치
- 편집기는 세 층이고, import는 아래에서 위로만 합니다(이 언어는 순환 import가 안 됩니다)
  1. `session.mika`의 `Session`: 상태와 어디서나 쓰는 작은 동작
  2. 화면과 기능 파일: `Session app`을 받는 함수들. `stageview.stage(app, ...)`처럼 파일 이름을 붙여 부릅니다
  3. `editor.mika`의 `Editor : Session`: 화면 배치와 한 프레임
- 화면: `chrome`(`src/assets/icons/workspace.ps1`로 생성하는 8열 3행 시트 `workspace.png`의 아이콘 단추, 탭, 파일 목록, 상태 줄), `tabs`(코드 영역의 파일 탭), `notes`(게임 폴더의 글 파일 열기와 저장), `topbar`, `hierarchy`, `stageview`, `inspector`, `workspace`(블록과 코드), `dockview`(콘솔, 문제 창), `termview`(터미널, AI 창)
- 창 배치: `layout.mika`(나눔과 탭의 구조, 크기 나누기, `data/layout.json` 저장), `docking.mika`(처음 배치의 크기, 탭 줄, 끌어 놓기, 경계), `floats.mika`(별도 창을 진짜 창으로 여닫기). 그리는 창은 `UI.turn`으로 바꾸고, 마우스는 한 번에 한 창(`UI.hand`)에만 있습니다. 새 창을 더하려면 `layout.names`와 처음 배치, `docking.cellOf`, `editor.mika`의 `body`에 적습니다
- 창과 메뉴: `popups`, `preferences`, `objectbox`, `sourcebox`, `funcbox`, `finder`, `widgets`(틀)
- 코드 편집기: `codeedit.mika`(글, 파일별 되돌리기, 자동 완성), 최근 프로젝트 목록: `recent.mika`
- 동작: `project`, `saving`, `sync`(코드와 블록 잇기), `player`(실행과 빌드), `objects`, `assets`, `transfer`, `args`, `zones`, `actions`(단축키), `idle`(쉬는 동안 덜 그리기)
- 터미널과 AI 탭: `tools/cli/Pane.cs`가 보이지 않는 콘솔에서 프로그램을 돌리고 화면(`Grid.cs`)을 줄 단위로 보냅니다. `src/editor/pane.mika`가 이 컴퓨터 안의 소켓(암호 확인)으로 받아 `termview`가 그립니다
- 바깥 AI용 설명서와 검사: `ai.mika`
- AI가 게임을 해 보기: 블록만 쓴 게임은 `outside.mika`의 `--run`, 컴파일하는 게임은 `MikaEngine.mika`의 `--probe`. 입력과 상태 찍기는 둘 다 `core/trial.mika`를 씁니다. `tools/cli/Engine.cs`의 `Probe`가 사본을 컴파일해 숨은 데스크톱에서 돌립니다
- 블록 필드와 끌기: `src/editor/canvas.mika`, 블록 겉모양: `src/editor/skin.mika`
- 색과 모서리의 둥글기: `src/editor/theme.mika`. 화면 파일에는 색을 직접 적지 않습니다. 블록 종류마다의 색만 `src/core/blocks.mika`의 `colors`에 있습니다
- 단추, 글 칸, 스크롤: `src/editor/ui.mika`. 단축키: `keymap.mika`, `settings.mika`
- git 메뉴는 `src/editor/gitbox.mika`, DB 화면은 `src/editor/dbview.mika`, 설정 항목은 `src/editor/settings.mika`에 있습니다.
- 실행 중 변수 패널은 `src/editor/watchview.mika`에서 그립니다. 통신과 DB의 실행 상태는 `src/core/online.mika`와 `src/core/tables.mika`가 관리합니다. 코드용 통신 모듈은 `src/MikaNet.mika`입니다.
- 블록 명세: `src/core/blocks.mika`. 변환: `code.mika`, `expr.mika`. 저장: `store.mika`
- 즉시 실행: `src/core/runtime.mika`. 물리와 배우: `src/core/world.mika`
- 3D: 프로젝트를 만들 때 정하고 `project.mika`의 `Settings3D`가 표시합니다(`Project.space`). `World.space`가 2D에서는 아무 일도 안 하는 `Space`, 3D에서는 `src/core/space.mika`의 `Space3D`(물리, 카메라, 그리기)다. 상자 충돌과 투영 계산은 `solid.mika`, 고르기와 손잡이는 `src/editor/stage3d.mika`. 블록은 `Spec.only`(2 또는 3)로 목록에 나올 프로젝트를 정합니다
- 장면의 카메라: 값의 표와 저장은 `src/core/camera.mika`. 항목을 더할 때는 `traits`에 한 줄 적고 `World.stand`와 `Space3D.stand`에서 씁니다. 속성 창과 `_scene.mika` 저장은 표를 보고 저절로 따라옵니다
- 편집 화면이 보는 자리는 게임 카메라와 별개입니다. 상태는 `src/editor/scenecam.mika`, 끌기와 휠과 날기는 `navigate.mika`, 게임 카메라의 영역과 손잡이와 미리 보기는 `gamecam.mika`
- 3D 모델의 작은 그림: `src/editor/thumbs.mika`가 화면 밖에서 한 번 그려 둡니다
- 3D에서도 `fixed` 오브젝트는 2D처럼 화면에 그리고 `stageview.mika`가 편집합니다

## 연결
블록 <-> `code.mika` <-> 오브젝트별 `.mika` 파일 -> 즉시 실행(`runtime`) 또는 컴파일(`MikaEngine`) -> 같은 `world.mika`

## 데이터와 설정
게임은 사용자가 고른 폴더(예전 게임은 `projects/<게임>`, 커밋 안 함)에 있고 최근 목록은 `data/projects.txt`, 저장한 창 배치는 `data/layouts`, 형식은 `docs/PROJECT_FORMAT.md`, 편집기 설정은 `data/settings.json`, 창 배치는 `data/layout.json`(둘 다 커밋 안 함). 배치 파일을 지우면 처음 배치로 열립니다.

## 시험
빠른 검사는 `mika --check src/main.mika`, 화면 시험은 `bin/tester/mikatest.exe --cli <이름>`, 전체는 `tools\build.ps1 -Test`.

## 한계와 위험
- 소리 파일(wav, mp3)은 `src/mikasound.mika`로 만든 `mikasound.exe`가 틉니다. 게임이 처음 소리 파일을 쓸 때 켜고 내부 포트로 시킵니다. AI가 만드는 소리는 `tools/cli/Synth.cs`가 설계도를 wav로 바꿉니다.
- 3D 게임은 기본 상자 몸과 선택형 캡슐 몸을 지원합니다. 정적 메시 충돌은 [메시와 수학](../3d/MESH_AND_MATH.md)을 참고합니다. 뼈대 클립과 그림자 맵은 [애니메이션](../3d/ANIMATION.md)과 [빛과 그림자](../3d/LIGHT.md)에 설명되어 있습니다.
- 간격과 크기는 아직 화면 파일마다 숫자로 적혀 있습니다.
- 화면 파일은 그리면서 입력도 처리하므로, 배치를 바꾸면 누르는 자리도 함께 옮겨야 합니다.
