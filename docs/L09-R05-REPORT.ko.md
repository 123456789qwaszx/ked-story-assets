# L09-R05 · 견본의 첫 배경 교체

Story Assets · dev · 구현 `5d6b85b` · Launcher `e281532`와 공동 검증

## 사용자 동작

기존 좁은 창에서는 자료를 찾은 뒤 넓게 전환해야 교체할 수 있었다. 이제 두 창에서 선택한 배경·그림·개별 표정 PNG 또는 WAV의 **교체…**를 누르거나 선택 항목이나 미리보기에 한 파일을 놓는다. 넓은 창의 추가 영역은 그대로 둔다.

현재 파일과 새 파일을 비교하고 유지할 경로, 출처, 사용처와 휴지통 안내를 확인한다. 그림은 미리보기와 크기, WAV는 길이와 형식을 표시한다. 취소하거나 Esc를 누르면 돌아간다. **교체하기**는 원래 키와 경로를 유지하며 기존 반입·휴지통·실패 복구 경로를 사용한다. 완료 시 같은 선택에서 그림과 사용처를 갱신하고 게임에서 같은 장면을 다시 재생하도록 안내한다.

## 실제 공동 검증

1. 이 저장소의 `artifacts/R05/run/KedLauncher.exe`에서 **새 프로젝트 → Classic 0.7.2 → 견본으로 시작 → 만들고 열기**로 `artifacts/R05/work/R05Summer`를 만들었다. Workbench와 실제 Player에서 **처음부터**를 눌러 `summer_frequency_01_booth`의 `line:sf01_001`을 확인했다.
2. Workbench **리소스 → 배경 → booth_listen.png → 교체…**에서 Windows 파일 선택기로 `work/sunset.png`를 골랐다. 이 파일은 사본의 evening.png를 다른 이름으로 복사한 것이다. 확인창에서 같은 대사 사용처를 확인한 뒤 교체했다.
3. Player **메뉴 → 타이틀로 → 처음부터**로 돌아갔다. 같은 서하 대사와 줄 ID에서 낮 방송실이 밤 방송실로 바뀌었다. 최종 빌드로 새 사본 `R05Final`에서 생성부터 재생까지 반복해 같은 결과를 얻었다.
4. 설치 견본 23개 파일의 SHA-256은 모두 유지됐다. R05Summer에서 읽을 수 있던 27개 중 바뀐 것은 대상 PNG와 실행 로그뿐이었다. 실행 중 잠긴 player.lock은 제외했다. R05Final과 설치 견본의 공통 파일 23개를 대조해 대상 PNG만 다름을 확인했다.

## 빌드와 화면

- Release 실행 파일은 `src/Sa.App/bin/Release/net10.0/KedStoryAssets.exe`다. 격리 묶음은 Launcher 측 R05 실행본에서 필요한 Windows x64 파일과 Classic을 이 저장소로 복사하고 로컬 Assets 빌드를 배치했다. Launcher와 Kl.Core의 DLL 해시는 Launcher Release와 각각 일치했다. 최종 KedStoryAssets.dll SHA-256은 `B34DE08A649102BC2FF4BC138F29B6AE179600C4F46FEA4102E97EAC3340986D`다.
- 아래 파일은 로컬 `artifacts/R05/shots/`에 있다. 실행 묶음, 작품, 캡처는 Git에 포함하지 않았다.

|환경|캡처|
|---|---|
|실제 Player와 Workbench, 1920×1080 데스크톱|R05-title.png, R05-final-first.png, R05-final-after.png|
|실제 Assets 320×760|R05-final-live.png, R05-final-replaced.png|
|Avalonia Skia 280×420과 1180×760|R05-minimum.png, R05-minimum-done.png, R05-wide.png|
|Avalonia Skia 320×760|R05-classic-compare.png, R05-cycle-compare.png, R05-audio.png|

## 검사 결과와 범위

- Release 회귀 검사 289건 통과. Core 168건, App 119건, 사용자 로컬 파이프를 쓰는 Workbench 2건이다. R04의 OriginWindowTests와 OriginRoundTrip을 포함했다. 별도 조사용 OriginAudit과 구형 조합 패키지 ComposeInspectAndNavigate는 제외했다.
- 위 검사 중 R05 7건은 Skia로도 다시 통과했다. 좁은 창과 넓은 창의 선택 버튼과 드롭 이벤트, 여러 파일 거절, 같은 경로, 손상된 PNG, 취소, 읽기 전용, 확인 중 입력 변경, 프로젝트 전환, 표정 한 개와 WAV 교체, 선택·크기·키 보존을 검사했다. 드롭은 Avalonia 이벤트로 검증했다.
- START.ko.md에 지정된 두 ZIP의 SHA-256을 압축 해제 전과 검사 후 대조했다. Classic Long/final의 booth_listen과 Cycle R03의 harbor를 각각 임시 사본에서 교체했다. 실제 st로 사용처를 읽고 다시 연 미리보기와 대상 외 모든 파일의 SHA-256을 확인했다. 재실행 시 SA_R05_PACKAGES를 GitHub 상위 폴더, SA_RENDER_DIR을 캡처 폴더로 정하고 `dotnet test tests/Sa.App.Tests -c Release --filter FullyQualifiedName~R05_`를 실행한다.
- 담당 범위에서 미해결 실패는 없다. 실제 교체 후 Player 재생은 Classic에서 확인했다. Cycle은 Assets 사본 교체와 재열기까지 확인했다. 로컬 디스크 여유 공간이 작아 추가 설치 전 확인이 필요하다. 다른 저장소나 개인 작품을 수정하지 않았고 푸시·릴리스하지 않았다.
