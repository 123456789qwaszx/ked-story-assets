using Sa.Core;

namespace Sa.App.Tests;

internal sealed class FakeOutside : IOutside
{
    public List<string> Opened { get; } = [];

    public string? Problem { get; set; }

    public string? LastLine { get; private set; }
    public string? OpenStoryTools(string path, string? line = null)
    {
        Opened.Add(path);
        LastLine = line;
        return Problem;
    }

    /// <summary>휴지통 — 주지 않으면 휴지통에 보낼 수 없는 바깥이다(지우지 않는다).</summary>
    public Sa.Core.Tests.FakeBin? Bin { get; set; }

    public string? Trash(string path) => Bin?.Trash(path) ?? (Bin is null ? "가짜 바깥에 휴지통이 없다" : null);
}
