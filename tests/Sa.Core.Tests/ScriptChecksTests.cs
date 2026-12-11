namespace Sa.Core.Tests;

/// <summary>
/// 대본과 맞대는 점검(docs/PLAN.md §5의 1 · 7) — 대본이 부르는데 없다(잘못) · 있는데 아무 대본도 부르지 않는다(살펴볼 것).
/// 대본이 부르는 것은 가짜 <c>st</c>의 답(<see cref="ScriptMatch"/>)으로 준다 — 이 툴은 yarn을 읽지 않는다. 이름은 모두 지어낸 것이다.
/// </summary>
public sealed class ScriptChecksTests
{
    private const string Scene = "game/story/moon/moon_01.yarn";

    [Fact]
    public void 대본이_부르는_것이_다_있으면_걸리지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        Assert.Empty(Check(project, AllUses()));
    }

    [Fact]
    public void 대본이_부르는데_없으면_잘못이고_어디서를_적는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        File.Move(Path.Combine(project, "assets", "backgrounds", "night_lane.png"), Path.Combine(project, "assets", "backgrounds", "night_lane2.png"));

        IReadOnlyList<Finding> findings = Check(project, AllUses());

        Finding missing = Assert.Single(findings, finding => finding.Rule == CheckRule.CalledButMissing);
        Assert.Equal((Severity.Wrong, "배경", "night_lane"), (missing.Severity, missing.What, missing.Name));
        Assert.Contains("assets/backgrounds/night_lane.png가 없다", missing.Why);
        Assert.Equal($"{Scene} · 줄 mn01_001 외 1곳", missing.Where);

        // 이름을 바꾼 파일은 이제 아무 대본도 부르지 않는다.
        Finding unused = Assert.Single(findings, finding => finding.Rule == CheckRule.NotCalled);
        Assert.Equal((Severity.Look, "배경", "night_lane2"), (unused.Severity, unused.What, unused.Name));
        Assert.Equal("assets/backgrounds/night_lane2.png", unused.Where);

        // 잘못이 먼저 선다.
        Assert.Equal(CheckRule.CalledButMissing, findings[0].Rule);
    }

    [Fact]
    public void 그림_소리_인물_이모지마다_빠진_것을_가린다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        ScriptUse[] uses =
        [
            .. AllUses(),
            Use("cutin_panel", "panel_snow"),
            Use("popup", "letter"),
            Use("character", "Zeno"),
            Use("bgm", "audio/missing_theme"),
            Use("sfx", "door_knock"),            // audio/로 시작하지 않는다
            Use("voice", "audio/voice/mn01_009"),
            Use("emoji", "Sweat"),               // 대소문자가 다르다 — 플레이어는 가린다
        ];

        IReadOnlyList<Finding> findings = Check(project, uses).Where(finding => finding.Rule == CheckRule.CalledButMissing).ToList();

        Assert.Equal(
            new[] { "컷인 판 panel_snow", "팝업 letter", "인물 zeno", "배경 음악 audio/missing_theme", "효과음 door_knock", "목소리 audio/voice/mn01_009", "이모지 Sweat" },
            findings.Select(finding => $"{finding.What} {finding.Name}").ToArray());

        Assert.Contains("assets/portraits/zeno/ 폴더가 없다", Why(findings, "zeno"));
        Assert.Contains("assets/audio/missing_theme.wav가 없다", Why(findings, "audio/missing_theme"));
        Assert.Contains("소리의 키는 audio/로 시작해야 한다", Why(findings, "door_knock"));
        Assert.Contains("game/emojis.json에 이 이름의 이모지가 없다", Why(findings, "Sweat"));
    }

    [Fact]
    public void 표정은_그_인물과_옷의_번호로_본다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        ScriptUse[] uses =
        [
            .. AllUses(),
            Use("face", "3", character: "hana", pose: "b"),      // 03.png가 있다 — 한 자리도 두 자리로 맞춘다
            Use("face", "09", character: "HANA", pose: "b"),     // 없다
            Use("face", "01", character: "hana", pose: "c"),     // 옷이 없다
            Use("face", "smile", character: "hana", pose: "b"),  // 번호가 아니다
            Use("face", "77"),                                   // 인물을 모른다 — 보지 않는다
            Use("face", "77", character: "zeno", pose: "a"),     // 인물이 없다 — 인물 줄이 말한다
        ];

        IReadOnlyList<Finding> faces = Check(project, uses).Where(finding => finding.What == "표정").ToList();

        Assert.Equal(new[] { "hana · 옷 b · 09", "hana · 옷 c · 01", "hana · 옷 b · smile" }, faces.Select(finding => finding.Name).ToArray());
        Assert.Contains("assets/portraits/hana/b/09.png가 없다", faces[0].Why);
        Assert.Contains("인물 hana에게 옷 c가 없다", faces[1].Why);
        Assert.Contains("표정 번호가 아니다", faces[2].Why);
    }

    [Fact]
    public void 있지만_플레이어가_읽지_못하는_파일이면_그렇게_말한다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddFile(project, "assets/popups/letter.jpg", "jpg인 척");
        FakeProject.AddSound(project, "wind", FakeWav.Make(format: 2, bits: 4));

        IReadOnlyList<Finding> findings = Check(project, [.. AllUses(), Use("popup", "letter"), Use("sfx", "audio/wind")]);

        Assert.Contains("letter.jpg은 있지만 읽을 수 있는 PNG가 아니다", Why(findings, "letter"));
        Assert.Contains("wind.wav은 있지만 읽을 수 있는 소리가 아니다", Why(findings, "audio/wind"));
    }

    [Fact]
    public void 이모지의_움직임_파일이_없으면_대본의_이모지가_모두_빠진다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        File.Delete(Path.Combine(project, "game", "emojis.json"));

        Assert.Contains("이모지의 움직임 파일(game/emojis.json)이 없다", Why(Check(project, AllUses()), "sweat"));
    }

    [Fact]
    public void 아무_대본도_부르지_않는_재료는_살펴볼_것이다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddPicture(project, AssetProject.CutInPanelsFolder, "panel_spare");
        FakeProject.AddPicture(project, AssetProject.PopupsFolder, "map");
        FakeProject.AddSound(project, "spare_theme");
        FakeProject.AddExpression(project, "juno", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "juno");

        IReadOnlyList<Finding> unused = Check(project, AllUses()).Where(finding => finding.Rule == CheckRule.NotCalled).ToList();

        Assert.Equal(
            new[] { "컷인 판 panel_spare", "팝업 map", "소리 audio/spare_theme", "인물 juno" },
            unused.Select(finding => $"{finding.What} {finding.Name}").ToArray());
        Assert.All(unused, finding => Assert.Equal(Severity.Look, finding.Severity));
        Assert.Contains(unused, finding => finding.Where == "assets/portraits/juno/");
    }

    [Fact]
    public void 맞대지_못했으면_대본의_규칙은_내지_않고_폴더의_규칙은_그대로다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg");
        File.Delete(Path.Combine(project, "assets", "backgrounds", "night_lane.png"));

        IReadOnlyList<Finding> findings = AssetChecks.Run(AssetLibrary.Read(project), ScriptMatch.Failed("st의 자리가 없다"));

        Assert.Equal(CheckRule.UnreadableFile, Assert.Single(findings).Rule);
        Assert.Equal(findings, AssetChecks.Run(AssetLibrary.Read(project)));
    }

    [Fact]
    public void 표식은_대본이_바뀌어도_달라지고_다른_글은_보지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string before = AssetLibrary.StampOf(project);

        FakeProject.AddFile(project, "game/story/moon/notes.txt", "대본이 아닌 메모");
        Assert.Equal(before, AssetLibrary.StampOf(project));

        FakeProject.AddFile(project, "game/story/moon/moon_02.yarn", "title: Moon_02\n---\n===\n");
        Assert.NotEqual(before, AssetLibrary.StampOf(project));
    }

    [Fact]
    public void 걸린_줄은_다음에_갈_곳을_안다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddFile(project, "assets/portraits/hana/b/smile.png");
        FakeProject.AddPicture(project, AssetProject.PopupsFolder, "map");

        IReadOnlyList<Finding> findings = Check(project,
        [
            .. AllUses(),
            Use("background", "dune_day", line: "mn01_009"),
            Use("face", "09", character: "Hana", pose: "B"),
            Use("bgm", "audio/themes/rain"),
            Use("emoji", "Sweat"),
        ]);

        string assets = Path.Combine(project, "assets");

        Finding background = Single(findings, "배경 dune_day");
        Assert.Equal(new FolderSpot(Path.Combine(assets, "backgrounds"), false), background.Folder);
        Assert.Equal(("moon", "mn01_009"), (background.Story, background.Line));
        Assert.Null(background.Character);

        Finding face = Single(findings, "표정 hana · 옷 b · 09");
        Assert.Equal(new FolderSpot(Path.Combine(assets, "portraits", "hana", "b"), false), face.Folder);
        Assert.Equal("hana", face.Character);

        Assert.Equal(new FolderSpot(Path.Combine(assets, "audio", "themes"), false), Single(findings, "배경 음악 audio/themes/rain").Folder);
        Assert.Equal(new FolderSpot(Path.Combine(project, "game", "emojis.json"), true), Single(findings, "이모지 Sweat").Folder);

        // 폴더만 보고 아는 줄 — 그 파일을 고르고, 인물의 것이면 그 인물.
        Finding stray = Single(findings, "표정 smile.png");
        Assert.Equal(new FolderSpot(Path.Combine(assets, "portraits", "hana", "b", "smile.png"), true), stray.Folder);
        Assert.Equal("hana", stray.Character);
        Assert.Null(stray.Story);

        Finding unused = Single(findings, "팝업 map");
        Assert.Equal(new FolderSpot(Path.Combine(assets, "popups", "map.png"), true), unused.Folder);
    }

    [Fact]
    public void 진짜_바깥도_st가_없거나_파일이_없으면_켜지_않고_까닭으로_답한다()
    {
        using Bench bench = new();
        DesktopOutside outside = new(new StScriptQuery(Path.Combine(bench.Work, "없는 곳")));

        Assert.StartsWith("Story Tools를 찾지 못했다 — st의 자리가 없다", outside.OpenStoryTools(bench.Work));
        Assert.StartsWith("없는 파일이다", outside.Reveal(new FolderSpot(Path.Combine(bench.Work, "없다.png"), true)));
    }

    // 지어낸 작품 — 대본이 부르는 것(AllUses)이 모두 있다. 대본 파일은 표식을 보려고 둔 것이다(이 툴은 읽지 않는다).
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "night_lane");
        FakeProject.AddPicture(project, AssetProject.CutInPanelsFolder, "panel_rain");
        FakeProject.AddExpression(project, "hana", "b", "03");
        FakeProject.AddExpression(project, "hana", "b", "07");
        FakeProject.AddTunedCharacterFile(project, "hana");
        FakeProject.AddSound(project, "night_theme");
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "sweat");
        FakeProject.AddEmojiMotions(project, "sweat");
        FakeProject.AddFile(project, Scene, "title: Moon_01\n---\n===\n");
        return project;
    }

    private static ScriptUse[] AllUses() =>
    [
        Use("background", "Night_Lane", line: "mn01_001"),
        Use("character", "hana"),
        Use("face", "03", character: "hana", pose: "b"),
        Use("face", "7", character: "hana", pose: "b"),
        Use("bgm", "audio/Night_Theme"),
        Use("emoji", "sweat"),
        Use("background", "night_lane", line: "mn01_004"),
        Use("cutin_panel", "panel_rain", line: null),
        Use("motion", "g08_bow"),   // 모르는 목록 — 넘어간다
    ];

    private static ScriptUse Use(string catalog, string name, string? line = "mn01_002", string? character = null, string? pose = null)
        => new(catalog, name, "moon", Scene, line, catalog, character, pose);

    private static IReadOnlyList<Finding> Check(string project, IReadOnlyList<ScriptUse> uses)
        => AssetChecks.Run(AssetLibrary.Read(project), ScriptMatch.Of(uses, []));

    private static string Why(IEnumerable<Finding> findings, string name) => Assert.Single(findings, finding => finding.Name == name).Why;

    private static Finding Single(IEnumerable<Finding> findings, string title) => Assert.Single(findings, finding => $"{finding.What} {finding.Name}" == title);
}
