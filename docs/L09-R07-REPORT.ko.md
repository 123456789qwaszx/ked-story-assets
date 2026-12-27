# L09-R07 · Story Assets

dev `85f2422 → dbc1ec0`. 새 인물, 새 의상, 표정 추가에서 같은 등록 화면을 사용한다. 번호와 공통 이름을 따로 편집하고, 제안 번호를 확인한 뒤 새 의상을 등록한다. 기존 번호 교체는 직접 선택한다. 성공한 그림에만 이름을 반영하고 첫 성공 표정으로 배치 보기를 연다. 읽을 수 없는 기존 설정은 보존하며 그림만 등록한다.

## 실제 Windows 창

- 로컬 실행본은 `artifacts/R07/run/KedStoryAssets.exe`다. Release net10.0, 생성 시 앱 DLL 지문은 `1AE927CC`, 최종 재열기는 `618072C6`, 두 빌드의 Sa.Core는 `6AE7462F`다. 인계 작품은 `artifacts/R07/created-project`, 최종 SHA-256은 옆의 `ready.txt`에 있다.
- 빈 인물 탭에서 320×760 → 1180×760으로 열고 취소하면 위치와 폭이 복원됐다. maru 그림 사본으로 r07_actor의 a에 01 기본, 02 웃음, 03 놀람(untitled.png)을 등록했다. b는 alpha.png를 03, zulu.png를 01에 직접 맞췄다. b/02는 비어 있다.
- Launcher `164f16c`의 실행본(KedLauncher `B0B1D272`, Kl.Core `295AC553`)으로 보관 후 재실행해 복사한 `../ked-launcher/artifacts/R07/copied-project`를 `artifacts/R07/work/roundtrip`에 복제했다. maru 46개와 r07_actor 6개 파일의 상대 경로와 SHA-256이 각각 원본과 일치했다. 재열기 후에도 지문이 유지됐다. 빈 작품에 화자나 연출은 추가되지 않았다.
- maru는 이름 없이 02부터 a 30장, b 15장이 보였다. r07_actor는 a와 b 모두 03 놀람이 유지됐다. 배율 0.585366, 공통 위치 [0, 223.9024], b 전용 위치 [167.93, 167.9257]도 일치했다.
- 실제 캡처는 `artifacts/R07/shots/`의 `R07-compact-new.png`, `R07-wide-new.png`, `R07-cancel.png`, `R07-create.png`, `R07-mapping.png`, `R07-placed.png`, `R07-maru.png`, `R07-maru-b.png`, `R07-returned-a.png`, `R07-returned-b.png`다.

## 자동 검사

Release Core 168건, 앱 129건, 별도 Workbench 파이프 2건 통과. R03 Classic·Cycle Starter와 sample-project 4건도 통과해 총 303건이다. Skia 헤드리스 60건은 중복 실행해 통과했다. R05 교체, R06 다중 반입, 표정 제외·중복·손상, 반입 중 원본 변경, 설정 저장 실패, 작품 전환 뒤 늦은 응답, 높이 맞춤·기본값·드래그·실행 취소·다시 실행·재열기를 검사했다. R04 조사 전용 OriginAudit은 제외했다.

## Player 확인과 R08 인계

설치된 Player 0.7.0은 **Player에서 확인**으로 a/03과 b/03을 각각 새로 실행해 그림과 위치 차이를 확인했다(`R07-player-a.png`, `R07-player-b.png`). 실행 중 연속 전환은 확인하지 못했다. Classic 0.7.2 시험본은 `--ked-launch stand --stand r07_actor:a:03`을 KED_START_REJECTED로 거부했다. 인물 키만 전달하면 기본 표정이 열렸다. 실행 중 요청을 보냈을 때 홈 화면은 그대로였다(`R07-classic-a.png`, `R07-classic-b.png`). R08에서 시작 인수와 실행 중 요청 처리 규격을 함께 확인해야 한다. 이번에는 연결 규격을 유지했다.
