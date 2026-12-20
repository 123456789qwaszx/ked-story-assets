using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 점검 줄의 다음에 갈 곳 — 「폴더에서 보기」 · 「인물 화면에서 보기」 · 「Story Tools에서 열기」. 프로세스는 가짜(<see cref="FakeOutside"/>)다.
/// 프로젝트와 대본이 부르는 것은 지어낸 것이다.
/// </summary>
public sealed class FindingActionTests
{
    private const string Scene = "game/story/moon/moon_01.yarn";

    [Fact]
    public void 줄마다_갈_수_있는_곳만_단추로_선다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, Scripts(), new FakeOutside());
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);

                FindingView background = View(window, "배경 dune_day");
                Assert.Equal(new[] { AssetsView.RevealAction, AssetsView.StoryToolsAction, AssetsView.MissingAction, "누락 파일 가져오기…" }, background.Actions.ToArray());

                FindingView face = View(window, "표정 hana · 옷 a · 09");
                Assert.Equal(new[] { AssetsView.RevealAction, AssetsView.CharacterAction, AssetsView.StoryToolsAction, "누락 파일 가져오기…" }, face.Actions.ToArray());

                FindingView file = View(window, "파일 harbor.jpg");
                Assert.Equal(new[] { AssetsView.RevealAction }, file.Actions.ToArray());

                window.Editor.SelectTab(3);
                RenderShots.Save(window, "check-actions");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 폴더에서_보기는_그_파일을_고르고_빠진_재료면_넣을_폴더를_연다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, Scripts(), outside);
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);

                window.Editor.Act(Index(window, "파일 harbor.jpg"), AssetsView.RevealAction);
                window.Editor.Act(Index(window, "배경 dune_day"), AssetsView.RevealAction);

                Assert.Equal(new FolderSpot(Path.Combine(project, "assets", "backgrounds", "harbor.jpg"), Select: true), outside.Revealed[0]);
                Assert.Equal(new FolderSpot(Path.Combine(project, "assets", "backgrounds"), Select: false), outside.Revealed[1]);
                Assert.Equal("탐색기에서 열었다 — assets/backgrounds", window.Editor.StatusText);

                outside.Problem = "탐색기를 열지 못했다 — 지어낸 까닭";
                window.Editor.Act(Index(window, "파일 harbor.jpg"), AssetsView.RevealAction);
                Assert.Equal("탐색기를 열지 못했다 — 지어낸 까닭", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 인물_화면에서_보기는_인물_탭에서_그_인물을_고른다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, Scripts(), new FakeOutside());
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);
                window.Editor.SelectCharacter("juno");
                window.Editor.SelectTab(3);

                window.Editor.Act(Index(window, "표정 hana · 옷 a · 09"), AssetsView.CharacterAction);

                Assert.Equal("hana", window.Editor.CharacterDetail?.Key);
                Assert.Equal(0, window.Editor.SelectedTab);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Story_Tools에서_열기는_이야기_폴더를_넘기고_줄은_알린다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, Scripts(), outside);
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);

                // 이야기 폴더가 아직 없다 — 넘길 것이 없다.
                window.Editor.Act(Index(window, "배경 dune_day"), AssetsView.StoryToolsAction);
                Assert.Empty(outside.Opened);
                Assert.Equal("이야기 폴더가 없다 — stories/moon/. Story Tools에서 열 것이 없다", window.Editor.StatusText);

                Directory.CreateDirectory(Path.Combine(project, "stories", "moon", "staging"));
                window.Editor.Act(Index(window, "배경 dune_day"), AssetsView.StoryToolsAction);

                Assert.Equal(Path.Combine(project, "stories", "moon"), Assert.Single(outside.Opened));
                Assert.Equal("Story Tools로 전송 · moon — 줄 mn01_007", window.Editor.StatusText);
                Assert.Equal("mn01_007", outside.LastLine);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // 지어낸 작품 — 인물 둘 · 배경 하나와 jpg 하나. 대본은 없는 배경 dune_day와 hana의 없는 표정 09를 부른다.
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "hana", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "hana");
        FakeProject.AddExpression(project, "juno", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "juno");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "night_lane");
        FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg", "jpg인 척");
        FakeProject.AddFile(project, Scene, "title: Moon_01\n---\n===\n");
        return project;
    }

    private static FakeScripts Scripts() => FakeScripts.Uses(
        new ScriptUse("background", "night_lane", "moon", Scene, "mn01_001", "bg_spawn"),
        new ScriptUse("background", "dune_day", "moon", Scene, "mn01_007", "bg_sprite"),
        new ScriptUse("character", "hana", "moon", Scene, "mn01_001", "cast"),
        new ScriptUse("character", "juno", "moon", Scene, "mn01_001", "cast"),
        new ScriptUse("face", "09", "moon", Scene, "mn01_003", "face", "hana", "a"));

    private static FindingView View(MainWindow window, string title) => Assert.Single(window.Editor.FindingViews, view => view.Title == title);

    private static int Index(MainWindow window, string title) => window.Editor.FindingViews.ToList().FindIndex(view => view.Title == title);
}
