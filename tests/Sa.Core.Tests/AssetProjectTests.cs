namespace Sa.Core.Tests;

/// <summary>프로젝트 루트 및 이름 검증.</summary>
public sealed class AssetProjectTests
{
    [Fact]
    public void 명세가_유효한_제작본만_열고_빈_프로젝트에_폴더를_만들지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string file = Path.Combine(project, AssetProject.FileName);
        string json = File.ReadAllText(file);
        Assert.Equal(project, AssetProject.Find(project));
        AssetLibrary.StampOf(project);
        AssetLibrary.Read(project);
        Assert.Empty(Directory.GetDirectories(project));

        foreach (string invalid in new[]
        {
            json.Replace("ked-project/2", "ked-project/1"),
            json.Insert(1, "\"distribution\":true,"),
            json.Insert(1, "\"name\":\"복제\","),
            json.Replace("projectId", "ProjectId"),
            json.Replace("1.0.0", "latest"),
            json.Replace("saveVersion\":1", "saveVersion\":0")
        })
        {
            File.WriteAllText(file, invalid);
            Assert.Null(AssetProject.Find(project));
        }
    }

    [Theory]
    [InlineData("index.json")]
    [InlineData("ch.progression.json")]
    [InlineData("scene.yarn")]
    public void 파일_크기와_시각이_같아도_재생본_변경을_감지한다(string file)
    {
        using Bench bench = new();
        var project = FakeProject.Make(bench.Work);
        var path = Path.Combine(project, "game", "script", file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "aaa");
        var modified = File.GetLastWriteTimeUtc(path);
        var stamp = AssetLibrary.StampOf(project);
        File.WriteAllText(path, "bbb");
        File.SetLastWriteTimeUtc(path, modified);
        Assert.NotEqual(stamp, AssetLibrary.StampOf(project));
    }

    [Fact]
    public void 프로젝트_루트만_받는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string expression = FakeProject.AddExpression(project, "mina", "a", "01");

        Assert.Equal(project, AssetProject.Find(project));
        Assert.Null(AssetProject.Find(Path.GetDirectoryName(expression)!));
        Assert.Null(AssetProject.Find(expression));
        Assert.Null(AssetProject.Find(Path.Combine(project, AssetProject.FileName)));
    }

    [Fact]
    public void 프로젝트_밖이면_없다고_답한다()
    {
        using Bench bench = new();

        Assert.Null(AssetProject.Find(bench.Work));
        Assert.Null(AssetProject.Find(Path.Combine(bench.Work, "없는-폴더")));
        Assert.Null(AssetProject.Find("\0"));
    }

    [Fact]
    public void 이름은_프로젝트_파일의_것이고_없으면_폴더_이름이다()
    {
        using Bench bench = new();
        string named = FakeProject.Make(bench.Work, "named", "모래 위의 시장");
        string unnamed = FakeProject.Make(bench.Work, "unnamed", name: null);
        string broken = FakeProject.Make(bench.Work, "broken");
        File.WriteAllText(Path.Combine(broken, AssetProject.FileName), "{ 깨진 글");

        Assert.Equal("모래 위의 시장", AssetProject.ReadName(named));
        Assert.Equal("unnamed", AssetProject.ReadName(unnamed));
        Assert.Equal("broken", AssetProject.ReadName(broken));
    }

    [Fact]
    public void 프로젝트에서_본_자리는_빗금으로_잇는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string expression = FakeProject.AddExpression(project, "mina", "a", "01");

        Assert.Equal("assets/portraits/mina/a/01.png", AssetProject.Relative(project, expression));
    }
}
