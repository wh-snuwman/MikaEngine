# Mika Engine 프로젝트 메모

현재 체크아웃의 엔진과 인접한 ../mika 소스를 기준으로 확인한다. 상세 구조는 docs/dev/ARCHITECTURE.md에 있다.

## 두 프로젝트의 관계

- 이 저장소는 블록과 Mika 코드를 함께 편집하는 Windows용 2D·3D 게임 엔진이다. 편집기 진입점은 src/main.mika, UI는 src/editor, 게임이 import하는 공개 모듈은 src/MikaEngine.mika다. tools/cli와 tools/tester는 .NET 보조 프로그램이다.
- ../mika는 별도 언어 프로젝트다. 현재 PATH의 mika는 ../mika/build/mika.exe다. tools/build.ps1도 PATH를 먼저 확인하고 같은 상대 경로를 대안으로 쓴다. 컴파일러 변경은 엔진 빌드에도 영향을 준다.

## Mika 언어

- C++17과 LLVM 기반 정적 컴파일 언어다. ../mika/src의 lexer, parser, imports, typecheck, codegen이 소스 분석부터 LLVM IR 생성까지 담당한다. 기본 출력은 Windows 네이티브 실행 파일이다. 언어의 WebAssembly 지원만으로 Win32 API를 쓰는 엔진의 웹 호환성을 판단할 수 없다.
- 최상위 문장이 순서대로 실행된다. 함수는 function 이름(타입 인자) -> 반환타입 { ... } 형태다. 클래스는 init과 this를 쓰며 상속은 class Player : MikaEngine.GameObject 형태다. 기본 컬렉션 표기는 list<T>, dict<K:V>다.
- 네이티브 런타임은 참조 카운팅과 순환 수거를 함께 쓴다. async는 GIL 아래 협력적으로 실행되는 파이버다. CPU 병렬 처리는 격리된 parallel 워커와 채널을 사용하는 별도 모델이다.
- ../mika/docs에서 LANGUAGE.md는 문법 예제, GRAMMAR.md는 파싱 규칙, MIKA_FOR_AI.md는 표준 라이브러리와 CLI 요약, PROJECT_OVERVIEW.md는 컴파일러와 런타임 구조를 다룬다. 언어 자체의 회귀 테스트는 ../mika/tests/run_tests.ps1에 있다.

## 게임 데이터와 실행

- docs/PROJECT_FORMAT.md와 src/core/store.mika가 저장 형식을 설명한다. 게임별 main.mika는 자동 생성된다. project.mika에는 설정과 공유 Vars, scenes/<장면>/_scene.mika에는 배경과 순서, 같은 폴더의 각 오브젝트 파일에는 클래스가 들어간다. 그림은 sources/index.txt에 등록되며 게임에서 로드한 뒤 표시된다.
- src/core 아래 model은 편집 데이터, blocks는 블록 명세, code와 expr은 블록과 코드 사이의 변환을 담당한다. 일반 블록으로 표현하기 어려운 문장과 식은 Mika 원문으로 보존한다. 떼어 둔 블록은 주석으로 저장된다. 변환 변경 시 저장 후 다시 열어서 이 세 경우의 보존 여부를 확인할 수 있다.
- 블록 전용 즉시 실행은 core/runtime.mika가, 컴파일된 게임의 이벤트와 대기는 src/MikaEngine.mika가 처리한다. 양쪽 모두 src/core/world.mika의 Actor와 World를 쓴다. 좌표 원점은 화면 중앙이고 오른쪽과 위쪽이 양수다. 초당 60틱이다.

## 검증

- 빠른 문법 및 타입 검사는 mika --check src/main.mika로 한다. src/MikaEngine.mika, src/engine_test.mika, src/physics_test.mika, src/MikaMath.mika, src/math_test.mika, src/MikaTerrain.mika, src/terrain_test.mika도 각각 검사할 수 있다.
- PowerShell에서 ./tools/build.ps1 -Test는 실행 파일을 다시 빌드하고 테스트 도구를 실행한다. tests/parity.sh는 Git Bash 환경에서 즉시 실행과 컴파일 실행의 700틱 상태를 비교한다. 상태 출력은 src/core/trial.mika에 정의되어 있어 화면과 오디오 전체의 일치까지 보장하지는 않는다.

## 작업 흐름 (2026-12-28 사용자 지시)

엔진이나 CLI에 변경이 생기면 묻지 않고 끝까지 진행한다.

1. main에서 새 브랜치를 만들어 작업한다.
2. mika --check src/main.mika와 관련 UI 시험(bin/tester/mikatest.exe --cli 이름)을 통과시킨다. 실패하면 병합하지 않고 결과를 알린다.
3. 바뀐 동작에 맞춰 README.md, README.en.md, docs/를 같은 작업에서 갱신한다.
4. 커밋하고 main에 병합한다.
5. 마지막에 main 폴더에서 ./tools/build.ps1로 최종 빌드한다.

- 푸시는 자동으로 하지 않는다. 사용자가 요청할 때만 한다.
- 다른 작업의 커밋 안 된 파일과 *.cer는 건드리거나 커밋하지 않는다. git reset과 git stash는 쓰지 않는다.
- docs/PROJECT_FORMAT.md는 빌드가 만드는 파일이고, docs/dev/DESIGN_HANDOFF.md는 지난 인계 기록이라 고치지 않는다.
