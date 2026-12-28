# 시작하기

Mika Engine을 빌드하고 처음 실행하는 방법을 설명합니다. 한눈에 보는 소개는 [README](../../README.md)에 있습니다.

## 필요한 것

- Windows. 편집기의 실행과 빌드는 Windows에서만 동작합니다.
- `mika` 컴파일러. [Mika 언어](https://github.com/wh-snuwman/Mika)를 받아 빌드한 뒤 PATH에 두거나, 이 저장소 옆의 `..\mika\build\mika.exe` 자리에 둡니다. 엔진을 빌드할 때만 필요하고, 엔진으로 만든 게임에는 필요하지 않습니다.
- .NET SDK 10 이상. CLI 빌드와 전체 테스트에 필요합니다. 설치되어 있으면 `Mika Engine CLI.exe`도 함께 만들어집니다.

## 빌드

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1
```

빌드가 끝나면 저장소 폴더에 편집기인 `Mika Engine.exe`가 만들어집니다.

## 실행

```powershell
& ".\Mika Engine.exe"
```

편집기가 열리면 메뉴의 **파일 → 예제에서 시작…**에서 `samples`의 예제를 작업용 사본으로 열 수 있습니다. 편집기 사용법은 [편집기 사용법](editor.md)에, 터미널에서 AI와 만드는 방법은 [CLI](cli.md)에 있습니다.

## 폴더 구성

- `src/MikaEngine.mika`: 게임이 `import MikaEngine`으로 쓰는 모듈입니다.
- `src/core`: 그리기, 식, 블록 목록, 프로젝트, 블록과 코드 변환(`code.mika`), 저장(`store.mika`), 실행기, 소리를 담당합니다.
- `src/editor`: 편집기, 블록 화면, 코드 편집기, 터미널입니다. 파일마다의 역할은 [구조 문서](../dev/ARCHITECTURE.md)에 있습니다.
- `samples`: 예제 게임입니다.
- `data`: 편집기 설정과 창 배치를 저장합니다.
- `tools`: 빌드 스크립트와 CLI·테스트 도구 소스입니다.
- `export`: 편집기에서 빌드한 게임의 실행 파일과 자료입니다.
- `projects`: 예전에 만든 게임이 있는 폴더입니다. 저장소에는 올라가지 않습니다. 새 게임은 고른 폴더(처음에는 사용자 폴더의 `Mika Projects`)에 만듭니다. [프로젝트](editor.md#프로젝트)를 보세요.

## 블록 추가하기

`src/core/blocks.mika`의 목록에 한 줄을 추가하고, 동작은 `src/MikaEngine.mika`와 `src/core/runtime.mika`에 씁니다. 블록 팔레트, 검사기, AI 설명서에는 자동으로 반영됩니다.

## 시험

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -Test
```

## 알려진 한계

- 소리 파일은 wav와 mp3만 지원합니다. ogg는 지원하지 않습니다. 배경음악은 처음으로 돌아갈 때 0.1초쯤 끊깁니다.
- Windows 전용입니다. 엔진을 실행하고 빌드하려면 `mika` 컴파일러가 필요합니다. 엔진으로 만든 게임에는 필요하지 않습니다.
