using System.Text.Json;

namespace Sa.Core.Tests;

/// <summary>
/// 「플레이어에 세워 보기」의 차례(docs/PLAN.md §8.7 M2b — Story Tools의 「재생」과 같다 · 런타임 docs/PLAN_player.md §5.3 · §5.5).
/// 진짜 플레이어 · 이 PC의 자리 파일 · 진짜 프로세스를 쓰지 않는다 — 플레이어의 자리와 켜기는 가짜 바깥이 답하고,
/// 켜져 있음은 지어낸 프로젝트의 잠금을 이 시험이 쥐어 지어낸다. 인물 · 배경의 이름은 지어낸 것이다.
/// </summary>
public sealed class PlayerLinkTests : IDisposable
{
    private readonly Bench _bench = new();
    private readonly string _project;
    private readonly PlayerSide _outside = new();

    public PlayerLinkTests()
    {
        _project = FakeProject.Make(_bench.Work);
        Directory.CreateDirectory(Path.Combine(_project, ".ked"));
    }

    public void Dispose() => _bench.Dispose();

    private static readonly StandRequest Kai = new(new StandFigure("kai", "a", "03"), "field", new StandFigure("rin"));

    // 가짜 플레이어 — 지어낸 폴더의 빈 실행 파일. 곁에 release.json(판)을 둘 수 있다.
    private string MakePlayer(string? version)
    {
        string folder = Path.Combine(_bench.Work, "player", version ?? "손으로-지은");
        Directory.CreateDirectory(folder);
        string player = Path.Combine(folder, "KedPlayer.exe");
        File.WriteAllText(player, string.Empty);

        if (version is not null)
        {
            File.WriteAllText(Path.Combine(folder, PlayerLink.ReleaseFileName),
                $$"""{ "format": "ked-release/1", "tool": "ked-presentation-runtime", "version": "{{version}}" }""");
        }

        _outside.Player = player;
        return player;
    }

    // 플레이어가 켜져 있다 — 잠금을 쓰기로 열어 쥔다(플레이어가 하는 그대로).
    private FileStream HoldLock() =>
        new(Path.Combine(_project, PlayerLink.LockFileName), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);

    private string RequestPath => Path.Combine(_project, PlayerLink.RequestFileName);

    [Fact]
    public void 꺼져_있으면_명령줄로_켠다()
    {
        string player = MakePlayer("0.4.0");

        PlayerLinkResult result = PlayerLink.Stand(_project, Kai, _outside);

        Assert.True(result.Done, result.Message);
        Assert.Equal("플레이어를 켜며 세운다 — kai · a · 03 · 배경 field · 곁에 rin", result.Message);
        (string started, IReadOnlyList<string> arguments) = Assert.Single(_outside.Started);
        Assert.Equal(player, started);
        Assert.Equal(["--project", _project, "--ked-launch", "stand", "--stand", "kai:a:03", "--background", "field", "--beside", "rin"], arguments);
        Assert.False(File.Exists(RequestPath));
    }

    [Fact]
    public void 남은_잠금_파일만으로는_켜져_있지_않다()
    {
        MakePlayer("0.4.0");
        File.WriteAllText(Path.Combine(_project, PlayerLink.LockFileName), string.Empty);

        Assert.False(PlayerLink.IsRunning(_project));
        Assert.True(PlayerLink.Stand(_project, Kai, _outside).Done);
        Assert.Single(_outside.Started);
    }

    [Fact]
    public void 켜져_있으면_요청_파일을_한_번에_바꿔_쓰고_켜지_않는다()
    {
        MakePlayer("0.4.1");
        File.WriteAllText(RequestPath, """{ "line": "line:old" }""");

        using (HoldLock())
        {
            Assert.True(PlayerLink.IsRunning(_project));

            PlayerLinkResult result = PlayerLink.Stand(_project, Kai, _outside);

            Assert.True(result.Done, result.Message);
            Assert.StartsWith("켜 둔 플레이어에 세웠다", result.Message);
        }

        Assert.Empty(_outside.Started);
        Assert.False(File.Exists(RequestPath + ".tmp"));

        using JsonDocument request = JsonDocument.Parse(File.ReadAllText(RequestPath));
        JsonElement stand = request.RootElement.GetProperty("stand");
        Assert.Equal("kai", stand.GetProperty("character").GetString());
        Assert.Equal("a", stand.GetProperty("outfit").GetString());
        Assert.Equal("03", stand.GetProperty("expression").GetString());
        Assert.Equal("field", stand.GetProperty("background").GetString());
        Assert.Equal("rin", stand.GetProperty("beside").GetProperty("character").GetString());
        Assert.False(stand.GetProperty("beside").TryGetProperty("outfit", out _));
        Assert.False(request.RootElement.TryGetProperty("line", out _));
    }

    [Fact]
    public void 플레이어의_자리를_몰라도_켜져_있으면_요청을_쓴다()
    {
        // 에디터의 재생은 자리를 적지 않는다 — 잠금은 쥔다.
        using (HoldLock())
        {
            Assert.True(PlayerLink.Stand(_project, new StandRequest(new StandFigure("kai")), _outside).Done);
        }

        Assert.Contains("\"character\": \"kai\"", File.ReadAllText(RequestPath));
    }

    [Fact]
    public void 꺼져_있고_자리를_모르면_까닭을_답한다()
    {
        PlayerLinkResult result = PlayerLink.Stand(_project, Kai, _outside);

        Assert.False(result.Done);
        Assert.Equal("플레이어를 찾지 못했다 — 가짜 바깥에 플레이어가 없다", result.Message);
    }

    [Fact]
    public void 옛_플레이어는_켜지도_쓰지도_않는다()
    {
        MakePlayer("0.3.0");

        using (HoldLock())
        {
            PlayerLinkResult running = PlayerLink.Stand(_project, Kai, _outside);
            Assert.False(running.Done);
            Assert.Equal("플레이어 0.4 이상이 필요하다 — 깔린 판은 0.3.0이다. 런처에서 Player를 받는다.", running.Message);
        }

        Assert.False(PlayerLink.Stand(_project, Kai, _outside).Done);
        Assert.Empty(_outside.Started);
        Assert.False(File.Exists(RequestPath));
    }

    [Fact]
    public void 판을_모르는_플레이어는_그대로_켠다()
    {
        MakePlayer(null);

        Assert.Null(PlayerLink.ReadVersion(_outside.Player!));
        Assert.True(PlayerLink.Stand(_project, Kai, _outside).Done);
        Assert.Single(_outside.Started);
    }

    [Fact]
    public void 켜지_못하면_까닭을_답한다()
    {
        MakePlayer("0.4.0");
        _outside.Problem = "플레이어를 켜지 못했다 — 지어낸 까닭";

        PlayerLinkResult result = PlayerLink.Stand(_project, Kai, _outside);

        Assert.False(result.Done);
        Assert.Equal("플레이어를 켜지 못했다 — 지어낸 까닭", result.Message);
    }

    [Theory]
    [InlineData("kai", null, null, "kai")]
    [InlineData("kai", "a", null, "kai:a")]
    [InlineData("kai", null, "03", "kai::03")]
    [InlineData("kai", "sit", "03", "kai:sit:03")]
    public void 명령줄의_꼴은_인물_옷_표정을_쌍점으로_잇는다(string character, string? outfit, string? expression, string argument)
        => Assert.Equal(argument, new StandFigure(character, outfit, expression).Argument);

    [Fact]
    public void 비운_칸은_요청에도_명령줄에도_적지_않는다()
    {
        StandRequest alone = new(new StandFigure("kai"));

        Assert.Equal(["--project", "/p", "--ked-launch", "stand", "--stand", "kai"], alone.Arguments("/p"));
        using var json = JsonDocument.Parse(alone.ToJson());
        Assert.Equal("stand", json.RootElement.GetProperty("kedLaunch").GetString());
        Assert.True(Guid.TryParseExact(json.RootElement.GetProperty("studioRequest").GetString(), "N", out _));
        Assert.Equal("kai", json.RootElement.GetProperty("stand").GetProperty("character").GetString());
    }

    private sealed class PlayerSide : IOutside
    {
        public string? Player { get; set; }

        public string? Problem { get; set; }

        public List<(string Player, IReadOnlyList<string> Arguments)> Started { get; } = [];

        public string? Reveal(FolderSpot spot) => throw new InvalidOperationException("세워 보기는 탐색기를 열지 않는다");

        public string? OpenStoryTools(string path, string? line = null) => throw new InvalidOperationException("세워 보기는 Story Tools를 켜지 않는다");

        public string? FindPlayer(out string why)
        {
            why = Player is null ? "가짜 바깥에 플레이어가 없다" : string.Empty;
            return Player;
        }

        public string? Trash(string path) => "이 시험에서는 휴지통을 쓰지 않는다";

        public string? StartPlayer(string player, IReadOnlyList<string> arguments)
        {
            Started.Add((player, arguments));
            return Problem;
        }
    }
}
