# 프로젝트 개요 (분석일: 2026-12-23)

## 한 줄 요약
블록과 Mika 코드를 함께 편집하고 바로 실행하는 Windows용 2D 게임 엔진. 편집기와 게임 모두 Mika로 만든다.

## 구성요소
| 구성요소 | 경로 | 역할 | 기술 | 실행·빌드 |
|---|---|---|---|---|
| 편집기 | `src/main.mika`, `src/editor` | 계층, 무대, 속성, 블록, 코드, 콘솔 화면 | Mika, OpenGL | `build.ps1` -> `Mika Engine.exe` |
| 핵심 | `src/core` | 그리기, 블록 목록, 블록과 코드 변환, 저장, 즉시 실행, 물리 | Mika | 편집기와 게임에 포함 |
| 게임 모듈 | `src/MikaEngine.mika` | 게임이 `import MikaEngine`으로 쓰는 공개 API | Mika | 게임 빌드에 포함 |
| CLI | `tools/cli` | 터미널에서 AI와 게임 만들기 | C#/.NET 10 | `mikaengine.exe` |
| 시험 도구 | `tools/tester`, `tests` | 숨은 데스크톱에서 화면 시험 | C#/.NET 10 | `build.ps1 -Test` |

## 주요 기능과 위치
- 화면 배치와 창 대부분: `src/editor/editor.mika` (약 4,300줄, 함수 171개)
- 블록 필드와 끌기: `src/editor/canvas.mika`, 블록 겉모양: `src/editor/skin.mika`
- 색: `src/editor/ui.mika`의 `Theme`. 이 밖에 직접 적힌 색이 `canvas` 51곳, `editor` 36곳에 있다
- 단추, 글 칸, 스크롤: `src/editor/ui.mika`. 단축키: `keymap.mika`, `settings.mika`
- 블록 명세: `src/core/blocks.mika`. 변환: `code.mika`, `expr.mika`. 저장: `store.mika`
- 즉시 실행: `src/core/runtime.mika`. 물리와 배우: `src/core/world.mika`

## 연결
블록 <-> `code.mika` <-> 오브젝트별 `.mika` 파일 -> 즉시 실행(`runtime`) 또는 컴파일(`MikaEngine`) -> 같은 `world.mika`

## 데이터와 설정
게임은 `projects/<게임>`(커밋 안 함), 형식은 `docs/PROJECT_FORMAT.md`, 편집기 설정은 `settings.json`(커밋 안 함).

## 시험
빠른 검사는 `mika --check src/main.mika`, 화면 시험은 `bin/tester/mikatest.exe --cli <이름>`, 전체는 `build.ps1 -Test`.

## 한계와 위험
- 소리는 정해진 효과음뿐이고 wav/mp3를 재생하지 못한다.
- `editor.mika`에 겉모양과 동작이 섞여 있어, 디자인과 기술 작업이 가장 부딪히기 쉬운 파일이다.
