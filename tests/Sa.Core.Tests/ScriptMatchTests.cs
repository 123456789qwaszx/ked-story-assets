namespace Sa.Core.Tests;

public sealed class ScriptMatchTests
{
    [Fact]
    public void 요청한_프로젝트의_완전한_결과만_빈_목록으로_받는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddFile(project, "game/script/index.json", """{"chapters":["ch.progression.json"]}""");
        FakeProject.AddFile(project, "game/script/ch.progression.json", "{}");
        FakeProject.AddFile(project, "game/script/demo.yarn", "demo");
        var snapshot = UsageSnapshot.Read(project);
        var use = new ScriptUse("character", "mina", "demo", "game/script/demo.yarn", "1", "cast");
        ScriptMatch Check(string? source = null, string? id = null, string? hash = null, int count = 1,
            ScriptUse? row = null, bool partial = false) => ProjectUsage.Inspect(project, source ?? project,
                id ?? snapshot.ProjectId, hash ?? snapshot.Fingerprint, count, [row ?? use],
                partial ? [new(use.File, "incomplete")] : []);

        Assert.True(Check().Matched);
        Assert.False(Check(source: ".").Matched);
        Assert.False(Check(source: Path.Combine(project, "other")).Matched);
        Assert.False(Check(id: "other").Matched);
        Assert.False(Check(hash: "stale").Matched);
        Assert.False(Check(count: 2).Matched);
        Assert.False(Check(row: use with { File = "other.yarn" }).Matched);
        Assert.False(Check(row: use with { Catalog = "bgm" }).Matched);
        Assert.False(Check(row: use with { Character = " " }).Matched);
        var partial = Check(partial: true);
        Assert.Contains(use, partial.Uses);
        Assert.Null(AssetUsage.Of(partial));
        FakeProject.AddFile(project, "game/script/demo.yarn", "changed");
        Assert.False(Check().Matched);
    }

    [Fact]
    public void 쓰는_곳은_폴더의_키로_묶고_이야기를_센다()
    {
        ScriptMatch match = ScriptMatch.Of(
        [
            new ScriptUse("background", "Night_Lane", "moon", "a.yarn", "l1", "bg_spawn"),
            new ScriptUse("background", "night_lane", "sun", "b.yarn", "l2", "bg_sprite"),
            new ScriptUse("background", "night_lane", null, "c.yarn", null, "bg_sprite"),
            new ScriptUse("bgm", "Theme", "moon", "a.yarn", "l1", "bgm"),
            new ScriptUse("sfx", "theme", "moon", "a.yarn", "l3", "sfx"),
            new ScriptUse("emoji", "Star", "moon", "a.yarn", "l1", "emoji"),
        ], []);

        AssetUsage usage = AssetUsage.Of(match)!;

        Assert.Equal(3, usage.UsesOf(UseKind.Background, "night_lane").Count);
        Assert.Equal(new[] { "bgm", "sfx" }, usage.UsesOf(UseKind.Sound, "theme").Select(u => u.Catalog).Order().ToArray());

        // 이모지의 이름은 대소문자를 가린다(플레이어가 그렇다).
        Assert.Single(usage.UsesOf(UseKind.Emoji, "Star"));
        Assert.Empty(usage.UsesOf(UseKind.Emoji, "star"));

        Assert.Null(AssetUsage.Of(ScriptMatch.Failed("까닭")));
        Assert.Null(AssetUsage.Of(null));
    }
}
