# L09-R03-4 2차 검증 결과 · ked-story-assets

- dev 기준 `d906bf7af9c0e5a8507975e5e92169b66729162c`. 시작 시 기존 변경 없음.
- 구현 커밋 `ad8098af253923adba7da6f554b790dc8842addd` — `feat(assets): verify R03 usage and resolve project resources with shared keys`
- Windows x64, .NET SDK 10.0.302, PowerShell 7.6.9, Release net10.0
- 입력은 공통 `fixtures/keys.json`, `usage.json`, Classic·Cycle 0.7.2의 Starter 및 sample-project 사본 4개다. 각 사본에 고유 projectId와 패키지 명세 지문을 넣은 제작 명세를 생성했다.
- 전달본, `lib/Ked.AssetKeys/Ked.AssetKeys.dll`, 앱 출력의 SHA-256은 모두 `DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38`이다. 빌드 시 대조한다. Unity 프로젝트는 수정하지 않았다.

|항목|명령 및 입력|기대 결과|실제 결과와 근거|판정|
|---|---|---|---|---|
|기존 빌드와 테스트|아래 Release 빌드와 두 테스트 명령|기존 기능 및 회귀 검사 성공|빌드 경고·오류 0건. Core 162건, App 106건과 로컬 파이프 2건. 총 270건 통과|통과|
|공통 검사|Test-R03.ps1과 CommonKeysAndCollisions|정상 8, 거부 10, 충돌 3, 지시서 10|공통 검사 수량과 지문 일치. 실제 파일 8개 역조회, 충돌 양쪽 경로, 실제 표정 1/01 충돌과 0 지문 거부 확인|통과|
|해당 저장소 작업 조건|R03Tests, 실제 st compose 및 assets|하위 경로와 교체 키 보존, 템플릿과 정의 참조 보호|Se/Bell.WAV 교체 후 se/bell 유지, se/night/bell 추가. Cycle harbor와 seoha/a/01, 이모지 기본 sprite 및 sprite 트랙 keys[].s, 장면 모션 확인. UI 전용 파일 제외|통과|
|오류와 복구|실제 응답 절단·ID 변경·재생본 변경, 선언 제거, audio/summer 입력|미사용 확정 및 삭제 차단, 복원 시 정상|거부된 응답은 FakeScripts로 삭제 화면에 재전달했다. 선언 부재는 실제 조회로 확인했다. 모두 확인 대기, 모의 휴지통 이동 0건. 구형 키는 실제 st 연동 조회에서 거부하고 복원 후 재조회 성공|통과|
|실제 연동 및 ZIP|ComposeInspectAndNavigate, 4개 사본|합성 후 키·줄 일치와 원본 보존|4개 모두 실제 CLI로 확인. 두 Starter에서 Assets 사용처 버튼을 눌러 얻은 경로와 줄로 실제 St.App 창의 선택 줄 확인. 패키지 ZIP 지문 유지. 게임 ZIP의 Player 재생은 미실행|Assets 범위 통과|

## 재현

형제 저장소의 R03 CLI, St.App Release 빌드 및 두 템플릿의 `Builds/R03/templates/<id>/0.7.2/template`이 필요하다. Assets 루트에서 실행한다.

```powershell
$env:KED_R03_REPOS = (Resolve-Path ..).Path
$env:KED_R03_FIXTURES = (Resolve-Path ../ked-launcher/docs/R03/fixtures).Path
$env:L08_CLASSIC = (Resolve-Path ../ked-launcher/docs/L08/fixtures/classic).Path
$env:L08_ST = (Resolve-Path ../ked-story-tools/artifacts/R03/cli/st.exe).Path
pwsh -NoProfile -File ../ked-launcher/docs/R03/Test-R03.ps1 -Dll ./lib/Ked.AssetKeys/Ked.AssetKeys.dll
dotnet build KedStoryAssets.sln -c Release -m:1 -p:UseSharedCompilation=false
dotnet test KedStoryAssets.sln -c Release --no-build -m:1 --filter "FullyQualifiedName!~WorkspaceWireTests&FullyQualifiedName!~WorkspaceKeepsSharedKeysCreditsAndSelectionAcrossReplacement"
# 사용자별 파이프 접근이 가능한 일반 세션
dotnet test tests/Sa.App.Tests -c Release --no-build -m:1 --filter "FullyQualifiedName~WorkspaceWireTests|FullyQualifiedName~WorkspaceKeepsSharedKeysCreditsAndSelectionAcrossReplacement"
```

공통 C의 네 명령을 첫 연출 위치에 추가하고 `st compose <story/staging> --json`, `st assets <root> --json`을 실행한다. school/room과 night/room의 폭은 각각 8과 16이다. Assets 가져오기로 전자만 폭 24로 교체하고 원래 경로를 다시 읽었다. 이동 검사는 프로세스 실행 경계에서 인수를 기록하고 `../ked-story-tools/src/St.App/bin/Release/net10.0/St.App.dll`의 인수 해석과 창 선택을 Avalonia 헤드리스에서 실행했다. Classic은 `sf01_001`, Cycle은 `cy_open_001`이었다.

## 인계

- 변경 파일은 `git show --stat ad8098af253923adba7da6f554b790dc8842addd`으로 확인한다. ProjectAssets와 AssetIntake는 6개 루트의 정규 키와 실제 경로를 분리한다. UsageSnapshot, ScriptMatch, StScriptQuery는 작품과 합성본을 대조한다. ProjectUsage, AssetLibrary, AssetUsage, AssetChecks, AssetRemoval 및 MainWindow는 선언·정의와 사용처를 함께 처리한다. release.json과 문서, Core 및 App 테스트도 갱신했다.
- Launcher·Tools는 합성 기록이 없는 사본을 처음 편집하기 전에 원본 그대로 한 번 합성해야 한다. 두 패키지에서 편집부터 하면 Tools가 기존 재생본 덮어쓰기를 보류했다. 원본 패키지에는 기록을 쓰지 않았다.
- 템플릿은 고유 자료가 없어도 `game/template-assets.json`에 빈 assets 배열을 제공한다. UI 전용 자료는 UI 명세에서 관리한다. 대본에는 `summer`, `se/bell`처럼 오디오 루트 아래의 키만 쓴다.
- 별도 데스크톱 프로세스 간 이동, Workbench 실화면, 게임 ZIP 생성·해제 및 Unity Player 재생은 Launcher·템플릿 통합 환경에서 확인할 항목이다. 이번 검증은 Assets와 CLI 및 헤드리스 편집기까지 진행했다. 배포 및 푸시는 하지 않았다.

### 검증한 파일의 SHA-256

|파일|SHA-256|
|---|---|
|../ked-story-tools/artifacts/R03/cli/st.exe|908C669AA6407EC01C291595E5FC3077E3F5DA1CE43481D8F3F7A6B6A4ACB747|
|St.App.dll|C741C9B2200F5F80B2A7C4B7E5928187D9F0A812281E3DBCD7713ABA6B258EC9|
|ked-template-classic-v0.7.2-win-x64.zip|38F8AD388EBF73E04D813B2B03D8F43B8F9EDE3E80E903DAB172A88B5A1503AB|
|ked-template-cycle-v0.7.2-win-x64.zip|969F706645C8E7F33DB9C27C9336F66B7948A648DE531C5F115297925EAA5357|
|src/Sa.App/bin/Release/net10.0/KedStoryAssets.exe|4B01E93E10FE8660AF60784B468150E32061709CD13E4BC7A1D1F61B04FAEF56|
|src/Sa.App/bin/Release/net10.0/KedStoryAssets.dll|F654F17BF5FF760F38D695B8E2B6FBD86B8C6D1EE44086544D87C1DE4B050C41|
|src/Sa.App/bin/Release/net10.0/Sa.Core.dll|E5536B6DE79EC8297011258168C3AEDA262502739527F6264796AD6505579C7D|

앱 출력 지문은 구현 커밋에서 빌드한 결과다. 보고서 커밋은 `git log -1 --format="%H %s" -- docs/L09-R03-4-REPORT.ko.md`로 조회한다.
