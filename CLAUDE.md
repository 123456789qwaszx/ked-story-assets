# ked-story-assets

작품의 재료(인물 · 그림 · 소리)를 한곳에서 보고 · 맞추고 · 점검하는 툴(.NET 10 + Avalonia 12, Windows). ked 툴 셋의 넷째 툴이다 — 실행 파일은 `KedStoryAssets`, 화면의 이름은 「Story Assets」.
**지금은 N3까지다(낸 판은 v0.2.1 — M2a. M2b · N2는 `dev`에 있다 — v0.3.0으로 낸다. N3도 `dev`에 있다 — v0.4.0으로 낸다 · 지시서는 프로젝트 문서 `claude/지시서-N3-의상별-기본-세팅-1211.md`) — 프로젝트를 열어 인물 · 그림 · 소리를 보이고, 폴더와 대본(`st assets`에게 묻는다)을 맞대 점검한다.
인물 탭에서 값(배율 · 서는 자리 · 이모지의 자리 · 표정의 이름 · 옷마다의 배율 · 서는 자리 · 이모지의 자리)을 고치면 인물 파일에 쓰고, 「플레이어에 세워 보기」로 그 인물을 플레이어의 무대에 세운다. 재료는 탭의 칸에 끌어 놓거나 「넣기…」로 넣고(「새 인물…」도), 오른쪽 클릭으로 휴지통에 뺀다 —
이 툴이 쓰는 것은 인물 파일 · 플레이어의 요청 파일 · 넣는 재료 · 휴지통으로 보내기 넷이다.**

- **먼저 읽을 것**: `docs/PLAN.md` — 무엇을 왜(§1) · **지킬 것 다섯(§2)** · 재료의 지도(§3) · 점검의 규칙(§5) · 차례(§6) · 정한 것(§7) · 지금(§8) · 플레이어와 갈라지면 안 되는 곳(§9.1).
  단계가 끝날 때마다 계획서에 결정과 상태를 적는다. 동작을 바꾸면 계획서를 같이 고친다.
- 관계: 재료를 읽는 규칙의 정본은 **플레이어**(`ked-presentation-runtime`)다 — 이 툴은 같은 답을 내야 한다(`docs/PLAN.md` §9.1에 정본의 자리). 바꿔야 하면 런타임에서 먼저 정한다.
  대본(yarn)은 **Story Tools**가 쓴다 — 이 툴은 yarn을 읽지도 쓰지도 않는다(대본이 무엇을 부르는지는 `st assets <프로젝트> --json --utf8`에게 묻는다 —
  그 출력의 꼴 `st-assets/1`이 두 저장소의 약속이다. Story Tools `docs/CLI.md` 「재료의 목록」). 무대는 **플레이어**가 보인다 — 이 툴은 작은 그림만 그린다.
- 일은 `dev`에서 한다. `main`은 릴리스한 판이다(첫 릴리스 앞의 `main`은 설계 문서까지다). 릴리스할 때 `dev`로 fast-forward하고 태그(`v*`)를 단다.

## 구조

`Sa.Core`(도메인 — 화면도 Avalonia도 모른다. 패키지를 쓰지 않는다) → `Sa.App`(Avalonia 화면).

- `Sa.Core`: `AssetProject`(프로젝트 폴더의 약속 · 찾기) · `AssetLibrary`(재료를 훑은 모습 — 화면과 점검이 본다) · `CharacterFile`(인물 파일) · `PngHeader` · `WavHeader`(소리의 머리) ·
  `AssetChecks`(점검 — `Finding`과 그 줄의 다음에 갈 곳) · `CharacterSheet`(인물을 화면에 적을 글) · 인물 파일 쓰기 `CharacterFileWrite.cs`(`CharacterFile.Write`) · 「화면 높이에 맞추기」의 셈 `CharacterFit` ·
  대본과 맞대기 — `ScriptMatch`(답 · `IScriptQuery` · `StAssetsOutput`) · `StScriptQuery`(진짜 `st`를 찾고 부른다) · `AssetUsage`(대본의 이름을 폴더의 키로) · 바깥 — `Outside`(`IOutside` · `DesktopOutside` — 탐색기 · Story Tools · 플레이어 · 휴지통) · 플레이어에 세워 보기 — `PlayerLink`(`StandRequest` · 자리 → 판 → 잠금 → 요청 파일 / 켜기) ·
  넣기와 빼기(N2) — `AssetIntake`(넣기 전의 한 장 · 넣기 · 새 인물) · `AssetRemoval`(빼는 단위 · 대본이 부르는 곳).
- `Sa.App`: 창은 코드로 짓는다(XAML은 `App.axaml`뿐). `MainWindow.cs`(뼈대 · 열기 · 새로 고침 · 탐색기로 가는 단추 · 뒤에서 맞대기) · 탭마다 partial — `MainWindow.Characters.cs`(값 칸은 `MainWindow.CharacterEdit.cs` · 옷마다의 줄은 `MainWindow.OutfitEdit.cs` · 「플레이어에 세워 보기」는 `MainWindow.Stand.cs`) · `MainWindow.Pictures.cs` · `MainWindow.Sounds.cs` · `MainWindow.Check.cs` · 넣기와 빼기(끌어 놓는 자리 · 창 위에 덮는 한 장 · 오른쪽 클릭 메뉴)는 `MainWindow.Intake.cs` · 작은 그림은 `Thumbnails.cs`.
- 테스트: `tests/Sa.Core.Tests`(xunit — 지어낸 프로젝트 · PNG · WAV를 짓는 도우미와 가짜 휴지통 `FakeBin`은 `TestSupport.cs`) · `tests/Sa.App.Tests`(xunit — 화면은 `HeadlessUi.Run` · 가짜 `st`는 `FakeScripts` · 가짜 바깥은 `FakeOutside` · 끌어 놓기는 `DropFiles`로 흉내 낸다).

## 명령

```bash
dotnet build KedStoryAssets.sln -c Release
```

```bash
dotnet test KedStoryAssets.sln -c Release --no-build
```

화면을 그림으로 뽑는다(헤드리스가 Skia로 실제 렌더 — 고친 화면은 눈으로 확인한다). `SA_RENDER_DIR`이 있을 때만 켜지고, 테스트가 `RenderShots.Save`(`tests/Sa.App.Tests/HeadlessUi.cs`)로 낸다:

```bash
SA_RENDER_DIR=<폴더> dotnet test tests/Sa.App.Tests -c Release
```

프로젝트를 열어 띄운다(경로 하나 — 프로젝트 폴더나 그 안의 아무 자리):

```bash
dotnet run --project src/Sa.App -- <프로젝트 폴더>
```

## 관습

- 코드 주석 · 문서 · 커밋 메시지는 **한국어**(문서 · 커밋은 한다체), 대화는 합니다체. 커밋은 "무엇을 왜" 한 줄 + 본문.
- 소유자가 정하고 Claude가 분석 · 구현한다 — 제안과 결정을 구분해 적는다(`docs/PLAN.md` §7).
- **한 번에 하나.** 단계마다 전체 테스트가 통과한 채로 커밋한다. `TreatWarningsAsErrors` — 안 쓰는 필드 · using · 인자는 빌드가 막는다.
- **폴더가 진실이다.** 따로 적어 두는 목록 · DB · 캐시 파일을 두지 않는다. 창이 쥔 것은 마지막으로 훑은 모습뿐이다.
- **재료를 읽는 규칙은 플레이어와 같아야 한다** — 폴더 · 파일의 이름, PNG만, 대소문자, 표정 번호, 인물 파일의 칸. 플레이어가 받지 않는 것을 받으면 "툴은 괜찮다는데 틀면 빠져 보인다". 정본의 자리는 `docs/PLAN.md` §9.1.
- **쓰는 것은 넷이다 — 인물 파일 · 플레이어의 요청 파일 · 넣는 재료 · 휴지통으로 보내기**(`docs/PLAN.md` §9.2). 재료는 `assets/` 아래의 재료 폴더에만 넣고(`AssetIntake.Apply` — 복사 · `.tmp` → 이름 바꾸기 · 「바꿔 넣기」가 아니면 덮지 않는다),
  빼기는 언제나 휴지통이다(`IOutside.Trash` — **지우지 않는다** · 시험은 `FakeBin`으로 — 진짜 휴지통을 쓰지 않는다). `game/`(이모지의 움직임 · 대본) · `stories/` · 프로젝트 파일은 쓰지 않는다. 요청 파일은 `PlayerLink`만 쓰고(한 번에 바꿔 쓴다 · 꼴은 플레이어의 약속 — 런타임 `PLAN_player.md` §5.3), 플레이어의 잠금(`player.lock`) · 자리(`player.txt`)는 읽기만 한다.
  **인물 파일을 쓰는 길은 `CharacterFile.Write` 하나다**(M2a) — 한 번에 바꿔 쓰기 · 모르는 칸 지키기 · 같으면 쓰지 않기 · 바깥에서 바뀐 파일은 덮어쓰지 않기 · 깨진 파일은 쓰지 않기(`docs/PLAN.md` §9.2). 시험이 지킨다.
  화면은 쓴 뒤 값 칸을 다시 짓지 않는다(끌던 슬라이더를 놓치지 않게). 화면을 다시 짓기 앞에는 기다리던 고침을 먼저 쓴다.
  `expressions`(표정의 이름)는 툴만 쓰는 칸이다 — 플레이어는 넘어간다. 플레이어가 읽는 칸을 더하려면 런타임에서 먼저 정한다(§4.3 · §4.4).
- **`st`와 바깥(탐색기 · Story Tools · 플레이어)은 인터페이스 뒤에 둔다**(`IScriptQuery` · `IOutside`) — **시험은 진짜 `st` · 진짜 플레이어 · 이 PC의 자리 파일(`st.txt` · `player.txt`) · 진짜 프로세스를 쓰지 않는다.** 자리 파일은 읽기만 한다.
- **yarn을 읽지도 쓰지도 않는다.** 대본이 필요한 일은 `st`에게 묻거나 시킨다. 다른 저장소의 코드는 이 저장소의 세션이 고치지 않는다 — 필요한 약속을 `docs/PLAN.md` §4.3에 적어 넘긴다.
- **무대를 그리지 않는다.** 인물이 어떻게 서는지는 플레이어가 보인다. 이 툴이 그리는 그림은 작은 그림뿐이다.
- **던지지 않고 결과로 답한다** — 읽기 · 점검은 까닭을 돌려주고, 화면은 그것을 알림 줄이나 점검 탭에 적는다. 한 파일의 잘못이 다른 재료를 막지 않는다. 잘못을 조용히 넘기지 않는다.
- 화면이 보일 것(글 · 무게)은 `Sa.Core`가 정한다(`CharacterSheet` · `Finding`) — 화면 없이 시험한다. 화면의 기능에는 테스트 손잡이(`internal`)와 헤드리스 테스트를 붙인다.
- **점검의 규칙을 더하면** `docs/PLAN.md` §5의 표 · `CheckRule` · `AssetChecks` · 시험을 함께 고친다.
- **시험은 지어낸 것만 쓴다** — 프로젝트는 임시 폴더에 짓고, 인물 · 그림의 이름은 지어낸 것이다. 견본(「모래 시장」)이나 다른 작품의 그림 · 대본을 이 저장소에 넣지 않는다.
- 안 쓰는 기능은 흔적 없이 지운다 — 코드 · 주석 · 문서 · 테스트까지.
- PR은 요청받았을 때만 만든다. 푸시 · 릴리스 · 태그는 소유자가 말할 때.
