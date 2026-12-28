<p align="center">
  <img src="docs/assets/banner.png" alt="Mika Engine" width="720">
</p>

<p align="center">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-a61cff.svg" alt="License: MIT"></a>
  <img src="https://img.shields.io/badge/platform-Windows-ff55ff" alt="Platform: Windows">
  <a href="https://github.com/wh-snuwman/Mika"><img src="https://img.shields.io/badge/made%20with-Mika-a61cff" alt="Made with Mika"></a>
</p>

<p align="center">
  <b>한국어</b> · <a href="README.en.md">English</a>
</p>

## Mika Engine이란?

Mika Engine은 블록과 코드를 오가며 2D와 3D 게임을 만드는 Windows용 게임 엔진입니다. 편집기와 실행기, 그리고 엔진으로 만든 게임까지 모두 [Mika](https://github.com/wh-snuwman/Mika) 언어로 작성되어 있습니다.

오브젝트 하나가 Mika 파일 하나이고, 블록 화면은 그 파일을 보는 또 다른 방법입니다. 블록을 고치면 코드가 바뀌고, 코드를 고치면 블록이 바뀝니다.

## 현재 상태

Mika Engine은 활발히 개발 중입니다. 아직 내려받아 쓸 수 있는 배포판이 없어서 직접 빌드해야 하며, 기능과 프로젝트 파일 형식이 바뀔 수 있습니다.

## 특징

- **블록과 코드**: 같은 파일을 블록으로도 코드로도 편집합니다. 블록으로 나타낼 수 없는 코드는 그대로 보존됩니다.
- **코드 편집기**: 자동 완성, 파일 탭, 파일별 되돌리기와 익숙한 단축키를 갖추었습니다. 게임 폴더의 텍스트, JSON, CSV 같은 데이터 파일도 만들고 고칩니다.
- **프로젝트와 git**: 프로젝트를 원하는 폴더에 만들고 열며, 편집기 터미널이 그 폴더에서 열립니다. 왼쪽의 소스 제어에서 커밋, 브랜치, 받기와 올리기를 합니다.
- **2D와 3D**: 장면, 계층, 물리, 카메라를 제공합니다. 3D에서는 지형, 모델, 빛과 그림자, 1인칭 시점, 벽 타기를 지원합니다.
- **온라인**: 서버와 접속 블록으로 멀티플레이 게임을 만들 수 있습니다. 코드에서는 웹소켓, TCP, UDP, 웹 요청과 웹 서버를 쓸 수 있습니다.
- **DB와 실행 중 변수**: DB 블록으로 표와 행을 저장하고 검색하며, 표는 별도 화면에서 엑셀처럼 고칩니다. 편집기의 변수 탭에서는 실행 중인 게임 변수와 오브젝트 필드를 확인할 수 있습니다.
- **맞춤 설정**: 설정 검색창에서 자동 저장 대기 시간, 블록이 붙는 거리, 자동 완성 키 등을 찾아 조절할 수 있습니다. 화면과 콘솔, DB 설정도 한 번에 초기화할 수 있습니다.
- **AI와 함께**: 터미널의 CLI와 편집기 안의 AI 탭으로 AI와 이야기하며 게임을 만듭니다. Claude, ChatGPT, Gemini 중에서 고를 수 있습니다.
- **간단한 배포**: 만든 게임을 exe로 빌드하면 `mika` 컴파일러 없이도 실행됩니다.
- **안전장치**: 남이 준 게임을 켜기 전에 위험한 코드를 검사해 알려 줍니다.

## 시작하기

Windows와 PATH에 등록된 [`mika` 컴파일러](https://github.com/wh-snuwman/Mika)가 필요합니다.

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1
& ".\Mika Engine.exe"
```

터미널에서 AI와 이야기하며 만들려면 CLI를 실행합니다.

```powershell
& ".\Mika Engine CLI.exe"
```

자세한 내용은 [시작하기](docs/guide/getting-started.md)를 참고하세요.

## 문서

- [시작하기](docs/guide/getting-started.md): 필요한 것, 빌드, 실행, 폴더 구성
- [편집기 사용법](docs/guide/editor.md): 프로젝트, 터미널과 git, 코드 편집기, 창 배치, 장면, 계층
- [블록과 코드](docs/guide/blocks-and-code.md): 게임 폴더, 변수, 창, exe 빌드
- [CLI](docs/guide/cli.md): 터미널에서 AI로 게임 만들기
- [온라인](docs/ONLINE.md): 서버, 접속, 통신 블록
- [DB](docs/DATABASE.md): 서버에 저장하고 찾기, DB 블록
- [3D](docs/3d): 지형, 빛, 애니메이션, 벽 타기
- [보안](SECURITY.md): 취약점 제보 방법과 점검 기록

전체 목차는 [docs/README.md](docs/README.md)에 있습니다.

## 예제

`samples` 폴더에 예제 게임이 있습니다. 편집기의 **파일 → 예제에서 시작…**에서 작업용 사본을 열 수 있습니다.

- 2D: 벽돌 깨기, 별 받기, 점프 게임
- 3D: 시드 섬, 직접 만든 섬, 섬 건너기, 절벽 오르기, 빛과 입자
- 온라인: 서버, 서버에 접속, 함께 움직이기, 순위 서버

## 보안

취약점은 공개 이슈 대신 [보안 정책](SECURITY.md)에 안내된 방법으로 제보해 주세요. 엔진의 검사는 경고일 뿐 게임을 가두는 장치가 아니므로, 믿을 수 없는 게임은 실행하지 않는 것이 좋습니다.

## 라이선스

[MIT 라이선스](LICENSE)를 따릅니다. 저작권은 snuwman (white studio)에게 있습니다.
