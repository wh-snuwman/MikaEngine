# Mika Engine

블록과 Mika 코드를 오가며 만드는 2D 게임 엔진. 편집기, 실행기, 빌드한 게임이 모두 Mika로 작성되어 있다.

## 실행

`Mika Engine.exe`를 연다. 없으면 먼저 빌드한다(PATH에 `mika` 필요).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

키는 설정의 단축키에서 바꿀 수 있다. 기본값은 다음과 같다.

| 키 | 동작 |
|---|---|
| F5 / Shift+F5 | 첫 장면부터 / 지금 장면부터 실행. 실행 중이면 정지 |
| Ctrl+B | exe 빌드 |
| Ctrl+Z / Ctrl+Y | 되돌리기 / 다시 하기. 블록과 코드가 함께 쓴다 |
| Ctrl+S | 바로 저장(평소에는 자동 저장) |
| Ctrl+D, Delete | 고른 블록이나 오브젝트 복제, 삭제 |
| Ctrl/Shift+클릭 | 오브젝트 여럿 고르기 |
| Ctrl+G / Ctrl+Shift+G | 고른 오브젝트를 그룹으로 묶기 / 그룹에서 꺼내기 |
| Ctrl+끌기 | 블록 하나만 떼기. 그냥 끌면 아래에 붙은 블록도 함께 움직인다 |
| Tab | 코드 제안 넣기 |
| Shift+휠 | 옆으로 스크롤 |

## Mika Engine CLI

터미널에서 AI와 이야기하며 게임을 만든다. AI는 열려 있는 게임의 파일만 읽고 쓰며, 스스로 검사하고 모의 실행하고 화면을 본다. AI는 Claude(Claude Code), ChatGPT(Codex CLI), Gemini(Gemini CLI) 가운데 고른다. 설치된 공식 프로그램으로 연결하므로 로그인과 키는 그 프로그램의 것을 그대로 쓴다. Gemini CLI는 `GEMINI_API_KEY` 환경 변수가 필요하다.

```powershell
.\mikaengine.exe                       # 게임을 골라 대화하기
.\mikaengine.exe "내 게임" -c           # 지난 대화 이어 가기
.\mikaengine.exe "내 게임" -p "점수판을 크게 해 줘"
.\mikaengine.exe "내 게임" --ai codex --model sol
```

`/`를 치면 명령이 나오고 위아래 화살표로 고른다. 모든 명령은 한글로도 쓴다: `/실행`, `/되돌리기`, `/인공지능`, `/모델`, `/화면`, `/상태` 등. Shift+Tab은 파일을 고치지 않는 계획 모드를 켜고 끈다. 편집기에서 같은 게임을 열어 두면 바뀐 것이 바로 보인다.

처음 화면의 아이콘과 주요 색은 `src/assets/cli.png`에서 뽑는다. 엔진 아이콘은 `src/assets/engine.png`다. 그림을 바꾼 뒤 `tools/icons.ps1`과 `build.ps1`을 돌리면 창과 실행 파일의 아이콘도 바뀐다. 다른 그림은 `mikaengine --art 그림 --size 40 --style ascii`로 바꿔 볼 수 있다(`braille`, `block`도 된다).

## 상단 메뉴

- 파일: 새 프로젝트, 열기, 예제, 저장, 사본, 불러오기, 내보내기, exe 빌드. 내보낸 `.mikaproj`는 프로젝트를 통째로 묶은 파일(zip)이고, 불러오면 `projects`에 새 폴더로 풀린다.
- 편집: 되돌리기, 다시 하기, 복제, 삭제, 그룹, 블록 정리
- 오브젝트: 오브젝트 추가 창
- 설정: 저장, 화면, 블록, 코드, 무대, 실행, AI, 프로젝트, 단축키. 바로 적용되고 `settings.json`에 남는다. 항목은 `src/editor/settings.mika`의 표에 있다.
- DOCS: 주소는 `src/editor/editor.mika`의 `docsUrl()`에 적는다. 비어 있으면 준비 중이라고 나온다.

## 오브젝트 추가

새 프로젝트는 비어 있다. 그림(PNG, JPG, BMP)이나 다른 프로젝트의 오브젝트 파일(`.mika`)을 창에 끌어다 놓거나 오브젝트 창의 가져오기에서 고른다. 그림은 프로젝트의 소스 저장소(`sources`)에 번호와 이름이 붙어 저장되고, 위쪽 **소스** 메뉴에서 관리한다. 게임에서는 "모든 소스 로드하기"(`this.loadAllSources()`)나 "○○ 소스 로드하기"(`this.loadSource("이름")`)로 로드한 뒤에 보인다. 새로 만들기에는 빈 오브젝트와 글상자가 있다.

기본 제공 오브젝트는 `library` 폴더에서 읽는다. 그림이나 `.mika` 파일을 넣으면 오브젝트 탭에 나오고, 하위 폴더 이름이 분류가 된다. 오브젝트 파일과 이름이 같은 PNG는 미리 보기 그림이다.

## 오브젝트 목록

줄을 끌어서 순서를 바꾸고 그룹에 넣거나 뺀다. 줄에 마우스를 올리면 나오는 세 단추는 그룹 전체에도 쓸 수 있다.

- 활성: 끄면 게임에 나오지 않는다. 생성 블록(`this.spawn`)으로는 만들 수 있어서 총알 같은 원본에 쓴다.
- 눈: 편집 화면에서만 숨긴다. 게임에는 그대로 나온다.
- 자물쇠: 무대에서 눌리지 않는다.

이 상태는 `_scene.mika`에 `game.addInactive(...)`와 줄 끝 설명(`// 그룹: 적 | 숨김 | 잠금`)으로 남는다.

## 블록과 코드

블록은 따로 저장되지 않는다. 오브젝트마다 Mika 파일이 하나 있고, 블록 화면은 그 파일을 보여 주는 다른 방법이다. 어느 쪽을 고쳐도 다른 쪽이 바로 바뀌고, 고른 블록과 그 코드 줄이 함께 밝아진다.

```
projects/<게임>/
  main.mika                      자동 생성. mika build의 시작 파일
  project.mika                   이름, 화면 크기, 게임 변수
  scenes/<장면>/_scene.mika      배경색, 그리는 순서, 그룹
  scenes/<장면>/<오브젝트>.mika  오브젝트 하나 = 클래스 하나
  sources/
  build.bat                      엔진을 열지 않고 exe 만들기
```

- 블록 묶음은 아무 자리에나 놓을 수 있다. 자리는 `_scene.mika`의 줄 끝 설명(`// 블록: 16,16 300,40`)에 남는다. 빈 곳을 오른쪽 단추로 누르면 나오는 블록 정리가 다시 줄을 세운다.
- 이벤트 없이 따로 둔 블록은 실행되지 않고, 코드에는 `// [떼어 둔 블록]` 아래 주석으로 남는다.
- 블록으로 나타낼 수 없는 코드도 그대로 쓸 수 있다. 블록 화면에는 코드 블록으로 보인다.
- 블록만으로 된 게임은 누르는 즉시 실행된다. 코드 블록이 있으면 컴파일(약 15초)해서 무대 안에서 실행하고, 고친 뒤 잠깐 쉬면 미리 컴파일해 둔다.
- 다른 편집기에서 파일을 고쳐도 열려 있는 엔진에 반영된다.
- 예전 형식(`project.json`)의 게임은 열 때 Mika 파일로 바뀌고, 원본은 `project.old.json`으로 남는다.

## exe

`exe 빌드`를 누르면 `export/<이름>/`에 만든다. 폴더째 전달하면 된다. 직접 만들 때는 게임 폴더의 `build.bat`을 실행한다.

## AI

아래 AI 탭에 부탁을 쓰면 오브젝트의 Mika 파일을 고친다. 넣기 전에 코드를 검사하고 창 없이 3초 분량을 돌려 보며(코드 블록이 있으면 컴파일해 보며), 문제가 있으면 AI에게 다시 고치게 한다. 결과는 되돌리기로 취소할 수 있다.

연결은 둘 중 하나면 된다.

- `ANTHROPIC_API_KEY` 환경 변수: Claude API를 직접 부른다(사용량만큼 요금). 모델은 설정의 AI나 `MIKA_AI_MODEL`로 바꾼다.
- 키가 없으면 설치된 Claude Code를 쓴다. `claude auth login`으로 로그인되어 있어야 한다.

부탁과 현재 프로젝트 내용이 Anthropic으로 전송된다.

다른 AI 도구로 게임의 `.mika` 파일을 직접 고쳐도 된다. 쓰는 법은 `docs/PROJECT_FORMAT.md`(빌드할 때 자동 생성), 검사는 다음 명령.

```powershell
bin\editor.exe --check "projects/게임 이름"
```

## 폴더

- `src/MikaEngine.mika` 게임이 `import MikaEngine`으로 쓰는 모듈
- `src/core` 그리기, 식, 블록 목록, 프로젝트, 블록과 코드 변환(`code.mika`), 저장(`store.mika`), 실행기, 소리
- `src/editor` 편집기, 블록 화면, 코드 편집기, AI 도우미
- `samples` 예제 3개, `projects` 만든 게임

블록 추가: `src/core/blocks.mika`의 목록에 한 줄, `src/MikaEngine.mika`와 `src/core/runtime.mika`에 동작을 쓴다. 팔레트, 검사기, AI 설명서에는 저절로 들어간다.

## 시험

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

## 한계

- 소리는 정해진 효과음만 있고 wav/mp3는 재생하지 못한다.
- Windows 전용이다. 실행과 빌드에 `mika` 컴파일러가 필요하다(빌드한 게임에는 필요 없다).
