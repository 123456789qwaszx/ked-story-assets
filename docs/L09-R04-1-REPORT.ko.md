# L09-R04-1 · Story Assets 출처와 이용 조건 조사

**경로가 남으면 이전 조건도 남는다.** 배경을 다른 PNG로 교체하거나 인물 폴더에 새 표정을 추가해도 같은 패키지 정보가 표시됐다. 원본을 복원하면 바이트는 돌아왔으나 화면은 교체 전·후·복원을 구별하지 못했다. 따라서 현재 표시는 경로에 연결된 과거 기록으로만 해석할 수 있다.

## 범위와 재현

- `ked-story-assets` dev 기준 `87a3737e38136d4162361165bf3ca0853b594b07`, 시작 시 작업 트리 깨끗함. 제품 코드와 규격은 그대로 뒀다. 공통 자료는 `../ked-story-tools/artifacts/R04/`에서 읽었다.
- Windows, .NET SDK 10.0.302, Release net10.0을 다시 빌드했다. 테스트 출력의 SHA-256은 `KedStoryAssets.dll` 15315A3C4D1D7788AC8F058A04354479C3DBE8CB75305BF66AC581C625598BA4, `Sa.Core.dll` 6BB2AE5F921BFD7C45AD83DB0FF03CE09D0DAE99670245D69DE831C405C253C0이다.
- [OriginAudit.cs](../tests/Sa.App.Tests/OriginAudit.cs)의 Prepare가 사례마다 새 임시 작품을 만들었다. **합성한** `ked-sources/1`의 credits는 field.png, gate.png의 정확한 대상과 mina 폴더를 가리킨다. ID는 각각 a, b, c를 64회 반복했다. 제목은 대상 끝 이름, 창작자는 작가, 조건은 출처 표시다. 마켓에서 받은 패키지나 Launcher가 생성한 장부가 아니다.
- 아래의 원본은 최초 생성 바이트, 사본은 작업 대상 및 작품 밖에서 가져온 시험 PNG를 뜻한다. 기존 개인 자료·실제 보관함·마켓을 사용하지 않았다. 재보관본, 작품 간 복사, 배포 문구 및 ZIP은 Launcher 담당으로 여기서는 만들거나 검증하지 않았다.
- [HeadlessUi](../tests/Sa.App.Tests/HeadlessUi.cs)에서 실제 Avalonia MainWindow와 Skia를 사용했다. 화면 동작은 에디터의 선택·드롭·확정 진입점으로 실행했다. 보이는 TextBlock과 ToolTip 속성, 미리보기 비트맵을 읽었다. 실데스크톱의 포인터 호버나 Workbench를 조작한 시험은 아니다. Core는 같은 경로로 AssetOrigin.Describe를 직접 호출하고 파일을 별도로 해시했다.
- 사용처는 성공·빈 목록인 FakeScripts, 휴지통은 [FakeBin](../tests/Sa.Core.Tests/TestSupport.cs)으로 격리했다. 실제 파일은 작품 밖으로 이동했다. 복원은 옮겨 둔 파일을 원래 경로에 되돌리고 Reload했다. Windows 셸의 복원·이름 충돌 정책은 확인하지 않았다.

저장소 루트의 새 PowerShell 세션에서 실행한다. 첫 실행은 존재하지 않는 폴더를 요구한다. 두 번째는 같은 사본들을 새 테스트 호스트에서 연다.

```powershell
$env:SA_ORIGIN_AUDIT = Join-Path $PWD ("artifacts/R04-" + [guid]::NewGuid().ToString("N"))
$env:SA_RENDER_DIR = $env:SA_ORIGIN_AUDIT
$env:SA_ORIGIN_REOPEN = "0"
dotnet test tests/Sa.App.Tests -c Release --no-restore -m:1 -p:UseSharedCompilation=false --filter FullyQualifiedName~OriginAudit
$env:SA_ORIGIN_REOPEN = "1"
dotnet test tests/Sa.App.Tests -c Release --no-build --filter FullyQualifiedName~OriginAudit
Get-Content "$env:SA_ORIGIN_AUDIT/first.log", "$env:SA_ORIGIN_AUDIT/again.log" -Encoding utf8
```

기존 복원된 의존성을 사용했다. 두 명령 모두 1건 통과했다. 이는 관찰 절차의 성공이다. 현재 결함을 테스트 기대값으로 지정하지 않았다. 9개 ID, 15개 독립 작품의 최종 파일 목록·크기·SHA-256과 소형 화면 툴팁을 두 로그에서 대조해 모두 일치했다. 각 작품의 제작 명세와 출처 파일은 조작 전후 동일했고 없는 출처 파일은 생기지 않았다.

## 실행 결과

일반 상세 화면에서 선택 시와 교체 확정 직후 보이는 본문에 ‘패키지 출처’는 없었다. 소형 화면에서 선택한 파일 이름의 **툴팁**에 경로, 아래 출처 문구, ‘도구 미리보기 · 게임 반영은 다시 재생해서 확인하세요.’가 표시됐다. 교체를 선택하면 확인창에 기존 출처와 함께 **‘교체 파일의 이용 조건과 공유 사용처를 확인하세요.’**가 나왔다. 아래 표의 ‘경고’는 이 문장을 뜻한다.

- F, G, M은 각각 `패키지 출처 · 작가 · field.png · 출처 표시`, `패키지 출처 · 작가 · gate.png · 출처 표시`, `패키지 출처 · 작가 · mina · 출처 표시`다.
- ‘직후’는 변경 후 소형 화면으로 전환한 결과다. ‘재선택’은 다른 그림을 거쳐 해당 항목을 다시 열거나 목록을 다시 순회한 결과다. 파일 기호는 아래 지문 표와 연결된다. 근거 번호는 다음 절의 함수 경로다.

|사례·입력과 조작|이전 표시·확인창|직후와 실제 파일|재선택 / 새 프로세스|논의안과 차이·근거|
|---|---|---|---|---|
|C01 배경 그대로 열기|F, G. 교체 없음|A, G0 그대로|F, G / 동일|조건은 있으나 일치 판독 없음 ①|
|C03 같은 이름 field.png 교체|F + 경고|‘배경 1개 가져옴’, F 유지. A → B, 휴지통 A|F / F|다른 내용에도 이전 조건 표시 ①②|
|C04 mina의 02만 교체|01·02 모두 M, 02에 M + 경고|‘mina의 의상 a 1개 가져옴’, 02는 Q → B, 휴지통 Q. 01은 P, 설정 S 유지|두 표정 M / 동일|인물 전체의 변경 요약은 없고 폴더 직접 조회도 M. 부분 교체 구별 불가 ①②|
|C05 배율 0.5 → 0.7 저장|두 표정 M, 교체 경고 없음|Written. 변경 파일은 **assets/portraits/mina/character.json 하나** S → T. offset [0, 200], P·Q 유지|두 표정 M / 동일|이미지 표기는 유지하지만 설정 차이는 표시하지 않음 ①③|
|C06 외부에서 field.png 색 변경 후 수정 시각 복원|F, 앱 경고 없음|A → E. 둘 다 1,135바이트, UTC 수정 시각과 StampOf 동일. ReloadIfChanged 뒤 F|F / F|재선택해도 이전 미리보기. 재실행 때만 새 이미지 ①④|
|C07 교체한 B를 별도로 옮기고 원본 A 복원|F + 경고|A → B → A, 교체 직후와 복원 후 모두 F|교체 중 F, 복원 후 F / F|원본 바이트 일치는 외부 비교로만 확인. 변경·복원 이력 없음 ①②⑤|
|C10 출처 예외 6종에서 같은 배경 교체|아래 표의 각 문구 + 경고|전부 ‘배경 1개 가져옴’, A → B, 휴지통 A|각 문구 유지 / 동일|로컬 교체는 모두 가능. 기록 검증 수준 차이 ①②|
|C14 두 배경 교체 선택 후 gate 입력만 다른 이름으로 이동|F와 G 각각 경고|field A → B, gate G0 유지. 휴지통 A. 이어 field 삭제 후 B 복원|삭제 중 field 선택 불가, 복원 F·G / F·G|성공과 실패 구분은 있으나 두 출처 그대로. 복원한 것은 교체본 B ①②⑤|
|C15 추가 사본에서 a/03.png 신규 가져오기|01·02 M, 추가 경고 없음|03에 B 생성 즉시 M, P·Q·S 유지|세 표정 M / 동일|신규 그림에도 폴더 조건 표시 ①②|
|C15 삭제 사본에서 a/02.png만 휴지통 이동|01·02 M, 삭제 확인|Q만 휴지통, P·S 유지. 02 선택 불가|01 M, 02 없음 / 동일|남은 표정에는 누락 요약 없음 ①⑤|

### C10 · field 대상 표시와 출처 파일 지문

|입력|교체 전·후 출처 문구|ked-sources.json SHA-256 앞 16자리|
|---|---|---|
|장부 없음|패키지 출처 미기록|없음|
|정상 JSON에서 field 대상만 없음|패키지 출처 미기록|4D968C885DDA0F48|
|JSON을 여는 중괄호 한 글자만 기록|패키지 출처 미확인|021FB596DB81E6D0|
|field 대상 두 건|패키지 출처 미확인|DA0DE1853E38EA8D|
|source가 null|패키지 출처 미확인|92160360F7884D5D|
|id가 bad인 항목|F|1650E5F9B1F3F2EF|

C10은 장부 부재와 파싱 오류를 다른 문구로 표시했다. 다만 중복·정보 없음·손상의 이유는 구별되지 않았고, ID가 잘못되어도 조건을 표시했다. 미기록은 기록을 찾지 못했다는 뜻이며 이용 조건이 없음을 뜻하지 않는다.

### C06·C14·C15 추가 관찰

- C06은 192×108 PNG의 빨강 채널을 127에서 1로 바꿨다. 소형 미리보기 비트맵을 PNG로 다시 인코딩한 SHA-256 앞 16자리는 변경 전·직후·재선택 모두 `BD54F0E41B404690`, 재실행 후 `D5B1E2676EF6B06A`였다. 대조군 gate는 `710E580E24016D05`로 유지됐다. 디스크의 PNG 지문과 구별했다.
- C14의 실제 출력은 ‘배경 1개 가져옴 · 1개 실패 (gate.png — 같은 이름의 파일이 그 사이에 생겼다 — 덮지 않았다)’였다. 계획 뒤 **입력**을 이동했는데 기존 **목적지**가 존재해 이름 충돌 문구가 나왔다. 먼저 성공한 field는 유지됐다. ‘휴지통으로 보냈다 — assets/backgrounds/field.png’ 이후 휴지통에는 A와 B가 모두 있었고 B만 복원했다.
- C14와 C15에서 사라진 경로를 Core에 직접 넘기면 여전히 F 또는 M이다. 추가 전 존재하지 않던 03도 Core에서는 M이다. 실제 UI에서는 OpenAsset이 실패해 해당 항목의 툴팁 자체가 없었다.

### 파일 지문

경로는 작품 기준이다. 배경은 `assets/backgrounds/`, 표정은 `assets/portraits/mina/a/` 아래다. B는 같은 생성 바이트를 독립 사본에서 다른 이름으로 사용했다.

|기호·파일|바이트|SHA-256|
|---|---:|---|
|A field.png 최초|1135|CEF415AA8B61B50C9772E6AB1EE6B07BD9DCBD340125CCB935CB8F3C2BDB53F1|
|B 240×150 교체·추가용 PNG|2171|40D2B88DBB89147DA6D3031614DB2CEAC2E265B9D6BF6B56B0039C541E81ED42|
|E field.png 외부 편집|1135|6B81CA7A4D8223F2A89A87D0BE1C844391883389B8D315BB47A3E7AC1D6B80D1|
|G0 gate.png|1056|804FD3EB49DE70CD68364F4D1C65CCDDD12500AE189ACA41E83EE65BC22FA545|
|P 01.png|1768|5588BE2F76F7C337C14827723AF26077EE5AE22C390D01EB82C451F663EA6742|
|Q 02.png|1724|9AC43759F4BD060BF8F22D6CF2100ED26FBA57CFF183A5A829B1CEBA9D45C46E|
|S character.json 최초|65|84987C3F33CDF78884E4B6B85F68DD77F9C919DD305CD5F6C4702AC8D46FE85D|
|T character.json 저장 후|72|1C492183B91E8C61CED1C1FB93A83AB58751759C8BD0AAF144C21D1701EBF228|
|기본 ked-sources.json|642|DF6A3838D2BC781DFD537EB36ECEDB0FD0872DB915AFD6320F1052F49EF22ED0|

## 정적 확인 · 사례별 근거

1. **① 조회와 표시** — [AssetOrigin.Describe](../src/Sa.Core/AssetOrigin.cs)에서 상대 경로의 정확한 일치 또는 `target + "/"` 접두사 일치를 대소문자 구별로 찾는다. 깊이가 여러 단계여도 된다. 두 건이 맞으면 우선순위를 정하지 않고 미확인이다. 파일 내용·존재·패키지 ID는 검사하지 않는다. 장부가 링크이거나 8 MiB를 초과하면 미확인이다. [OpenAsset](../src/Sa.App/MainWindow.Links.cs)은 목록과 파일 존재를 확인한다. [CompactBrowser.Preview](../src/Sa.App/MainWindow.Compact.cs)는 선택한 항목의 ToolTip에만 출처를 넣는다.
2. **② 반입** — [ShowIntake·ConfirmIntake](../src/Sa.App/MainWindow.Intake.cs)는 교체를 선택한 기존 파일마다 Describe를 호출하고 적용 뒤 결과를 요약해 Reload한다. [AssetIntake.Apply·Place](../src/Sa.Core/AssetIntake.cs)는 항목별로 처리한다. 입력을 임시 복사한 뒤 기존 파일을 백업하고 휴지통으로 보내고 새 파일을 이동한다. 이동 실패 시 기존 경로가 비었으면 백업 복원을 시도한다. C14에서 시험한 실패는 백업 전이다. 예외 처리에서 목적지 존재 여부로 충돌 문구를 고른다.
3. **③ 설정** — [SetEditorNumber·FlushCharacterEdit](../src/Sa.App/MainWindow.CharacterEdit.cs)에서 [CharacterFile.Write·Commit](../src/Sa.Core/CharacterFileWrite.cs)으로 설정만 저장한다. 추가 쓰기 경로로 Assets의 [실행 취소·다시 실행](../src/Sa.App/MainWindow.History.cs)은 CharacterFile.Restore를 거쳐 설정을 쓰거나 첫 저장 파일을 휴지통으로 보낸다. AssetIntake.CreateCharacter도 이미지와 최초 설정을 쓴다. 이 두 경로는 정적 확인만 했다.
4. **④ 갱신** — [ReloadIfChanged](../src/Sa.App/MainWindow.cs)가 비교하는 [AssetLibrary.StampOf](../src/Sa.Core/AssetLibrary.cs)는 assets 아래의 경로·크기·UTC 수정 시각을 사용한다. 장부는 감시 목록에 없다. [Thumbnails.Create](../src/Sa.App/Thumbnails.cs)의 키도 파일 경로·크기·수정 시각·요청 픽셀 수다. C06에서는 이 값들이 모두 같았다.
5. **⑤ 삭제** — [ConfirmRemoval](../src/Sa.App/MainWindow.Intake.cs)은 사용처 확인과 스냅샷·존재 검사를 거쳐 [AssetRemoval.Remove](../src/Sa.Core/AssetRemoval.cs)로 IOutside.Trash를 호출한다. 출처 판독 결과는 이 허용 조건에 없다. 실제 사용처가 불완전한 경우의 삭제는 이번 시험에서 제외했다.

제품 src에서 `ked-sources.json`을 쓰는 경로는 발견하지 못했다. [PlayerLink](../src/Sa.Core/PlayerLink.cs)의 `.ked/player-request.json`은 플레이어 제어용이다. [즐겨찾기](../src/Sa.App/MainWindow.Favorites.cs)와 [독립 실행 위치 등록](../src/Sa.App/StandaloneWindow.cs)은 작품 자료 밖에 쓴다.

## R04-2에 전달할 제안

- **표시를 두 줄로 분리한다.** 첫 줄은 ‘가져올 때 기록 · 작가 · 제목 · 출처 표시’, 다음 줄은 ‘현재 파일 · 원본 일치 / 변경됨 / 추가됨 / 누락 / 비교 불가’ 중 해당 상태다. 교체 전에는 ‘기존 기록입니다. 새 파일의 이용 조건을 확인하세요.’를 붙인다. 인물은 ‘이미지 1개 변경 · 설정 동일’처럼 항목별 결과를 합산한다. 기록 미존재는 ‘출처 미기록’, 손상·중복은 ‘기록 확인 불가 · 손상/중복’, 유효한 기록에 조건만 없으면 ‘조건 미기록’으로 나눈다.
- **Launcher가 제공할 읽기 정보**는 원본 패키지 ID, 당시 제목·창작자·조건, 실제 배정 대상, 패키지 내부 경로와 작품 상대 경로 대응, 파일별 기준 크기·SHA-256, 기준 목록의 완전성 및 기록 판독 오류다. 이 정보가 작품에 있어야 보관함 없이도 복원과 신규 파일을 구분할 수 있다. 기준이 없는 기존 작품은 현재 바이트를 원본으로 삼지 않는다.
- **Assets가 확인할 사실**은 현재 경로와 존재 여부, 읽기 성공 여부, 현재 크기·지문, 작업별 실제 성공·실패다. 기준 목록이 완전할 때만 추가·누락을 확정한다. 복원 후 기준 지문이 같으면 ‘현재 원본 일치’까지 알 수 있다. 중간 편집 이력, 저작자 변경, 이용 허락 여부는 내용 비교로 확정할 수 없다. 재보관·배포 직전에는 Launcher가 다시 검사한다. 차단 정책은 R04-2 결정 사항이다.
- **목록 비용과 갱신** — 지금은 선택하거나 교체 행을 다시 그릴 때마다 장부를 열어 JSON을 파싱하고 순회한다. 장부 B바이트, 교체 k건이면 한 번 다시 그리는 데 최대 k×B바이트를 읽는다. 전체 목록에 그대로 확장하지 않는다. 작품별로 장부를 한 번 읽고 대상별로 색인해 상위 경로와 중복을 함께 조회한다. 선택·교체 대상부터 백그라운드에서 비교하고 오래된 요청 결과는 버린다. 장부·자료 변경 알림, 반입 결과, 설정 저장과 취소, 삭제·복원, 재열기·명시적 새로 고침 때 관련 항목과 폴더 요약·미리보기를 함께 무효화한다. C06처럼 메타데이터가 같아도 재선택이나 최종 작업 때 실제 바이트를 다시 읽는다. 대량 작품의 시간·메모리는 측정하지 않았다.

이번 단계에서 새 포맷, 장부 쓰기, Launcher 실행 의존성, 이용 조건 정책은 도입하지 않았다.
