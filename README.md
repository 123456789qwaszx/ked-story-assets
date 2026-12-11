# ked-story-assets — Story Assets

작품의 재료(인물 · 그림 · 소리)를 한곳에서 보고 · 맞추고 · 점검하는 툴. ked 툴 셋(Story Director · Story Tools · Character Rig · 플레이어)의 넷째 툴이다.

플레이어는 프로젝트 폴더의 `assets/`에서 그림을 읽는다. 만드는 사람은 유니티를 열지 않는다 — 그래서 무엇이 있고, 무엇이 빠졌고, 인물이 어떻게 맞춰져 있는지를
볼 자리가 바깥에 있어야 한다. 이 툴이 그 자리다.

**지금(M1a)**: 프로젝트를 열어 인물 · 그림을 보이고, 폴더만 보고 아는 것을 점검한다. 읽기만 한다. 계획은 [`docs/PLAN.md`](docs/PLAN.md).

## 쓰는 법

1. 툴을 켜고 「폴더 열기…」로 프로젝트 폴더(`ked-project.json`이 든 폴더)를 고른다. 그 안의 아무 폴더를 골라도 그 프로젝트가 열린다.
   런처에서 열면(M1b) 프로젝트가 열린 채 뜬다.
2. **인물** — 인물마다 값(배율 · 서는 자리 · 이모지의 자리)과 옷마다의 표정을 본다. 이름이 주황이면 값을 맞추지 않은 인물, 빨강이면 인물 파일이 깨진 인물이다.
3. **그림** — 배경 · 컷인 판 · 팝업 · 이모지. 그림 아래의 이름이 대본이 부르는 이름이다.
4. **점검** — 걸린 것을 무게와 함께 보인다. **잘못**은 틀면 빠져 보이는 것, **살펴볼 것**은 틀어지지는 않는 것이다.

탐색기에서 재료를 넣거나 지우고 창으로 돌아오면 다시 읽는다(「다시 읽기」로도).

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
  game/emojis.json                           이모지의 움직임(Character Rig가 쓴다)
```

PNG만 읽는다. 이름은 대소문자를 가리지 않는다. 규칙의 정본은 플레이어다(`docs/PLAN.md` §9.1).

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
