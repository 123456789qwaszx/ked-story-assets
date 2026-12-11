# ked-story-assets — Story Assets

작품의 재료(인물 · 그림 · 소리)를 한곳에서 보고 · 맞추고 · 점검하는 툴. ked 툴 셋(Story Director · Story Tools · Character Rig · 플레이어)의 넷째 툴이다.

플레이어는 프로젝트 폴더의 `assets/`에서 그림 · 소리를 읽는다. 만드는 사람은 유니티를 열지 않는다 — 그래서 무엇이 있고, 무엇이 빠졌고, 인물이 어떻게 맞춰져 있는지를
볼 자리가 바깥에 있어야 한다. 이 툴이 그 자리다.

**지금(M1b — v0.1.0)**: 프로젝트를 열어 인물 · 그림 · 소리를 보이고, 폴더와 대본을 맞대 점검한다. 읽기만 한다. 계획은 [`docs/PLAN.md`](docs/PLAN.md).
대본이 무엇을 부르는지는 Story Tools(0.2.4 이상)의 명령줄 `st`에게 묻는다 — 이 툴은 대본(yarn)을 읽지 않는다.

## 쓰는 법

1. 런처의 프로젝트 화면에서 「재료」를 누르면 그 프로젝트가 열린 채 뜬다. 툴만 켰으면 「프로젝트 열기…」로 프로젝트 폴더(`ked-project.json`이 든 폴더)를 고른다 —
   그 안의 아무 폴더를 골라도 그 프로젝트가 열린다.
2. **인물** — 인물마다 값(배율 · 서는 자리 · 이모지의 자리)과 옷마다의 표정을 본다. 이름이 주황이면 값을 맞추지 않은 인물, 빨강이면 인물 파일이 깨진 인물이다.
3. **그림** — 배경 · 컷인 판 · 팝업 · 이모지. 그림 아래의 이름이 대본이 부르는 이름이고, 그 아래가 그 그림을 쓰는 이야기다.
4. **소리** — WAV마다 이름(대본에 적는 `audio/<이름>`) · 길이 · 형식. 대본이 부르는 커맨드로 묶어 보인다(배경 음악 · 효과음 · 목소리).
5. **점검** — 걸린 것을 무게와 함께 보인다. **잘못**은 틀면 빠져 보이는 것, **살펴볼 것**은 틀어지지는 않는 것이다.
   줄마다 「폴더에서 보기」 · 「인물 화면에서 보기」 · 「Story Tools에서 열기」로 고칠 자리에 간다.
   맨 위의 한 줄이 대본과 맞댔는지를 말한다 — Story Tools가 없거나 옛 판이면 그 까닭을 적고, 폴더만 보고 아는 것을 점검한다.

**재료를 넣고 바꾸는 일은 탐색기로 한다**(이 판은 보기만 한다). 탭마다 「탐색기에서 보기」가 그 폴더를 연다 — 머리의 「탐색기에서 보기」는 프로젝트 폴더다.
같은 이름의 파일로 덮어쓰면 바뀌고, 창으로 돌아오면 다시 읽고 다시 맞댄다(「새로 고침」으로도). 다른 프로젝트는 「다른 프로젝트 열기…」 — 탐색기가 아니라 프로젝트를 고르는 창이다.

## 재료의 자리

```
<프로젝트>/
  ked-project.json
  assets/
    portraits/<인물>/<옷>/<표정 번호>.png    초상 — 01.png · 02.png …
    portraits/<인물>/character.json          인물의 값(배율 · 서는 자리 · 이모지의 자리)
    backgrounds/<이름>.png                   배경
    cutin-panels/<이름>.png                  컷인 판
    popups/<이름>.png                        팝업
    emojis/<이름>.png                        이모지의 그림
    audio/<이름>.wav                         소리 — 대본에는 audio/<이름>으로 적는다
  game/emojis.json                           이모지의 움직임(Character Rig가 쓴다)
  game/story/<이야기>/*.yarn                 플레이어가 트는 대본 — 이 툴은 읽지 않고 Story Tools(st)에게 묻는다
```

그림은 PNG만, 소리는 WAV만 읽는다(PCM 8 · 16 · 24 · 32비트 · 부동소수 32비트). 이름은 대소문자를 가리지 않는다(이모지의 이름만 가린다).
규칙의 정본은 플레이어다(`docs/PLAN.md` §9.1).

## 짓기 · 시험

```bash
dotnet build KedStoryAssets.sln -c Release
dotnet test KedStoryAssets.sln -c Release --no-build
dotnet run --project src/Sa.App -- <프로젝트 폴더>
```

화면을 그림으로 뽑아 본다: `SA_RENDER_DIR=<폴더> dotnet test tests/Sa.App.Tests -c Release`.

## 릴리스

`dev`를 `main`으로 fast-forward하고 `v<판>` 태그를 밀면 워크플로(`.github/workflows/release.yml`)가 시험을 돌리고 Windows용 zip과 `release.json`을 릴리스에 붙인다.
`release.json`은 런처가 읽는 설명 파일이다(꼴은 `ked-launcher` `docs/SPEC.md` §1) — 저장소 뿌리의 것은 바탕이고, 판 번호 · zip의 이름과 지문은 워크플로가 채운다.
릴리스 노트를 따로 쓰려면 `docs/releases/v<판>.md`를 둔다.
