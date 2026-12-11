using Sa.Core;

namespace Sa.App.Tests;

/// <summary>가짜 바깥 — 탐색기 · Story Tools를 켜지 않고, 무엇을 열라고 했는지만 적는다. <see cref="Problem"/>이면 못 한 것으로 답한다.</summary>
internal sealed class FakeOutside : IOutside
{
    public List<FolderSpot> Revealed { get; } = [];

    public List<string> Opened { get; } = [];

    public string? Problem { get; set; }

    public string? Reveal(FolderSpot spot)
    {
        Revealed.Add(spot);
        return Problem;
    }

    public string? OpenStoryTools(string path)
    {
        Opened.Add(path);
        return Problem;
    }
}
