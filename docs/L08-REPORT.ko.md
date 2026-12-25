# L08 저장소별 완료 보고 · ked-story-assets

- `dev` · 기준 `0659655b38e1950cdb4c82e7cedee7e4cbbfda0e` · 공통 자료 L08-4A~D 규격 1.0 (2026-12-25)
- 구현과 회귀 테스트를 `82144edde6e832cb23959921b03fb03812e9d02e`에 커밋했다. 이 문서는 별도 커밋이다. 릴리스와 버전 변경, 원격 푸시는 하지 않았다.
- 시작 시 로컬 변경은 없었다. 공통 견본은 복사본에서만 수정했다. 다른 저장소의 소스와 공통 자료는 변경하지 않았다.

## 범위와 변경 파일

- `src/Sa.Core/`의 AssetProject, AssetLibrary, ScriptMatch, AssetUsage, AssetChecks, AssetRemoval, Outside, PlayerLink를 변경했다. 제작 명세 검증, 루트와 재생 파일 지문 비교, 사용처 판독, 미사용 판정, 인물 확인 요청을 담당한다.
- `src/Sa.App/`의 App.axaml.cs, MainWindow.cs 및 Check, Intake, Links, Pictures, Silver, Sounds 부분 클래스, StudioModule, WorkspaceWire를 변경했다. 조회 중에는 이전 결과를 비우고 작품 전환 시 삭제 확인을 취소한다. 연출 도구에는 고정된 폴더와 줄 ID를 전달한다.
- `tests/Sa.App.Tests/L08Tests.cs`를 추가하고 두 테스트 프로젝트의 기존 견본과 기대값을 갱신했다. README.md, CLAUDE.md, docs/PLAN.md, release.json에 현재 계약을 반영했다. 전체 37개 파일은 `git show --name-only 82144ed`로 확인할 수 있다.
- 상위 폴더 탐색, `stories/<name>`, `game/story/<name>`, 사용처의 story 필드를 제거했다. src에서 구형 경로와 `--story`, `--target-story`, `--target-id`, 1판 명세와 CLI 형식은 검색되지 않았다. 옛 표기는 거부 회귀 테스트와 docs/PLAN.md의 과거 구현 기록에만 남겼다. 도구 이름과 Chapter, Episode, 대사 ID는 유지했다.

## 검증

Windows · PowerShell 7.6.9 · .NET SDK 10.0.302 · Release · net10.0. 경로는 Assets 루트 기준이다.

| 검증 항목 | 입력·명령 및 환경 | 기대 결과 | 실제 결과와 증거 | 판정 |
|---|---|---|---|---|
| 공통 자료 검사 | `pwsh -NoProfile -File ../ked-launcher/docs/L08/Test-L08.ps1` | 종료 0 | PASS L08-4C, CLI 17, display 9, empty, dialogue 1장 1줄, classic 2장 2줄, cycle 8장 11줄 | 통과 |
| 빌드와 회귀 | `dotnet build KedStoryAssets.sln -c Release --no-restore -m:1` 및 같은 옵션의 `dotnet test` | 빌드 및 기존 검사 성공 | 일반 환경에서 Core 159, App 103 통과. 환경 변수가 필요한 실물 검사 1개는 아래 별도 실행에서 통과 | 통과 |
| 새 계약 | 아래 L08Tests, AssetProjectTests, ScriptMatchTests | 제작 루트만 열고 응답 및 작품별 결과 분리 | 중복 키, 1판, 배포본, 다른 루트, 장면과 파일 불일치 거부. 크기와 시각이 같은 목차·진행·Yarn 변경 감지. 두 프로젝트의 같은 키와 진행 중인 삭제 확인 분리 | 통과 |
| 손상·실패·복구 | classic 사본의 st.txt 제거 후 복구, Yarn 삭제, 부분 실패 응답 | 미사용 오판 및 삭제 차단 | 확인 대기 중 원본 유지. 경로 복구 후 누락된 배경의 위치 확인. Yarn 손상 시 미사용 표시 해제 | 통과 |
| Tools 실물 CLI | Debug st.exe와 실제 PNG field, unused | field만 참조, 삭제 경고 | `z_depart_room · game/script/z_depart_room.yarn · 줄 demo_001 (bg_spawn)`, ‘그래도 휴지통으로’ 표시. unused만 미사용 | 통과 |
| 연출 열기와 Player | Avalonia Headless, FakeOutside, PlayerLinkTests | 연출 경로·줄과 stand 요청 확인 | `story/staging` 및 `--line demo_001` 전달 대상 확인. 최초 `--ked-launch stand`, 후속 `.ked/player-request.json` 형식 검사 | 통과 |
| 제품 창과 패키지 | 실제 Workbench, St.App, Unity Player, 배포 ZIP | 실제 창 전환과 해당 줄 선택, 인물 확인 | 테스트에서는 외부 실행 경계를 대체했다. 패키지와 실물 세션을 사용하지 않았다 | 미실행 |

샌드박스에서 로컬 파이프 테스트 2건의 응답이 없어 일반 환경에서 재검사했다. 두 건 모두 통과했다. 실물 CLI는 샌드박스에서 별도로 실행했다. st의 사용자별 위치 등록에 쓰기 제한 경고가 있었으나 임시 st.txt로 조회한 사용처와 종료 코드는 정상이었다. 두 실행의 중복을 제외하면 Core 159개와 App 104개 모두 통과했다.

## 인계 사항

Workbench는 Assets에 제작 프로젝트 루트를 전달한다. `st assets <루트> --json --utf8`의 `st-assets/2`에서 루트 일치와 성공, 전체 목록을 확인한다. CLI가 없으면 런처에서 Story Tools를 설치하도록 안내한다. 구형 출력, 실패, 일부 미검사, 응답 중 파일 변경은 사용처 미확인으로 취급하고 휴지통 이동을 보류한다. 재설치 후 새로 고침한다. 연출 폴더가 없으면 생성하지 않고 경로를 안내한다.

### 재현

```powershell
$env:L08_CLASSIC = (Resolve-Path ../ked-launcher/docs/L08/fixtures/classic).Path
$env:L08_ST = (Resolve-Path ../ked-story-tools/src/St.Cli/bin/Debug/net10.0/st.exe).Path
dotnet test tests/Sa.App.Tests -c Release --no-restore -m:1 --filter FullyQualifiedName~L08Tests
```

한글과 공백을 포함한 임시 사본의 z_depart_room.yarn에 `<<at in bg_spawn bg field>>`를 넣는다. 실제 사용처 조회와 삭제 확인을 위해 재생본만 수정하는 시험이며 저장·재합성 검증에는 이 사본을 사용하지 않는다. 다음 통합 단계에서는 같은 줄을 실제 St.App 창에서 선택하는지, Workbench가 전달한 프로젝트에서만 열리는지 확인해야 한다. K05 모듈용 외부 계약과 실물 게임 실행은 검증하지 않았다.

### 로컬 빌드 SHA-256

Assets 버전은 0.0.0+82144ed다. 구현 커밋 직후 다시 빌드한 결과로 경고 0개, 오류 0개다. 아래 Tools 파일은 기존 로컬 Debug 빌드를 읽기만 했다.

| 파일 | SHA-256 |
|---|---|
| src/Sa.App/bin/Release/net10.0/KedStoryAssets.exe | `e441a0fedfec52516eea530b6df79986167aaa4e8648ca4dbe300cdd257259db` |
| src/Sa.App/bin/Release/net10.0/KedStoryAssets.dll | `78b38c586648fcc2ca43a97cfc65c56b9a695143e93da7535b92cc3322b1aa4e` |
| src/Sa.Core/bin/Release/net10.0/Sa.Core.dll | `b425a0620d89834a73e3ed4166a3f45b79eec66d028fd0e9efa34a398536f662` |
| ../ked-story-tools/src/St.Cli/bin/Debug/net10.0/st.exe | `2aa149fb942980b5536305c51dc9518dd0a5d7523afb094b6b05d027764c74e0` |
| ../ked-story-tools/src/St.Cli/bin/Debug/net10.0/St.Authoring.dll | `5e4b772d24fded68f331880918ceacbc02b3134f4d2f4d0eaa20d92865bd5958` |
