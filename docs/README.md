# Mika Engine 문서

처음이라면 [시작하기](guide/getting-started.md)부터 읽으세요. 한눈에 보는 소개는 [README](../README.md)에 있습니다.

## 사용 안내

| 문서 | 내용 |
|---|---|
| [시작하기](guide/getting-started.md) | 필요한 것, 빌드와 실행, 시험, 폴더 구성, 한계 |
| [편집기 사용법](guide/editor.md) | 프로젝트, 터미널과 git, 코드 편집기, 단축키, 창 배치, 장면, 계층 |
| [블록과 코드](guide/blocks-and-code.md) | 블록과 코드의 관계, 게임 폴더, 변수, 창, exe 빌드, AI 탭과 터미널 |
| [Mika Engine CLI](guide/cli.md) | 터미널에서 AI와 이야기하며 게임 만들기 |
| [게임 안의 설정 창](guide/settings-menu.md) | 게임에 넣는 소리, 화면 설정 창 |

## 기능별 안내

| 문서 | 내용 |
|---|---|
| [온라인](ONLINE.md) | 서버와 접속, 통신 블록, 코드의 `MikaNet` |
| [DB](DATABASE.md) | 서버에 표, 열, 행을 저장하고 찾는 DB 블록 |
| [프로젝트 형식](PROJECT_FORMAT.md) | 게임 파일 구조와 블록 전체 목록. `tools\build.ps1`이 만들어 내므로 직접 고치지 않습니다 |

### 3D

| 문서 | 내용 |
|---|---|
| [지형](3d/TERRAIN.md) | 시드로 섬을 만들고 고치고 길을 내고 나무 심기 |
| [빛, 그림자, 하늘, 안개](3d/LIGHT.md) | 빛과 날씨 |
| [재질, 빛 번짐, 입자](3d/LOOK_AND_PARTICLES.md) | 모습 꾸미기 |
| [모델의 동작, 뼈](3d/ANIMATION.md) | 뼈대 애니메이션 |
| [1인칭, 달리기](3d/FIRST_PERSON.md) | 1인칭 시점 |
| [벽 타기, 절벽](3d/CLIMBING.md) | 오르기와 카메라 |
| [밧줄과 던지기](3d/ROPE_AND_THROW.md) | 밧줄, 던지기 |
| [수학과 직접 만드는 메시](3d/MESH_AND_MATH.md) | 코드의 `MikaMath` |

## 보안

| 문서 | 내용 |
|---|---|
| [보안 정책](../SECURITY.md) | 취약점 알리는 방법, 믿는 것과 믿지 않는 것 |
| [보안 점검 기록](security/AUDIT.md) | 고친 문제와 남은 위험 |

## 개발자용

| 문서 | 내용 |
|---|---|
| [구조](dev/ARCHITECTURE.md) | 구성요소와 파일마다의 역할 |
| [협업 규칙](dev/COLLAB.md) | Claude와 Codex의 역할 나누기 |
| [디자인 병합 인계](dev/DESIGN_HANDOFF.md) | 초기 디자인 브랜치의 병합 기록 |
| [디자인 기획](design) | 작업 공간 시안, 3D 로드맵, 기획서 |

## 문서 만드는 규칙

- 새 사용 안내는 `docs/guide`, 3D 기능은 `docs/3d`, 점검 기록은 `docs/security`에 둡니다.
- `docs/ONLINE.md`, `docs/DATABASE.md`, `docs/PROJECT_FORMAT.md`는 편집기의 AI 설명서가 경로를 가리키므로 자리를 옮기지 않습니다.
