using System.Text.Json;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 인물 탭의 「플레이어에 세워 보기」(docs/PLAN.md §8.7 · M2b) — 고른 인물 · 옷 · 표정 · 배경 · 곁에 세울 인물을 플레이어에 말한다.
/// 플레이어는 가짜 바깥이 답한다(이 PC의 자리 파일 · 진짜 프로세스를 쓰지 않는다). 프로젝트 · 인물 · 배경은 지어낸 것이다.
/// </summary>
public sealed class StandTests
{
    [Fact]
    public void 옷_표정은_첫_것에서_시작하고_옷을_바꾸면_그_옷의_표정이다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside());

            try
            {
                StandView stand = window.Editor.Stand!;
                Assert.Equal(["a", "b"], stand.Outfits);
                Assert.Equal("a", stand.Outfit);
                Assert.Equal(["02", "05"], stand.Expressions);
                Assert.Equal("02", stand.Expression);
                Assert.Equal(["field", "town/gate"], stand.Backgrounds);
                Assert.Equal(["sora"], stand.Besides);
                Assert.Null(stand.Background);
                Assert.Null(stand.Beside);

                window.Editor.ChooseStand(outfit: "b");
                Assert.Equal(["07"], window.Editor.Stand!.Expressions);
                Assert.Equal("07", window.Editor.Stand.Expression);

                RenderShots.Save(window, "characters-stand");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 꺼져_있으면_고른_것으로_플레이어를_켠다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new() { Player = MakePlayer(bench.Work) };

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, outside);

            try
            {
                window.Editor.ChooseStand(expression: "05", background: "town/gate", beside: "sora");
                window.Editor.PressStand();

                (string player, IReadOnlyList<string> arguments) = Assert.Single(outside.Started);
                Assert.Equal(outside.Player, player);
                Assert.Equal(["--project", project, "--ked-launch", "stand", "--stand", "mina:a:05", "--background", "town/gate", "--beside", "sora"], arguments);
                Assert.Equal("플레이어를 켜며 세운다 — mina · a · 05 · 배경 town/gate · 곁에 sora", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 켜져_있으면_요청_파일을_쓰고_배경과_곁은_다른_인물을_골라도_지킨다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new() { Player = MakePlayer(bench.Work) };

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, outside);

            try
            {
                window.Editor.ChooseStand(background: "field", beside: "sora");
                window.Editor.SelectCharacter("sora");

                // sora의 곁에는 sora가 없다 — 혼자로 돌아간다. 배경은 지킨다.
                Assert.Equal("field", window.Editor.Stand!.Background);
                Assert.Null(window.Editor.Stand.Beside);
                Assert.Equal(["mina"], window.Editor.Stand.Besides);

                Directory.CreateDirectory(Path.Combine(project, ".ked"));
                using (new FileStream(Path.Combine(project, PlayerLink.LockFileName), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    window.Editor.PressStand();
                }

                Assert.Empty(outside.Started);
                Assert.Equal("켜 둔 플레이어에 세웠다 — sora · a · 01 · 배경 field", window.Editor.StatusText);

                using JsonDocument request = JsonDocument.Parse(File.ReadAllText(Path.Combine(project, PlayerLink.RequestFileName)));
                JsonElement stand = request.RootElement.GetProperty("stand");
                Assert.Equal("sora", stand.GetProperty("character").GetString());
                Assert.Equal("01", stand.GetProperty("expression").GetString());
                Assert.Equal("field", stand.GetProperty("background").GetString());
                Assert.False(stand.TryGetProperty("beside", out _));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 세우기_앞에_기다리던_고침을_먼저_쓴다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");
        FakeOutside outside = new() { Player = MakePlayer(bench.Work) };

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, outside);

            try
            {
                window.Editor.SetEditorNumber("배율", 0.75);
                Assert.True(window.Editor.HasPendingEdit);

                window.Editor.PressStand();

                // 플레이어가 켜질 때 읽는 값은 방금 넣은 값이다.
                Assert.False(window.Editor.HasPendingEdit);
                Assert.Equal(0.75, CharacterFile.Read(file).Values.Scale);
                Assert.Single(outside.Started);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 플레이어를_찾지_못하면_알림_줄에_까닭을_적는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new();

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, outside);

            try
            {
                window.Editor.PressStand();

                Assert.Empty(outside.Started);
                Assert.Equal("플레이어를 찾지 못했다 — 가짜 바깥에 플레이어가 없다", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static MainWindow Open(string project, FakeOutside outside)
    {
        MainWindow window = new(project, FakeScripts.None, outside);
        window.Show();
        HeadlessUi.Pump(window.Editor.Matching);
        return window;
    }

    // 가짜 플레이어 — 지어낸 폴더의 빈 실행 파일과 판(0.4.0).
    private static string MakePlayer(string work)
    {
        string folder = Path.Combine(work, "player");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, PlayerLink.ReleaseFileName), """{ "format": "ked-release/1", "version": "0.4.0" }""");
        string player = Path.Combine(folder, "KedPlayer.exe");
        File.WriteAllText(player, string.Empty);
        return player;
    }

    // mina — 옷 a(02 · 05) · b(07) · 값을 맞춘 인물. sora — 옷 하나(01). 배경 둘(하나는 하위 폴더).
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "02");
        FakeProject.AddExpression(project, "mina", "a", "05");
        FakeProject.AddExpression(project, "mina", "b", "07");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddExpression(project, "sora", "a", "01");
        FakeProject.AddPicture(project, "backgrounds", "field");
        FakeProject.AddPicture(project, "backgrounds", "town/gate");
        return project;
    }
}
