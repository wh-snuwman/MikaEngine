# 시작하기

처음 쓰는 사람을 위한 설치, 실행, 시험 안내다. 한눈에 보는 소개는 [README](../../README.md)에 있다.

## 필요한 것

- Windows (실행과 빌드는 Windows 전용이다)
- `mika` 컴파일러: [Mika 언어](https://github.com/wh-snuwman/Mika)를 받아 PATH에 둔다. 엔진을 빌드할 때만 필요하고, 엔진으로 만든 게임에는 필요 없다.
- .NET SDK(선택): 있으면 `mikaengine.exe`(CLI)도 함께 만들어진다.

## 빌드와 실행

`Mika Engine.exe`를 연다. 없으면 먼저 빌드한다(PATH에 `mika` 필요).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

## 폴더

- `src/MikaEngine.mika` 게임이 `import MikaEngine`으로 쓰는 모듈
- `src/core` 그리기, 식, 블록 목록, 프로젝트, 블록과 코드 변환(`code.mika`), 저장(`store.mika`), 실행기, 소리
- `src/editor` 편집기, 블록 화면, 코드 편집기, 터미널 (파일마다의 역할은 [`docs/dev/ARCHITECTURE.md`](../dev/ARCHITECTURE.md))
- `samples` 예제 3개, `projects` 만든 게임

블록 추가: `src/core/blocks.mika`의 목록에 한 줄, `src/MikaEngine.mika`와 `src/core/runtime.mika`에 동작을 쓴다. 팔레트, 검사기, AI 설명서에는 저절로 들어간다.

## 시험

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -Test
```

## 한계

- 소리 파일은 wav와 mp3만 된다(ogg는 안 된다). 배경음악은 처음으로 돌아갈 때 0.1초쯤 틈이 난다.
- Windows 전용이다. 실행과 빌드에 `mika` 컴파일러가 필요하다(빌드한 게임에는 필요 없다).
