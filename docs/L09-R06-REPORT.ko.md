# L09-R06 · 좁은 자료 창에서 여러 파일 추가

Story Assets · dev · 구현 `058c22b` · Launcher `258ab9a` 전달본과 확인

## 사용자 동작

기존에는 좁은 창에서 교체만 가능했고 추가하려면 넓은 창으로 전환했다. 이제 배경·그림·오디오의 **추가…** 버튼을 누르거나 그 위에 PNG 여러 장 또는 WAV 여러 개를 놓는다. 빈 목록에서도 같은 절차로 시작한다. 선택 항목과 미리보기는 단일 교체 전용이다.

확인창에서 종류, 저장 폴더, 파일별 이름과 처리 결과를 확인한다. 그림은 팝업·컷인 판·이모지를 고른다. 기존 이름은 건너뛰고 새 이름이나 중첩 키를 입력하면 다시 검사한다. 넓은 창의 명시적 교체와 경고를 유지했다. 기존 AssetIntake가 최초 확인한 입력과 복사본의 SHA-256을 대조한다. 완료 후 검색을 해제하고 첫 성공 항목을 보여 준다. **실패 항목**에서 사유를 보고 해당 파일만 재시도할 수 있다. 추가로 장면을 배정하지 않는다.

## 실제 Windows 검증

- 격리 실행본 `artifacts/R06/run/KedStoryAssets.exe`를 `--compact`로 실행했다. Release 빌드는 `src/Sa.App/bin/Release/net10.0/`에 있다. 최종 KedStoryAssets.dll SHA-256은 `1436FB8326552E893941E8200BABC473F24F7AABB125681F602A01FD4BF2A566`이다.
- 빈 작품에서 Windows 다중 선택을 취소한 후 프로젝트 파일만 남았다. PNG 3장과 WAV 2개를 각각 선택해 추가하고 첫 그림과 재생 상태를 확인했다. R05 Classic 사본에서는 선택된 배경을 유지한 채 같은 이름 1장을 건너뛰고 2장을 추가했다.
- Launcher의 `artifacts/R06/shared-ready.txt`에 기록한 실행 DLL 2개와 자료 3개의 지문을 확인했다. 최종 시험은 `shared-project`를 이 저장소의 `artifacts/R06/work/verified`로 복제해 진행했다. 검색어 r06으로 찾아 r06_sunset.png의 1672×941 미리보기와 r06_shore.wav의 24초·44100 Hz 정보, 두 파일의 **원본 일치** 표시를 확인했다. 실제 재생 버튼과 정지를 확인했다. 음향 출력의 청취 평가는 하지 않았다.
- 검색 중 배경 3장을 선택해 cover.png를 건너뛰고 dusk.png와 studio.png를 추가했다. WAV 두 개는 기존 키를 피해 new/reply와 new/shore로 저장했다. 추가 파일 4개는 입력과 일치했고 기존 29개 파일의 SHA-256은 모두 유지됐다. 대본의 첫 장면 키 booth_listen, 이미지, 출처 장부도 그대로다.
- 280×420에서 완료 메시지로 선택 행이 가려지던 문제와 크기 변경 후 오디오 목록에 이전 그림 행이 겹치던 문제를 수정했다. 320×760 → 280×420 → 320×760 순서로 다시 실행해 확인했다.

## 회귀 검사와 캡처

Release 검사 295건 통과. Core 168건, App 125건, 별도 실행한 Workbench 로컬 파이프 2건이다. 별도 조사용 OriginAudit과 과거 패키지 조합 ComposeInspectAndNavigate는 제외했다. R04 출처 검사와 R05 개별 표정·선택 자료 교체를 포함했다.

이 중 22건은 Avalonia 헤드리스 Skia로 다시 통과했다. R06 신규 6건은 빈 목록과 선택 목록, 중복·손상·다른 형식, 취소, 이름 수정, 입력 변경, 확인 후 목적지 생성, 프로젝트 전환, 실패 항목 재시도를 검사했다. 자동화에서는 파일 선택 응답과 휴지통을 대역으로 제공하고 드롭은 Avalonia 이벤트로 검증했다. 실제 탐색기 드래그는 별도로 재현하지 않았다.

캡처와 로그는 로컬 `artifacts/R06/` 아래에 두었다.

|구분|shots/ 파일|
|---|---|
|실제 320×760 배경·오디오 추가|R06-verified-add.png, R06-verified-wav.png, R06-verified-audio.png|
|실제 280×420 확인·완료|R06-verified-small.png, R06-verified-done.png|
|실제 Launcher 자료 확인|R06-verified-picture.png, R06-verified-sound.png|
|헤드리스 종류·오류·부분 성공|R06-picture.png, R06-mixed.png, R06-partial.png|

담당 범위에서 남은 실패는 없다. 다른 저장소와 개인 작품은 수정하지 않았고 푸시·릴리스하지 않았다.
