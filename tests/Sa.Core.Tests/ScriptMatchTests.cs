namespace Sa.Core.Tests;

/// <summary>
/// 대본과 맞대기 — <c>st assets --json</c>의 출력(꼴 <c>st-assets/3</c>)을 읽고, <c>st</c>의 자리를 찾는다. 진짜 <c>st</c>와 진짜 자리 파일을 쓰지 않는다 —
/// 출력은 글로 짓고, 자리 파일은 지어낸 폴더에 둔다.
/// </summary>
public sealed class ScriptMatchTests
{
    private const string Output = """
        {
          "format": "st-assets/3",
          "ok": true,
          "project": "C:\\work\\moon",
          "projectId": "33333333333333333333333333333333",
          "fingerprint": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
          "scripts": 2,
          "uses": [
            { "catalog": "background", "name": "Night_Lane", "scene": "moon_01", "file": "game/script/moon_01.yarn", "line": "mn01_001", "command": "bg_spawn", "resolved": {"kind":"Background","key":"night_lane"} },
            { "catalog": "face", "name": "07", "scene": "moon_01", "file": "game/script/moon_01.yarn", "line": "mn01_002", "command": "face", "character": "hana", "pose": "b", "resolved": {"kind":"Portrait","key":"hana/b/07"} },
            { "catalog": "cutin_panel", "name": "panel_rain", "scene": "loose", "file": "game/script/loose.yarn", "line": null, "command": "cutin_open", "resolved": {"kind":"CutInPanel","key":"panel_rain"} },
            { "catalog": "motion", "name": "g08_bow", "scene": "moon_01", "file": "game/script/moon_01.yarn", "line": "mn01_002", "command": "motion", "resolved": null }
          ],
          "problems": [ { "file": "game/script/broken.yarn", "why": "UTF-8이 아니다" } ]
        }
        """;

    [Fact]
    public void 손상된_응답과_부분_검사를_미사용으로_해석하지_않는다()
    {
        foreach (var invalid in new[]
        {
            Output.Replace("\"scene\"", "\"story\""),
            Output.Replace("moon_01.yarn", "../moon_01.yarn"),
            Output.Replace("\"mn01_001\"", "42"),
            Output.Replace("\"ok\": true", "\"ok\": true, \"ok\": true"),
            Output.Replace("Night_Lane", " ")
        })
            Assert.False(StAssetsOutput.Read(0, invalid, "").Matched);

        var partial = StAssetsOutput.Read(0, Output, "");
        Assert.Null(AssetUsage.Of(partial));
        using Bench bench = new();
        var project = FakeProject.Make(bench.Work);
        FakeProject.AddSound(project, "theme");
        Assert.DoesNotContain(AssetChecks.Run(AssetLibrary.Read(project), partial), f => f.Rule == CheckRule.NotCalled);
    }

    [Fact]
    public void 요청한_프로젝트의_완전한_결과만_빈_목록으로_받는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddFile(project, "game/script/index.json", """{"chapters":["ch.progression.json"]}""");
        FakeProject.AddFile(project, "game/script/ch.progression.json", "{}");
        FakeProject.AddFile(project, "game/script/demo.yarn", "demo");
        var snapshot = UsageSnapshot.Read(project);
        string json = System.Text.Json.JsonSerializer.Serialize(new
        {
            format = StAssetsOutput.Format, ok = true, project, projectId = snapshot.ProjectId, fingerprint = snapshot.Fingerprint, scripts = 1, uses = Array.Empty<string>(), problems = Array.Empty<string>()
        });
        Assert.True(StAssetsOutput.Read(0, json, "", project).Matched);
        Assert.False(StAssetsOutput.Read(0, json, "", Path.Combine(project, "other")).Matched);
        Assert.False(StAssetsOutput.Read(0, json.Replace("[]", "[null]"), "", project).Matched);
        Assert.False(StAssetsOutput.Read(0, json.Replace("problems", "unknown"), "", project).Matched);
    }

    [Fact]
    public void 출력을_읽는다()
    {
        ScriptMatch match = StAssetsOutput.Read(0, Output, string.Empty);

        Assert.True(match.Matched);
        Assert.Equal(4, match.Uses.Count);
        Assert.Equal(new ScriptUse("background", "Night_Lane", "moon_01", "game/script/moon_01.yarn", "mn01_001", "bg_spawn", Resolved: Ked.AssetKeys.AssetKey.Parse(Ked.AssetKeys.AssetKind.Background, "night_lane")), match.Uses[0]);
        Assert.Equal(("hana", "b"), (match.Uses[1].Character, match.Uses[1].Pose));
        Assert.Equal("loose", match.Uses[2].Scene);
        Assert.Equal("game/script/loose.yarn", match.Uses[2].Where);
        Assert.Equal("game/script/moon_01.yarn · 줄 mn01_001", match.Uses[0].Where);
        Assert.Equal(new ScriptProblem("game/script/broken.yarn", "UTF-8이 아니다"), Assert.Single(match.Problems));
        Assert.StartsWith("대본 참조 4곳", match.Describe());
    }

    [Fact]
    public void assets를_모르는_옛_st는_판을_말한다()
    {
        ScriptMatch match = StAssetsOutput.Read(2, string.Empty, "쓰는 법: 모르는 명령 'assets' — st help");

        Assert.False(match.Matched);
        Assert.Contains("st가 assets를 모른다 — st-assets/3 지원 Story Tools", match.Why);
        Assert.StartsWith("대본 검사 실패 · st가 assets를 모른다", match.Describe());
        Assert.EndsWith("프로젝트 폴더만 검사했습니다.", match.Describe());
    }

    [Fact]
    public void 꼴이_다르면_읽지_않는다()
    {
        ScriptMatch match = StAssetsOutput.Read(0, Output.Replace("st-assets/3", "st-assets/1"), string.Empty);

        Assert.Equal("st의 출력을 읽지 못했다 — 꼴이 st-assets/1(이 툴은 st-assets/3을 읽는다)", match.Why);
    }

    [Fact]
    public void 읽지_못한_출력은_까닭을_말한다()
    {
        Assert.StartsWith("st의 출력을 읽지 못했다 —", StAssetsOutput.Read(0, "표가 아닌 글", string.Empty).Why);
        Assert.Equal("st의 출력을 읽지 못했다 — JSON 하나가 아니다", StAssetsOutput.Read(0, "[1, 2]", string.Empty).Why);
        Assert.Equal("st의 출력을 읽지 못했다 — uses가 없다", StAssetsOutput.Read(0, "{ \"format\": \"st-assets/3\" }", string.Empty).Why);
    }

    [Fact]
    public void st가_거절하면_그_까닭을_옮긴다()
    {
        const string refused = "{ \"format\": \"st-assets/3\", \"ok\": false, \"message\": \"C:\\\\x — 프로젝트 밖이다\" }";

        Assert.Equal("st가 거절했다 — C:\\x — 프로젝트 밖이다", StAssetsOutput.Read(1, refused, "거절: C:\\x — 프로젝트 밖이다").Why);
        Assert.Equal("st가 거절했다 — 열 수 없다", StAssetsOutput.Read(1, string.Empty, "거절: 열 수 없다\n").Why);
    }

    [Fact]
    public void st의_자리는_자리_파일에서_찾는다()
    {
        using Bench bench = new();
        string programs = Path.Combine(bench.Work, "programs");
        StScriptQuery query = new(programs);

        Assert.Null(query.FindSt(out string why));
        Assert.Contains("st의 자리가 없다", why);
        Assert.Contains("런처에서 Story Tools를 받는다", why);

        Directory.CreateDirectory(programs);
        File.WriteAllText(Path.Combine(programs, StScriptQuery.LocationFileName), "  \n");
        Assert.Null(query.FindSt(out why));
        Assert.Contains("비어 있다", why);

        string st = Path.Combine(bench.Work, "tools", "st.exe");
        File.WriteAllText(Path.Combine(programs, StScriptQuery.LocationFileName), st + "\n");
        Assert.Null(query.FindSt(out why));
        Assert.Contains("st의 자리에 실행 파일이 없다", why);

        Directory.CreateDirectory(Path.GetDirectoryName(st)!);
        File.WriteAllText(st, "지어낸 실행 파일");
        Assert.Equal(st, query.FindSt(out _));
    }

    [Fact]
    public void st를_찾지_못하면_부르지_않고_까닭으로_답한다()
    {
        using Bench bench = new();
        ScriptMatch match = new StScriptQuery(Path.Combine(bench.Work, "없는 곳")).Ask(bench.Work);

        Assert.False(match.Matched);
        Assert.Contains("st의 자리가 없다", match.Why);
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
        Assert.Equal(new[] { "(장면 미지정)", "moon", "sun" }, usage.ScenesOf(UseKind.Background, "night_lane").ToArray());
        Assert.Equal("사용처 · (장면 미지정) · moon · sun", usage.ScenesText(UseKind.Background, "night_lane"));
        Assert.Equal("사용처 없음", usage.ScenesText(UseKind.Background, "dune"));
        Assert.Equal(new[] { "bgm", "sfx" }, usage.SoundCatalogsOf("theme").Order().ToArray());

        // 이모지의 이름은 대소문자를 가린다(플레이어가 그렇다).
        Assert.Single(usage.UsesOf(UseKind.Emoji, "Star"));
        Assert.Empty(usage.UsesOf(UseKind.Emoji, "star"));

        Assert.Null(AssetUsage.Of(ScriptMatch.Failed("까닭")));
        Assert.Null(AssetUsage.Of(null));
    }
}
