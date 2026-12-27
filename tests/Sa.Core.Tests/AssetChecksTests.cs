namespace Sa.Core.Tests;

/// <summary>
/// 점검의 규칙 — 폴더만 보고 아는 것(docs/PLAN.md §5). 규칙마다 걸리는 경우와 걸리지 않는 경우를 지킨다.
/// 인물과 그림의 이름은 지어낸 것이다.
/// </summary>
public sealed class AssetChecksTests
{
    [Fact]
    public void 깨끗한_프로젝트는_걸리는_것이_없다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "a", "02");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "harbor_day");
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "spark");
        FakeProject.AddEmojiMotions(project, "spark");
        FakeProject.AddSound(project, "harbor_theme");

        Assert.Empty(Check(project));
    }

    [Fact]
    public void 읽지_못하는_파일은_잘못이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg");
        FakeProject.AddFile(project, "assets/popups/letter.png", "PNG가 아닌 글");

        IReadOnlyList<Finding> findings = Check(project);

        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal((CheckRule.UnreadableFile, Severity.Wrong), (finding.Rule, finding.Severity)));
        Assert.Contains(findings, finding => finding.Name == "harbor.jpg" && finding.Where == "assets/backgrounds/harbor.jpg" && finding.Why.Contains("PNG만 읽는다"));
        Assert.Contains(findings, finding => finding.Name == "letter.png" && finding.Why.Contains("읽지 못했다"));
    }

    [Fact]
    public void 제자리에_없는_초상과_번호가_아닌_표정은_잘못이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddFile(project, "assets/portraits/mina/loose.png");
        FakeProject.AddFile(project, "assets/portraits/mina/a/smile.png");

        IReadOnlyList<Finding> findings = Check(project);

        Assert.Equal(2, findings.Count);
        Assert.All(findings, finding => Assert.Equal((CheckRule.OutOfLayout, Severity.Wrong), (finding.Rule, finding.Severity)));
        Assert.Contains(findings, finding => finding.What == "초상" && finding.Where == "assets/portraits/mina/loose.png");
        Assert.Contains(findings, finding => finding.What == "표정" && finding.Name == "smile.png");
    }

    [Fact]
    public void 깨진_인물_파일은_잘못이고_맞추지_않은_인물로는_치지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddCharacterFile(project, "mina", """{ "format": "ked-character/1", "scale": -1 }""");

        Finding finding = Assert.Single(Check(project));

        Assert.Equal((CheckRule.BrokenCharacterFile, Severity.Wrong), (finding.Rule, finding.Severity));
        Assert.Equal("mina", finding.Name);
        Assert.Equal("assets/portraits/mina/character.json", finding.Where);
        Assert.Contains("scale", finding.Why);
    }

    [Fact]
    public void 인물_파일이_없는_인물은_살펴볼_것이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");

        Finding finding = Assert.Single(Check(project));

        Assert.Equal((CheckRule.UntunedCharacter, Severity.Look), (finding.Rule, finding.Severity));
        Assert.Equal("mina", finding.Name);
        Assert.Equal("assets/portraits/mina/", finding.Where);
    }

    [Fact]
    public void 한_옷_안에서_크기가_다른_표정은_살펴볼_것이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01", 166, 184);
        FakeProject.AddExpression(project, "mina", "a", "02", 166, 184);
        FakeProject.AddExpression(project, "mina", "a", "05", 166, 190);
        // 옷이 다르면 크기가 달라도 된다.
        FakeProject.AddExpression(project, "mina", "b", "01", 200, 220);
        FakeProject.AddTunedCharacterFile(project, "mina");

        Finding finding = Assert.Single(Check(project));

        Assert.Equal((CheckRule.ExpressionSizeMismatch, Severity.Look), (finding.Rule, finding.Severity));
        Assert.Equal("mina · 옷 a", finding.Name);
        Assert.Equal("대부분 166×184 · 05는 166×190", finding.Where);
    }

    [Fact]
    public void 이모지의_움직임이_부르는_그림이_없으면_잘못이고_안_쓰는_그림은_살펴볼_것이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "spark");
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "leftover");
        FakeProject.AddEmojiMotions(project, "spark", "drop");

        Assert.DoesNotContain(Check(project), f => f.Rule == CheckRule.UnusedEmojiPicture);
        IReadOnlyList<Finding> findings = AssetChecks.Run(AssetLibrary.Read(project), ScriptMatch.Of([], []));

        Assert.Equal(2, findings.Count);
        Assert.Equal((CheckRule.MissingEmojiPicture, Severity.Wrong, "drop", "assets/emojis/drop.png"), (findings[0].Rule, findings[0].Severity, findings[0].Name, findings[0].Where));
        Assert.Equal((CheckRule.UnusedEmojiPicture, Severity.Look, "leftover"), (findings[1].Rule, findings[1].Severity, findings[1].Name));
    }

    [Fact]
    public void 클립이_바꿔_끼우는_그림은_안_쓰는_그림이_아니다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "blink_1");
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "blink_2");
        FakeProject.AddSwappingEmojiMotions(project, "blink_1", "blink_2");

        Assert.Empty(Check(project));
    }

    [Fact]
    public void 이모지의_움직임_파일이_없으면_그림을_안_쓴다고_하지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "spark");

        Assert.Empty(Check(project));
    }

    [Fact]
    public void 잘못이_먼저_나온다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg");

        IReadOnlyList<Finding> findings = Check(project);

        Assert.Equal(new[] { Severity.Wrong, Severity.Look }, findings.Select(finding => finding.Severity).ToArray());
        Assert.Equal("잘못", AssetChecks.Label(findings[0].Severity));
        Assert.Equal("살펴볼 것", AssetChecks.Label(findings[1].Severity));
    }

    [Fact]
    public void 플레이어가_읽지_못하는_소리는_잘못이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddSound(project, "harbor_theme");
        FakeProject.AddSound(project, "rain", [0x49, 0x44, 0x33], extension: ".mp3");
        FakeProject.AddSound(project, "wind", FakeWav.Make(format: 2, bits: 4));
        FakeProject.AddSound(project, "door", FakeWav.Make(withData: false));

        IReadOnlyList<Finding> findings = Check(project);

        Assert.Equal(3, findings.Count);
        Assert.All(findings, finding => Assert.Equal((CheckRule.UnreadableSound, Severity.Wrong, "소리"), (finding.Rule, finding.Severity, finding.What)));
        Assert.Contains(findings, finding => finding.Name == "rain.mp3" && finding.Where == "assets/audio/rain.mp3" && finding.Why.Contains("WAV만 읽는다"));
        Assert.Contains(findings, finding => finding.Name == "wind.wav" && finding.Why.Contains("받지 않는 형식이다(형식 2 · 4비트)"));
        Assert.Contains(findings, finding => finding.Name == "door.wav" && finding.Why.Contains("소리 덩어리(data)가 없다"));
    }

    private static IReadOnlyList<Finding> Check(string project) => AssetChecks.Run(AssetLibrary.Read(project));
}
