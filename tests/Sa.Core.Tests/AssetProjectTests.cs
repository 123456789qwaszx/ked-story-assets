namespace Sa.Core.Tests;

/// <summary>프로젝트 폴더를 찾고 이름을 읽는다 — 툴은 프로젝트 안의 어느 자리를 받아도 그 프로젝트를 연다.</summary>
public sealed class AssetProjectTests
{
    [Fact]
    public void 프로젝트_안의_폴더와_파일에서_위로_올라가_프로젝트를_찾는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string expression = FakeProject.AddExpression(project, "mina", "a", "01");

        Assert.Equal(project, AssetProject.Find(project));
        Assert.Equal(project, AssetProject.Find(Path.GetDirectoryName(expression)!));
        Assert.Equal(project, AssetProject.Find(expression));
        Assert.Equal(project, AssetProject.Find(Path.Combine(project, AssetProject.FileName)));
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
