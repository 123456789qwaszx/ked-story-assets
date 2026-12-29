using Ked.AssetKeys;

namespace Sa.Core;

/// <summary>Workbench가 전달하는 대본 참조 하나.</summary>
/// <param name="Catalog">명세 표의 목록 — <c>background</c> · <c>cutin_panel</c> · <c>popup</c> · <c>character</c> · <c>face</c> · <c>emoji</c> · <c>bgm</c> · <c>sfx</c> · <c>voice</c> …. 모르는 목록은 넘어간다.</param>
/// <param name="Name">대본에 적힌 그대로의 이름 — 맞출 때 이 툴이 소문자로 맞춘다.</param>
/// <param name="Scene">재생 Yarn 파일의 확장자를 뺀 장면 이름.</param>
/// <param name="File">대본 파일 — 프로젝트에서 본 자리(<c>/</c>로 잇는다).</param>
/// <param name="Line">그 커맨드가 딸린 줄의 ID. 줄에 딸리지 않으면 <c>null</c>.</param>
/// <param name="Character">표정 · 포즈일 때 그 슬롯의 인물 — <c>st</c>가 알 때만.</param>
/// <param name="Pose">표정일 때 그 인물의 옷 — <c>st</c>가 알 때만.</param>
public sealed record ScriptUse(string Catalog, string Name, string? Scene, string File, string? Line, string Command, string? Character = null, string? Pose = null, AssetKey? Resolved = null)
{
    /// <summary>"어디서"의 글 — "game/script/x.yarn · 줄 db01_003". 줄이 없으면 파일만.</summary>
    public string Where => Line is null ? File : $"{File} · 줄 {Line}";
}

/// <summary>검사 중 확인하지 못한 참조 또는 파일.</summary>
public sealed record ScriptProblem(string File, string Why);

/// <summary>
/// <b>대본과 맞댄 결과</b> — 맞댔다(대본이 부르는 것의 목록) 또는 맞대지 못했다(까닭). 던지지 않는다.
/// </summary>
public sealed record ScriptMatch(IReadOnlyList<ScriptUse> Uses, IReadOnlyList<ScriptProblem> Problems, string? Why)
{
    /// <summary>맞댔는가. 거짓이면 <see cref="Why"/>가 까닭이다.</summary>
    public bool Matched => Why is null;

    public static ScriptMatch Of(IReadOnlyList<ScriptUse> uses, IReadOnlyList<ScriptProblem> problems) => new(uses, problems, null);

    public static ScriptMatch Failed(string why) => new([], [], why);
}

/// <summary>Workbench가 제공하는 작품 사용처 조회.</summary>
public interface IScriptQuery
{
    /// <summary>그 프로젝트의 대본이 부르는 재료. 오래 걸릴 수 있다 — 창의 스레드에서 부르지 않는다. 던지지 않는다.</summary>
    ScriptMatch Ask(string project);
}
