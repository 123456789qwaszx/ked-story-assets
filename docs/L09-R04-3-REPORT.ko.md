# L09-R04-3 · Story Assets 출처 판독과 파일 비교

- 저장소 `ked-story-assets`, 브랜치 `dev`, 시작 커밋 `46c34e5c54b6b59621d1eb312378acb23c1d98e3`. 기존 변경 없음.
- 구현 커밋 `09e8fd33d410ab5b7a93a2f3ef98ab1b1b4fb023` — `feat(assets): compare files against R04 source manifests and refresh selection previews`
- Windows x64, .NET SDK 10.0.302, Release net10.0. 공통 phase2 입력 16개(5,844바이트)를 [tests/R04](../tests/R04)에 보존하고 작업 사본의 SHA-256을 원본과 대조했다. Git은 기존 .gitattributes에 따라 장부와 영수증 JSON의 CRLF를 LF로 정규화한다. 비교 대상인 PNG와 설정 파일의 내용은 같다. 검사마다 새 임시 작품을 만들었다. 제품과 R04 검사는 형제 저장소를 요구하지 않는다.

## 구현

[OriginLedger](../src/Sa.Core/OriginLedger.cs)는 v1과 v2를 읽고 ID, 조건, 경로와 단위, 항목 중복·겹침, 동일 ID의 상충 근거와 크기 상한을 검사한다. 최초 매니페스트는 배열 순서를 유지해 path·size·sha256 순으로 직렬화하고 originId를 다시 계산한다. v1은 originId에 id를 보존하고 기준 없이 읽는다. 손상되면 다른 정상 항목까지 포함해 기록 전체를 거부한다.

[AssetOrigin](../src/Sa.Core/AssetOrigin.cs)은 작품별 장부 바이트가 같으면 색인을 재사용한다. 실제 대상 아래에 원본의 상대 경로를 대응시키고 기준과 현재 목록을 양방향 대조한다. 표정 PNG, 설정, 원고 목차와 지정 본문을 구별한다. 파일을 읽지 못한 경우 그 파일을 미확인으로 남긴다. 불완전한 열거로 누락을 확정하지 않는다. 장부·영수증·과거 이력을 저장하지 않는다.

[화면](../src/Sa.App/MainWindow.Origin.cs)은 일반 선택 정보, 좁은 창과 교체 확인에서 가져올 때 기록과 현재 파일을 구분한다. 좁은 창의 전체 조건은 툴팁에 있다. 출처만으로 편집을 차단하지 않는다. 선택한 단위만 작업자 두 개 이내에서 비교하고 분리된 컨트롤의 요청은 취소한다. [Thumbnails](../src/Sa.App/Thumbnails.cs)는 선택 PNG의 지문으로 표시 중인 타일과 미리보기를 갱신한다. 확인한 지문과 디코딩할 파일이 다르면 그 이미지를 표시하지 않는다. 인물 비교 비용은 해당 인물의 파일 수와 용량에 비례한다.

## 공통 입력과 실제 판정

[Core 단언](../tests/Sa.Core.Tests/OriginTests.cs)과 [헤드리스 화면 단언](../tests/Sa.App.Tests/OriginWindowTests.cs)을 기본 테스트에 포함했다.

|검사|조작 및 결과|
|---|---|
|D01 · C01|original의 배경과 01·02·설정은 recorded/same. 배경 기준 ID는 168e67743499, 인물은 f7294f8dc394로 시작한다.|
|D02 · C03·04·15|mixed의 배경 changed, 01 same, 02 changed, 03 added, 설정 changed. 화면은 ‘이미지 1개 변경 · 1개 추가 · 설정 변경’과 ‘추가됨 · 이용 조건 별도 확인’을 표시했다. 빠르게 표정을 바꿔도 마지막 선택이 유지됐다.|
|D03|alternate의 night_168e6774.png가 night.png의 최초 기준과 same이다. 창작자 나래를 유지했다.|
|D04 · C07|공통 영수증의 내용을 시험용 작품 항목으로 재구성했다. id 9cdaabe11bd1…, originId 168e67743499…, changed. Red.png를 복원하면 same이다.|
|D05 · C05·15|02 삭제 후 missing, 01 same. 02 잠금 중 unknown, 01 same. 설정만 변경하면 두 PNG는 same이다. 공통 설정은 빈 객체여서 저장·취소·다시 실행용 별도 사본에는 유효한 설정과 일치하는 기준을 넣었다. 설정 변경 요약이 나타나고 사라졌다가 다시 나타났다.|
|D06 · C10|v1 recorded/unknown, source null noTerms/same, 장부 없음 absent/unknown. 중복·거짓 지문은 invalid/unknown. 잘못된 ID, 미지 필드·버전, 중복 JSON 키, 경로 이탈, 단위 불일치, 용량 초과와 상충 근거도 거부했다.|
|D08 · C06|같은 72바이트 Red → Blue, 수정 시각 복원 후에도 changed. Skia의 선택 그림이 바뀌고 복원하면 초기 그림과 일치했다. 장부만 바꾸고 시각을 복원해도 새 창작자가 표시됐다.|
|C14|두 배경 교체 중 두 번째 입력을 옮겼다. 첫 파일은 changed, 둘째 파일은 원래 바이트와 미기록 상태 유지. 입력 누락을 이름 충돌로 안내하던 문구를 수정했다. 첫 파일을 휴지통으로 보냈다가 교체본으로 복원하면 다시 changed다.|

## 실행 및 재현

빌드 경고·오류 0건. Core 168건, App 114건, 일반 환경의 로컬 파이프 2건으로 **284건 통과**했다. 여기에 포함된 R04 신규 단언은 Core 6건과 App 8건이다. Skia로 App 8건을 반복 실행해 통과했고 좁은 화면·인물·교체 확인창을 렌더링해 확인했다. 사용처는 화면 시험에서 FakeScripts로, 휴지통은 임시 경로로 파일을 옮기는 FakeBin으로 격리했다.

```powershell
dotnet build KedStoryAssets.sln -c Release --no-restore -m:1 -p:UseSharedCompilation=false
dotnet test KedStoryAssets.sln -c Release --no-build -m:1 --filter "FullyQualifiedName~OriginTests|FullyQualifiedName~OriginWindowTests"
$env:SA_RENDER_DIR = Join-Path $PWD artifacts/R04-render
dotnet test tests/Sa.App.Tests -c Release --no-build -m:1 --filter FullyQualifiedName~OriginWindowTests
```

전체 회귀 실행에는 기존 L08·R03 선택 검사도 켰다. 다음은 새 PowerShell 세션에서 실행한다.

```powershell
$env:KED_R03_REPOS = (Resolve-Path ..).Path
$env:KED_R03_FIXTURES = (Resolve-Path ../ked-launcher/docs/R03/fixtures).Path
$env:L08_CLASSIC = (Resolve-Path ../ked-launcher/docs/L08/fixtures/classic).Path
$env:L08_ST = (Resolve-Path ../ked-story-tools/artifacts/R03/cli/st.exe).Path
dotnet test KedStoryAssets.sln -c Release --no-restore -m:1 -p:UseSharedCompilation=false --filter "FullyQualifiedName!~OriginAudit&FullyQualifiedName!~WorkspaceWireTests&FullyQualifiedName!~WorkspaceKeepsSharedKeysCreditsAndSelectionAcrossReplacement"
dotnet test tests/Sa.App.Tests -c Release --no-build -m:1 --filter "FullyQualifiedName~WorkspaceWireTests|FullyQualifiedName~WorkspaceKeepsSharedKeysCreditsAndSelectionAcrossReplacement"
```

### R04-1 관찰과의 차이

이전 [Observe 기록](L09-R04-1-REPORT.ko.md)은 변경 전 결과다. 기존 [OriginAudit](../tests/Sa.App.Tests/OriginAudit.cs)은 새 판독 API와 표시 완료 시점에 맞춰 별도로 실행했다. 합성 v1 작품 15개를 처음 열고 별도 테스트 프로세스에서 다시 열었다. 두 번 모두 성공했으며 위 284건에 중복 집계하지 않았다. v1은 기준이 없어 복원해도 ‘기준 없음’이다. C06에서 시각과 StampOf가 그대로인 상태로 미리보기 지문 앞 16자리가 BD54F0E41B404690에서 D5B1E2676EF6B06A로 바뀌었고 재선택과 재시작 때 일치했다. v2의 changed/same 판정은 별도 D08 단언으로 확인했다.

```powershell
$env:SA_ORIGIN_AUDIT = Join-Path $PWD ("artifacts/R04-" + [guid]::NewGuid().ToString("N"))
$env:SA_RENDER_DIR = $env:SA_ORIGIN_AUDIT
$env:SA_ORIGIN_REOPEN = "0"
dotnet test tests/Sa.App.Tests -c Release --no-build -m:1 --filter FullyQualifiedName~OriginAudit
$env:SA_ORIGIN_REOPEN = "1"
dotnet test tests/Sa.App.Tests -c Release --no-build -m:1 --filter FullyQualifiedName~OriginAudit
```

## 빌드와 인계

구현 커밋에서 다시 빌드한 `src/Sa.App/bin/Release/net10.0/`의 SHA-256이다.

|파일|SHA-256|
|---|---|
|KedStoryAssets.exe|8285F60FC27308F99C9814D5E7F6B3FCFAB4121E3BF881CA9583CCC7634A6DFD|
|KedStoryAssets.dll|AF387D5324B51871ED6F7492E3A2424889A8C763C5A43966FCE96765E46E758D|
|Sa.Core.dll|584C96EA48A4E8C15B931E2EB57A97D5074E713EBF709AA32AED860BBA0FE73B|
|Ked.AssetKeys.dll|DDDF8B7461A3942EADA58F76D7F54BA0BA4B3AD30D648BF899905B12FFE33D38|

초기 화면 검사에서 같은 표정을 재선택했을 때 이전 기록 오류가 남아 갱신 경로를 수정했다. 첫 병렬 테스트 명령은 출력 없이 멈춰 종료하고 단일 MSBuild 노드로 재실행했다. 최종 실패는 없다.

D07의 장부 교체·재보관, D04 영수증 생성 및 배포 확인은 Launcher 담당이다. 실제 Launcher가 생성한 동일 작품의 왕복 편집은 R04-4, 보관함 없는 환경과 Used/All ZIP 및 Credits 대조는 후속 통합에서 진행한다. 이번 검증에는 별도 데스크톱 실행과 Windows 셸 휴지통을 포함하지 않았다. 단독 배포, 푸시, 릴리스는 하지 않았다.
