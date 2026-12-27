# 보안 정책

[English](#security-policy)

## 지원하는 버전

가장 최근의 `main` 브랜치만 고칩니다. 아직 번호를 붙인 배포판이 없습니다.

## 취약점 알리기

취약점은 **공개 이슈로 올리지 말고** GitHub의 비공개 제보로 알려 주세요.

1. 저장소의 **Security** 탭을 엽니다.
2. **Report a vulnerability**를 누릅니다.
3. 아래를 적어 주세요.
   - 어떤 문제인지, 어떤 피해가 가능한지
   - 재현하는 방법 (해롭지 않은 예제로)
   - 쓴 엔진의 커밋과 Windows 버전

제보는 확인하는 대로 살펴봅니다. 개인이 운영하는 프로젝트라 답하는 시기와 고치는 시기는 약속드리지 못합니다. 고친 문제는 [보안 점검 기록](docs/security/AUDIT.md)에 남기는 것을 원칙으로 합니다.

## 무엇을 믿고 무엇을 믿지 않는가

| 믿지 않는 것 | 믿는 것 |
|---|---|
| 남이 준 게임 묶음과 폴더 | 이 컴퓨터의 사용자 |
| AI가 쓴 코드 | 엔진 폴더의 파일 |
| AI가 읽은 웹 페이지와 첨부 | `mika` 컴파일러 |
| 게임이 낸 출력과 화면 파일 | |

게임은 컴파일된 네이티브 프로그램입니다. 엔진의 검사는 켜기 전에 사람에게 알려 주는 **경고**이지 게임을 가두는 장치가 아닙니다. **믿을 수 없는 게임은 켜지 않는 것이 맞습니다.**

## 범위

제보를 받는 것:

- 엔진, CLI, 편집기, 시험 도구의 취약점
- 남의 게임 묶음(`.mikaproj`)을 열거나 가져올 때 폴더 밖으로 파일이 써지거나 복사되는 문제
- 검사를 빠져나가 사람 모르게 프로그램이 켜지는 문제
- AI가 게임을 돌려 볼 때 낮은 권한 제한을 벗어나는 문제

알려진 한계로 받지 않는 것은 [남은 위험](docs/security/AUDIT.md#남은-위험)에 있습니다. 예를 들어 폴더에 든 `build.bat`과 `.exe`를 탐색기에서 직접 켜는 것은 엔진이 막지 못합니다.

## 점검 기록

- [보안 점검 기록](docs/security/AUDIT.md): 고친 문제와 남은 위험

---

# Security policy

## Supported versions

Only the latest `main` branch receives fixes. There are no numbered releases yet.

## Reporting a vulnerability

Please **do not open a public issue**. Report it privately through GitHub:

1. Open the **Security** tab of this repository.
2. Click **Report a vulnerability**.
3. Describe the problem, how to reproduce it with a harmless example, and the engine commit and Windows version you used.

Reports are looked at as soon as possible. This is a personally run project, so there is no promise on response or fix times. Fixes are normally recorded in the [audit record](docs/security/AUDIT.md) (written in Korean).

## Trust model

Untrusted: game bundles and folders from others, code written by an AI, web pages and attachments an AI reads, output and screen files a game produces. Trusted: the user of this computer, the files in the engine folder, and the `mika` compiler.

A game is a compiled native program. The engine's check is a **warning** shown before a game runs, not a sandbox. **Do not run a game you do not trust.**
