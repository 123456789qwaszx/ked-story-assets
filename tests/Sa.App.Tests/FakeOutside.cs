using Sa.Core;

namespace Sa.App.Tests;

/// <summary>
/// 가짜 바깥 — 탐색기 · Story Tools · 플레이어를 켜지 않고, 무엇을 열라고 했는지만 적는다. <see cref="Problem"/>이면 못 한 것으로 답한다.
/// 플레이어의 자리는 <see cref="Player"/>다(이 PC의 자리 파일을 읽지 않는다).
/// </summary>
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

    public string? LastLine { get; private set; }
    public string? OpenStoryTools(string path, string? line = null)
    {
        Opened.Add(path);
        LastLine = line;
        return Problem;
    }

    public string? Player { get; set; }

    public List<(string Player, IReadOnlyList<string> Arguments)> Started { get; } = [];

    public string? FindPlayer(out string why)
    {
        why = Player is null ? "가짜 바깥에 플레이어가 없다" : string.Empty;
        return Player;
    }

    public string? StartPlayer(string player, IReadOnlyList<string> arguments)
    {
        Started.Add((player, arguments));
        return Problem;
    }

    /// <summary>휴지통 — 주지 않으면 휴지통에 보낼 수 없는 바깥이다(지우지 않는다).</summary>
    public Sa.Core.Tests.FakeBin? Bin { get; set; }

    public string? Trash(string path) => Bin?.Trash(path) ?? (Bin is null ? "가짜 바깥에 휴지통이 없다" : null);
}
