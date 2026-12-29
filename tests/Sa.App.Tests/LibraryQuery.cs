using Sa.Core;
#if ST_AUTHORING
using Ked.Presentation.Core;
using St.Authoring.Composing;
using St.Authoring.Reading;
#endif

namespace Sa.App.Tests;

internal sealed class LibraryQuery : IScriptQuery
{
    public bool Unavailable { get; set; }

    public ScriptMatch Ask(string project)
    {
        if (Unavailable) return ScriptMatch.Failed("대본을 읽을 수 없습니다.");
        try { return Capture(project)(null, null); }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException or ArgumentException)
        { return ScriptMatch.Failed(e.Message); }
    }

    public static Func<string?, string?, ScriptMatch> Capture(string project)
    {
#if ST_AUTHORING
        var data = ScriptAssets.Read(project, StageCommandSpecTable.Default);
        return (id, fingerprint) => ProjectUsage.Inspect(project, data.Project, id ?? data.ProjectId,
            fingerprint ?? data.Fingerprint, data.Scripts, data.Uses.Select(u =>
                new ScriptUse(u.Catalog, u.Name, u.Scene, u.File, u.Line, u.Command, u.Character, u.Pose, u.Resolved)),
            data.Problems.Select(p => new ScriptProblem(p.File, p.Why)));
#else
        throw new InvalidOperationException("통합 테스트에 LibraryRoot 설정이 필요합니다.");
#endif
    }

    public static void Compose(string stage)
    {
#if ST_AUTHORING
        var settings = ComposeSettings.Load(stage) ?? throw new InvalidDataException(stage);
        var result = ComposeFolder.Run(stage, settings, false, StageCommandSpecTable.Default);
        Assert.True(result.Result.Ok && !result.Held, string.Join("\n", result.Result.Errors));
#else
        throw new InvalidOperationException("통합 테스트에 LibraryRoot 설정이 필요합니다.");
#endif
    }
}
