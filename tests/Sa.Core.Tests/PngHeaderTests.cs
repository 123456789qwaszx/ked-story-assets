namespace Sa.Core.Tests;

/// <summary>PNG의 머리에서 크기를 읽는다 — 그림을 풀지 않는다.</summary>
public sealed class PngHeaderTests
{
    [Fact]
    public void 크기를_읽는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "picture.png");
        File.WriteAllBytes(file, FakePng.Make(166, 184));

        Assert.True(PngHeader.TryReadSize(file, out int width, out int height));
        Assert.Equal((166, 184), (width, height));
    }

    [Fact]
    public void PNG가_아니거나_잘렸거나_없으면_거짓이다()
    {
        using Bench bench = new();
        string text = Path.Combine(bench.Work, "text.png");
        string cut = Path.Combine(bench.Work, "cut.png");
        File.WriteAllText(text, "PNG가 아닌 글이지만 스물네 바이트는 넘는다");
        File.WriteAllBytes(cut, FakePng.Make(8, 8)[..20]);

        Assert.False(PngHeader.TryReadSize(text, out _, out _));
        Assert.False(PngHeader.TryReadSize(cut, out _, out _));
        Assert.False(PngHeader.TryReadSize(Path.Combine(bench.Work, "없다.png"), out _, out _));
    }
}
