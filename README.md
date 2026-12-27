<div align="center">

<img src="docs/assets/banner.png" alt="Mika Engine" width="720">

### 블록과 코드를 오가며 만드는 2D · 3D 게임 엔진

편집기, 실행기, 만든 게임까지 모두 [Mika](https://github.com/wh-snuwman/Mika)로 작성되어 있습니다.

[![License: MIT](https://img.shields.io/badge/license-MIT-a61cff.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows-ff55ff)
![Made with Mika](https://img.shields.io/badge/made%20with-Mika-a61cff)
![2D and 3D](https://img.shields.io/badge/2D%20%C2%B7%203D-engine-00d1e8)

**한국어** · [English](README.en.md)

[시작하기](docs/guide/getting-started.md) · [문서](docs/README.md) · [예제](samples) · [보안](SECURITY.md)

</div>

---

## ✨ 소개

Mika Engine은 **블록 조립**과 **코드 작성**을 마음대로 오가며 게임을 만드는 Windows용 엔진입니다. 오브젝트 하나가 Mika 파일 하나이고, 블록 화면은 그 파일을 보는 또 다른 방법입니다. 어느 쪽을 고쳐도 다른 쪽이 바로 바뀝니다.

## 🚀 주요 기능

| | 기능 | 설명 |
|---|---|---|
| 🧩 | 블록과 코드 | 같은 파일을 블록으로도 코드로도 편집. 블록으로 나타낼 수 없는 코드도 그대로 보존 |
| 🎮 | 2D와 3D | 장면, 계층, 물리, 카메라. 3D 지형, 모델, 빛과 그림자, 1인칭, 벽 타기 |
| 🌐 | 온라인 | 서버와 접속 블록, 웹소켓, TCP, UDP, 웹 요청과 웹 서버 |
| 🤖 | AI와 함께 | 터미널 CLI와 편집기 안의 AI 탭. Claude, ChatGPT, Gemini 중에서 선택 |
| 🎨 | 그림과 소리 | 그림과 소리 파일 관리, AI로 그림과 효과음 만들기 |
| 📦 | exe 내보내기 | 컴파일러 없이 열리는 게임 폴더를 한 번에 빌드 |
| 🛡️ | 안전장치 | 남이 준 게임을 켜기 전에 위험한 코드를 검사해 알림 |

## ⚡ 빠른 시작

**필요한 것**: Windows, 그리고 PATH에 둔 [`mika` 컴파일러](https://github.com/wh-snuwman/Mika). .NET SDK가 있으면 CLI도 함께 만들어집니다.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
& ".\Mika Engine.exe"
```

터미널에서 AI와 이야기하며 만들려면 CLI를 켭니다.

```powershell
.\mikaengine.exe
```

자세한 설치와 시험은 [시작하기](docs/guide/getting-started.md)에 있습니다.

## 📚 문서

| 문서 | 내용 |
|---|---|
| [시작하기](docs/guide/getting-started.md) | 설치, 빌드, 시험, 폴더 구성 |
| [편집기 사용법](docs/guide/editor.md) | 단축키, 메뉴, 창 배치, 장면, 계층 |
| [블록과 코드](docs/guide/blocks-and-code.md) | 게임 폴더, 변수, 창, exe 빌드 |
| [CLI](docs/guide/cli.md) | 터미널에서 AI로 게임 만들기 |
| [온라인](docs/ONLINE.md) | 서버, 접속, 통신 블록 |
| [3D](docs/3d) | 지형, 빛, 애니메이션, 벽 타기 |
| [프로젝트 형식](docs/PROJECT_FORMAT.md) | 게임 파일 구조와 블록 목록 (빌드할 때 자동 생성) |
| [보안](docs/security) | 점검 기록과 위협 모델 |

전체 목차는 [docs/README.md](docs/README.md)입니다.

## 🎲 예제

`samples` 폴더의 게임을 편집기에서 열어 볼 수 있습니다.

- 2D: 벽돌 깨기, 별 받기, 점프 게임
- 3D: 시드 섬, 직접 만든 섬, 섬 건너기, 절벽 오르기, 빛과 입자
- 온라인: 서버, 서버에 접속, 함께 움직이기

## 🗂️ 저장소 구성

```text
src/            편집기와 게임 모듈 (Mika)
tools/          CLI와 시험 도구 (.NET)
samples/        예제 게임
library/        기본 제공 오브젝트
docs/           문서
tests/          시험
```

## 🛡️ 보안

취약점은 공개 이슈 대신 [보안 정책](SECURITY.md)의 방법으로 알려 주세요. **믿을 수 없는 게임은 켜지 않는 것이 맞습니다.** 엔진의 검사는 경고이지 가두는 장치가 아닙니다.

## 📄 라이선스

[MIT](LICENSE) © 2026 snuwman (white studio)
