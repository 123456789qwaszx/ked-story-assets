# L09-R04-3~5 · Story Assets 최종 검증

**실제 Launcher v2 작품 왕복 통과.** Launcher가 준비한 한 작품에서 Assets로 배경과 표정 02를 교체했다. 직접 복사·재보관·재적용 뒤에도 최초 기준과 파일별 판정이 유지됐다. 배포 ZIP 두 개의 실제 파일과 Credits.txt도 일치했다.

|구분|dev 커밋|
|---|---|
|Assets 장부 판독·파일 비교·표시와 갱신|`09e8fd33d410ab5b7a93a2f3ef98ab1b1b4fb023`|
|Assets 편집 진입점·미리보기·보관함 없는 재판독 시험|`be57fc029d46af8e211b18985310c20b9304d9de`|
|Launcher가 READY.txt로 지정한 검증 빌드|`39e98e06755e2ae05e580658ae311a80da3c7e93`|

## 검증 결과

- Windows x64, PowerShell 7, .NET SDK 10.0.302, Release net10.0. 빌드 경고·오류 0건. 전체 회귀 Core 168건과 App 118건(일반 세션의 로컬 파이프 2건 포함) 통과. R04 집중 검사 Core 6건과 Skia 헤드리스 App 10건은 위 수량에 포함된다.
- C01·03~07·10·14·15, D01~06·08을 [Core](../tests/Sa.Core.Tests/OriginTests.cs)와 [화면](../tests/Sa.App.Tests/OriginWindowTests.cs)에서 검증했다. v1은 기준 없음, v2의 출처·조건 미기록과 손상은 각각 구별했다. 동일 항목 재선택 시 이전 오류가 남던 문제와 일괄 교체 중 입력 누락을 이름 충돌로 표시하던 문제를 수정했다.
- 공통 mixed에서 이미지 1개 변경·1개 추가·설정 변경을 구별했다. 설정만 저장·취소·다시 실행하면 PNG는 동일했다. 수정 시각과 크기가 같은 72바이트 PNG도 재선택 후 새 그림과 changed가 일치했고, 원본 복원 후 최초 그림과 same이 돌아왔다. 장부만 바꿔도 새 정보를 읽었다. R04-1 Observe는 v1 사본 15개로 별도 재실행해 C06 갱신을 확인했으며 단언 수에 합산하지 않았다.
- 독립 편집 시험에서 표식 없는 경로와 편집을 마친 사본의 재실행은 모두 종료 코드 1로 거부했다. 거부 전후 작품 파일 지문은 같았다.

## 실제 왕복

|단계|검사 결과|
|---|---|
|Launcher Prepare|로컬 마켓에서 수집한 v2 작품 생성. 배경·01은 Red, 02는 Blue. 초기 확인 필요 자료 0개.|
|Assets Edit|[OriginRoundTrip](../tests/Sa.App.Tests/OriginRoundTrip.cs)에서 실제 선택·교체 확인·반입 경로를 사용했다. 배경은 Blue, 02는 Red, 01은 Red 유지. 넓은 창과 좁은 창의 상태, 디코딩한 미리보기, 두 교체 직후의 장부 불변을 확인했다.|
|Launcher Verify|직접 복사와 재보관 후 재적용 모두 배경·02 changed, 01·설정 same. 배경 id 9cdaabe11bd1… / originId 168e67743499…, 인물 id 6e41afd338b7… / originId f7294f8dc394….|
|Assets 재판독|direct와 reapplied의 제작 명세·장부·관련 파일만 별도 임시 폴더에 복사했다. 보관함 없이 Core와 실제 헤드리스 선택 화면에서 동일한 결과를 확인했다.|
|배포|Used는 2개, All은 3개 확인 후 내보냈다. 두 ZIP에서 배경·표정 2개·설정 바이트가 작품과 일치했다. Credits.txt에 원본 기여·조건을 보존하고 배경과 02는 ‘변경 · 현재 이용 조건 미확정’, 01과 설정은 ‘원본 일치’로 표시했다. 미사용 spare.png와 미기록 표기는 All에만 있었다.|

**미해결 문제** — Assets 담당 범위에서 발견된 미해결 실패 없음. 사용처 응답과 휴지통은 FakeScripts·FakeBin으로 격리했다. Launcher의 시작 프로그램과 Player도 시험 대역이다. 실제 Player 구동, Windows 셸 휴지통, 데스크톱 수동 조작은 검증하지 않았다. Assets는 장부와 영수증을 쓰지 않는다. D07과 별도 왕복 성공은 [Launcher 보고서](../../ked-launcher/docs/L09-R04-3-REPORT.ko.md)에서 확인했다.

## 재현과 근거

로컬 `artifacts/R04/READY.txt`에 실행 방법을 남겼다. [Edit.ps1 원본](../tests/Sa.App.Tests/Edit.ps1)은 커밋했고 로컬 진입점은 같은 파일의 사본이다. 새 환경에서는 두 저장소의 검증 빌드를 준비한 후 Assets 루트에서 실행한다.

```powershell
$ErrorActionPreference = 'Stop'
dotnet build KedStoryAssets.sln -c Release -m:1 -p:UseSharedCompilation=false
New-Item -ItemType Directory -Force artifacts/R04 | Out-Null
Copy-Item tests/Sa.App.Tests/Edit.ps1 artifacts/R04/Edit.ps1
$env:SA_RENDER_DIR = Join-Path $PWD artifacts/R04/render
dotnet test KedStoryAssets.sln -c Release --no-build -m:1 --filter "FullyQualifiedName~OriginTests|FullyQualifiedName~OriginWindowTests"
$root = Join-Path $PWD ('artifacts/R04/roundtrip-' + [guid]::NewGuid().ToString('N'))
& ../ked-launcher/artifacts/R04/Prepare.ps1 -Root $root
& ./artifacts/R04/Edit.ps1 -Root $root
& ../ked-launcher/artifacts/R04/Verify.ps1 -Root $root
$env:SA_R04_REVIEW_ROOT = $root
try {
    dotnet vstest tests/Sa.App.Tests/bin/Release/net10.0/Sa.App.Tests.dll '--TestCaseFilter:FullyQualifiedName=Sa.App.Tests.OriginWindowTests.ReadReappliedWithoutLibrary'
    if ($LASTEXITCODE -ne 0) { throw 'Assets readback failed' }
} finally { $env:SA_R04_REVIEW_ROOT = $null }
```

로컬 결과는 `artifacts/R04/roundtrip-3d9c21dc44624308b9729fbb18b947e4/`와 같은 이름의 `.log`, 전체 회귀 로그는 `artifacts/R04/regression.log`에 있다. 아래 지문은 왕복 검증 커밋에서 사용한 빌드와 이 실행의 산출물 기준이다.

|파일|SHA-256|
|---|---|
|src/Sa.App/bin/Release/net10.0/KedStoryAssets.exe|975E9FED19223D3499932698B5B7B0D1FEFF5823B3434C86B3A97C0B15EE035F|
|tests/Sa.App.Tests/bin/Release/net10.0/Sa.App.Tests.dll|28FF49C319D9B48D27316BF270AC417228F1A480209A94F4F188297746FDA14F|
|project/ked-sources.json 편집 전후|5686B622C96D7E8CD63AE6C9DA16DE0AF81A01FB17ED783F557CC4F9F4E0FB99|
|direct 및 reapplied의 ked-sources.json|F67C2E995F6965BEA4438ED512FC76B61C9EDFC91602328A08807A8B95818A63|
|Used.zip|DDB9007BD4C22FAE1563BFA67ED5E56FA657BF349207558C4A612F9763A980D2|
|All.zip|D5B201AD8370FBFC03B2FCE88E1643CB978E3777CC23DFDA79E3D5D345432217|
