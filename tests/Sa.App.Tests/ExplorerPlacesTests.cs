using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 머리의 단추 이름과 탭마다의 「탐색기에서 보기」(docs/PLAN.md §8.4 F1 ~ F3) — 단추의 이름은 하는 일이고, 재료를 넣고 바꾸는 일은 탐색기로 간다.
/// 탐색기는 가짜(<see cref="FakeOutside"/>)다. 프로젝트와 이름은 지어낸 것이다.
/// </summary>
public sealed class ExplorerPlacesTests
{
    [Fact]
    public void 연_프로젝트가_없으면_그냥_열기이고_탐색기와_새로_고침은_누를_수_없다()
    {
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(null);
            window.Show();

            try
            {
                Assert.Equal(
                    new[] { ("프로젝트 열기…", true), ("새로 고침", false), ("탐색기에서 보기", false) },
                    window.Editor.HeaderButtons.ToArray());
                Assert.Null(window.Editor.PickerStart);
                Assert.Empty(window.Editor.Places);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 프로젝트를_열면_다른_프로젝트_열기이고_고르는_창은_곁의_프로젝트에서_시작한다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None, new FakeOutside());
            window.Show();

            try
            {
                Assert.Equal(
                    new[] { ("다른 프로젝트 열기…", true), ("새로 고침", true), ("탐색기에서 보기", true) },
                    window.Editor.HeaderButtons.ToArray());
                Assert.Equal(Path.GetDirectoryName(project), window.Editor.PickerStart);

                RenderShots.Save(window, "header-buttons");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 탐색기에서_보기는_프로젝트_폴더를_연다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None, outside);
            window.Show();

            try
            {
                window.Editor.ExploreProject();

                Assert.Equal(new FolderSpot(project, Select: false), Assert.Single(outside.Revealed));
                Assert.Equal("탐색기에서 열었다 — 지어낸 작품", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 탭마다_재료를_넣을_폴더로_가는_단추가_있다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string assets = Path.Combine(project, "assets");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None, new FakeOutside());
            window.Show();

            try
            {
                IReadOnlyDictionary<string, FolderSpot> places = window.Editor.Places;

                Assert.Equal(new FolderSpot(Path.Combine(assets, "portraits"), false), places["인물"]);
                Assert.Equal(new FolderSpot(Path.Combine(assets, "portraits", "mina"), false), places["고른 인물"]);
                Assert.Equal(new FolderSpot(Path.Combine(assets, "backgrounds"), false), places["그림 배경"]);
                Assert.Equal(new FolderSpot(Path.Combine(assets, "cutin-panels"), false), places["그림 컷인 판"]);
                Assert.Equal(new FolderSpot(Path.Combine(assets, "popups"), false), places["그림 팝업"]);
                Assert.Equal(new FolderSpot(Path.Combine(assets, "emojis"), false), places["그림 이모지"]);
                Assert.Equal(new FolderSpot(Path.Combine(assets, "audio"), false), places["소리"]);

                // 고른 인물을 바꾸면 단추도 그 인물의 폴더로 간다.
                window.Editor.SelectCharacter("sora");
                Assert.Equal(new FolderSpot(Path.Combine(assets, "portraits", "sora"), false), window.Editor.Places["고른 인물"]);

                window.Editor.SelectTab(1);
                RenderShots.Save(window, "pictures-guide");
                window.Editor.SelectTab(2);
                RenderShots.Save(window, "sounds-guide");
                window.Editor.SelectTab(0);
                RenderShots.Save(window, "characters-guide");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 단추를_누르면_그_폴더를_열고_못_열면_까닭을_적는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeOutside outside = new();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None, outside);
            window.Show();

            try
            {
                window.Editor.PressPlace("그림 팝업");

                // 팝업 폴더는 아직 없다 — 넣을 자리를 연다(없으면 있는 위 폴더를 여는 것은 진짜 바깥의 일이다).
                Assert.Equal(new FolderSpot(Path.Combine(project, "assets", "popups"), false), Assert.Single(outside.Revealed));
                Assert.Equal("탐색기에서 열었다 — assets/popups", window.Editor.StatusText);

                outside.Problem = "탐색기를 열지 못했다 — 지어낸 까닭";
                window.Editor.PressPlace("소리");
                Assert.Equal("탐색기를 열지 못했다 — 지어낸 까닭", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 인물이_없어도_넣을_폴더로_가는_단추가_있다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None, new FakeOutside());
            window.Show();

            try
            {
                Assert.Empty(window.Editor.CharacterKeys);
                Assert.Equal(new FolderSpot(Path.Combine(project, "assets", "portraits"), false), window.Editor.Places["인물"]);
                Assert.False(window.Editor.Places.ContainsKey("고른 인물"));
            }
            finally
            {
                window.Close();
            }
        });
    }

    // 인물 둘 · 배경 하나 · 소리 하나 — 팝업 폴더는 없다.
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "sora", "a", "01");
        FakeProject.AddPicture(project, "backgrounds", "field");
        FakeProject.AddSound(project, "rain");
        return project;
    }
}
