using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 인물 탭의 옷마다 값(N3 — docs/PLAN.md §8.10 · 플레이어 0.5부터) — 옷마다 한 줄: 배율 · 서는 자리 · 이모지의 자리 ·
/// 「화면 높이에 맞추기」 · 「인물 값 따르기」. 옷에 적지 않은 칸은 흐리게 인물의 값을 보이고, 고치면 그 칸만 옷의 값이 된다.
/// 프로젝트 · 인물 · 값은 지어낸 것이다(그림 높이 1845 · 2022는 견본의 그림과 같은 높이일 뿐이다).
/// </summary>
public sealed class OutfitEditTests
{
    [Fact]
    public void 옷의_배율만_고치면_그_칸만_옷의_값이_되고_자리는_인물을_따른다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = CharacterFilePath(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                Assert.Equal("기본값 사용 중 · 수정하면 이 의상에만 적용", window.Editor.OutfitStateText("b"));
                Assert.Equal((true, true), window.Editor.OutfitFollowing("b"));
                Assert.Equal((0.5, 0, 200), window.Editor.OutfitShown("b"));

                window.Editor.SetEditorNumber("옷 b 배율", 0.4);
                window.Editor.FlushCharacterEdit();

                CharacterValues values = CharacterFile.Read(file).Values;
                Assert.Equal(new OutfitAnchor(0.4, null), values.OutfitAnchors["b"]);
                Assert.Equal((false, true), window.Editor.OutfitFollowing("b"));
                Assert.Equal("배율 개별 설정 · 위치 기본값", window.Editor.OutfitStateText("b"));

                // 인물의 자리를 고치면 따르던 칸이 따라온다 — 옷의 값으로 치지 않는다.
                window.Editor.SetEditorNumber("자리 y", 150);
                window.Editor.FlushCharacterEdit();

                Assert.Equal((0.4, 0, 150), window.Editor.OutfitShown("b"));
                Assert.Equal((true, true), window.Editor.OutfitFollowing("a"));
                Assert.Equal(new OutfitAnchor(0.4, null), CharacterFile.Read(file).Values.OutfitAnchors["b"]);
                Assert.False(CharacterFile.Read(file).Values.OutfitAnchors.ContainsKey("a"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 옷의_자리를_고치면_x_y가_함께_옷의_값이_된다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = CharacterFilePath(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SetEditorNumber("옷 b 자리 y", 180);
                window.Editor.FlushCharacterEdit();

                Assert.Equal(new OutfitAnchor(null, new Point2(0, 180)), CharacterFile.Read(file).Values.OutfitAnchors["b"]);
                Assert.Equal((true, false), window.Editor.OutfitFollowing("b"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 인물_값_따르기는_옷의_배율과_자리를_걷고_이모지는_지킨다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = CharacterFilePath(project);
        File.WriteAllText(file, """{ "format": "ked-character/1", "scale": 0.5, "offset": [0, 200], "outfits": { "b": { "scale": 0.4, "offset": [0, 180], "emoji": [0, 760] } } }""");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                Assert.Equal("배율과 위치 개별 설정", window.Editor.OutfitStateText("b"));
                Assert.Equal((0.4, 0, 180), window.Editor.OutfitShown("b"));

                window.Editor.PressOutfitFollow("b");
                window.Editor.FlushCharacterEdit();

                CharacterValues values = CharacterFile.Read(file).Values;
                Assert.Empty(values.OutfitAnchors);
                Assert.Equal(new Point2(0, 760), values.OutfitEmoji["b"]);
                Assert.Equal((true, true), window.Editor.OutfitFollowing("b"));
                Assert.Equal((0.5, 0, 200), window.Editor.OutfitShown("b"));
                Assert.Equal("기본값 사용 중 · 수정하면 이 의상에만 적용", window.Editor.OutfitStateText("b"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 옷의_화면_높이에_맞추기는_그_옷의_첫_표정으로_셈해_곧_쓴다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = CharacterFilePath(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.PressOutfitFit("b");

                Assert.False(window.Editor.HasPendingEdit);
                Assert.Equal(new OutfitAnchor(0.534125, new Point2(0, 251.5727)), CharacterFile.Read(file).Values.OutfitAnchors["b"]);
                Assert.Equal("높이 맞춤 · 의상 b · 표정 01 (2022px) · 배율 0.534125 · 위치 Y 251.5727", window.Editor.StatusText);

                // 인물의 값은 그대로다.
                Assert.Equal(0.5, CharacterFile.Read(file).Values.Scale);
                Assert.Equal((0.534125, 0, 251.5727), window.Editor.OutfitShown("b"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 옷의_이모지는_옷의_줄에서_고친다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = CharacterFilePath(project);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SetEditorToggle("옷 b 이모지", true);
                window.Editor.SetEditorNumber("옷 b 이모지 y", 760);
                window.Editor.FlushCharacterEdit();

                CharacterValues values = CharacterFile.Read(file).Values;
                Assert.Equal(760, values.OutfitEmoji["b"].Y);
                Assert.Empty(values.OutfitAnchors);
                Assert.Equal("기본값 사용 중 · 수정하면 이 의상에만 적용", window.Editor.OutfitStateText("b"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 옷이_하나뿐인_인물은_옷의_줄이_없다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SelectCharacter("sora");

                Assert.Null(window.Editor.OutfitStateText("a"));
                Assert.Null(window.Editor.OutfitNoticeText);
                Assert.DoesNotContain(window.Editor.CharacterEditor!.Fields, field => field.StartsWith("옷 ", StringComparison.Ordinal));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 깔린_플레이어가_0_5보다_낮으면_알린다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string oldPlayer = MakePlayer(bench.Work, "0.4.0");
        string newPlayer = MakePlayer(bench.Work, "0.5.0");

        HeadlessUi.Run(() =>
        {
            MainWindow old = Open(project, new FakeOutside { Player = oldPlayer });

            try
            {
                Assert.StartsWith("깔린 플레이어는 0.4.0이다", old.Editor.OutfitNoticeText);

                RenderShots.Save(old, "n3-outfits");
            }
            finally
            {
                old.Close();
            }

            MainWindow fresh = Open(project, new FakeOutside { Player = newPlayer });

            try
            {
                Assert.StartsWith("옷마다의 배율 · 서는 자리는 플레이어 0.5부터 읽는다", fresh.Editor.OutfitNoticeText);
            }
            finally
            {
                fresh.Close();
            }
        });
    }

    private static string CharacterFilePath(string project) => Path.Combine(project, "assets", "portraits", "mina", "character.json");

    private static MainWindow Open(string project, FakeOutside? outside = null)
    {
        MainWindow window = new(project, FakeScripts.None, outside ?? new FakeOutside());
        window.Show();
        HeadlessUi.Pump(window.Editor.Matching);
        window.Editor.SelectCharacter("mina");
        return window;
    }

    // 가짜 플레이어 — 지어낸 폴더의 빈 실행 파일과 곁의 release.json(판).
    private static string MakePlayer(string work, string version)
    {
        string folder = Path.Combine(work, "player-" + version);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, PlayerLink.ReleaseFileName), $$"""{ "format": "ked-release/1", "version": "{{version}}" }""");
        string player = Path.Combine(folder, "KedPlayer.exe");
        File.WriteAllText(player, string.Empty);
        return player;
    }

    // mina — 옷 셋(a · c 1845 · b 2022) · 값을 맞춘 인물(배율 0.5 · 자리 (0, 200)), sora — 옷 하나 · 인물 파일이 없다.
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "01", width: 1000, height: 1845);
        FakeProject.AddExpression(project, "mina", "b", "01", width: 1000, height: 2022);
        FakeProject.AddExpression(project, "mina", "c", "01", width: 1000, height: 1845);
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddExpression(project, "sora", "a", "01", width: 1000, height: 1845);
        return project;
    }
}
