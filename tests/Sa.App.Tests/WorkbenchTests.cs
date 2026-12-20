using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class WorkbenchTests
{
    private static void Run(Action<MainWindow, string, string> verify, int backgrounds = 1, bool tuned = true)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "ayame", "a", "01", 198, 360);
        FakeProject.AddExpression(project, "ayame", "b", "02", 198, 360);
        FakeProject.AddExpression(project, "ayame", "b", "03", 198, 360);
        string file = Path.Combine(project, "assets", "portraits", "ayame", "character.json");
        if (tuned) FakeProject.AddTunedCharacterFile(project, "ayame");
        for (int i = 0; i < backgrounds; i++)
            FakeProject.AddPicture(project, "backgrounds", $"scene_{i:000}", 64 + i, 48);
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.Uses(), new FakeOutside { Bin = new FakeBin(bench.Work) });
            window.Show();
            try
            {
                HeadlessUi.Pump(window.Editor.Matching);
                verify(window, project, file);
            }
            finally { window.Close(); }
        });
    }

    private static void Click(MainWindow window, string label)
    {
        var button = window.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == label);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void 자동저장_직전_추가된_그림도_다음_활성화에서_발견한다() => Run((window, project, _) =>
    {
        FakeProject.AddPicture(project, "backgrounds", "new_file");
        window.Editor.SetEditorNumber("자리 y", 270);
        window.Editor.FlushCharacterEdit();
        window.Editor.ReloadIfChanged();
        HeadlessUi.Pump(window.Editor.Matching);
        Assert.Contains("new_file", window.Editor.PictureSections[0].Keys);
    });

    [Fact]
    public void 미사용_정보는_점검_수에서_제외하고_그림으로_이동한다() => Run((window, _, _) =>
    {
        Assert.Equal("점검", window.Editor.TabTitles[3]);
        Assert.Equal("오류 0 · 경고 0 · 정보 2", window.Editor.CheckSummary);
        window.Editor.SelectTab(3);
        Dispatcher.UIThread.RunJobs();
        var group = window.GetVisualDescendants().OfType<Expander>().Single();
        Assert.False(group.IsExpanded);
        group.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        RenderShots.Save(window, "unused");
        Click(window, "이미지 보기");
        Click(window, "전체   1");
        Click(window, "배경   1");
        Assert.Equal(1, window.Editor.SelectedTab);
        Assert.EndsWith("scene_000.png", window.Editor.CurrentPicture);
        Click(window, "인물 미리보기 배경으로 선택");
        Assert.Equal(0, window.Editor.SelectedTab);
        Assert.Equal("scene_000", window.Editor.Stand!.Background);
    });

    [Fact]
    public void 한_드래그의_저장_여러_번을_한번에_취소하고_재실행한다() => Run((window, _, file) =>
    {
        string before = File.ReadAllText(file);
        window.Editor.ChooseStand("b", "03");
        window.Editor.BeginGesture();
        window.Editor.SetEditorNumber("배율", 0.6);
        window.Editor.FlushCharacterEdit();
        window.Editor.SetEditorNumber("배율", 0.7);
        window.Editor.EndGesture();
        Assert.Equal(0.7, CharacterFile.Read(file).Values.Scale);
        Click(window, "실행 취소");
        Assert.Equal(before, File.ReadAllText(file));
        Assert.Equal("03", window.Editor.Stand!.Expression);
        Click(window, "다시 실행");
        Assert.Equal(0.7, CharacterFile.Read(file).Values.Scale);
        window.Editor.TraverseHistory(false);
        window.Editor.SetExpressionName("03", "놀람");
        window.Editor.FlushCharacterEdit();
        window.Editor.TraverseHistory(true);
        Assert.Equal("놀람", CharacterFile.Read(file).Values.ExpressionNames["03"]);
        Assert.Equal(0.5, CharacterFile.Read(file).Values.Scale);
    });

    [Fact]
    public void 최초_설정의_취소와_재실행은_파일_유무까지_복원한다() => Run((window, _, file) =>
    {
        window.Editor.SetEditorNumber("자리 x", -35);
        window.Editor.FlushCharacterEdit();
        window.Editor.TraverseHistory(false);
        Assert.False(File.Exists(file));
        window.Editor.TraverseHistory(true);
        Assert.Equal(-35, CharacterFile.Read(file).Values.Offset.X);
    }, tuned: false);

    [Fact]
    public void 실행_취소_전에_바깥에서_바뀐_파일을_지킨다() => Run((window, project, file) =>
    {
        window.Editor.SetEditorNumber("배율", 0.25);
        window.Editor.FlushCharacterEdit();
        FakeProject.AddTunedCharacterFile(project, "ayame", "0.81");
        window.Editor.TraverseHistory(false);
        HeadlessUi.Pump(window.Editor.Matching);
        Assert.Equal(0.81, CharacterFile.Read(file).Values.Scale);
        Assert.Equal(0.81, window.Editor.CharacterEditor!.Values.Scale);
        window.Editor.TraverseHistory(false);
        Assert.Equal(0.81, CharacterFile.Read(file).Values.Scale);
    });

    [Fact]
    public void 새로_읽어도_표정과_그림_검색_결과가_유지된다() => Run((window, _, _) =>
    {
        window.Editor.ChooseStand("b", "03");
        window.Editor.SelectTab(1);
        Dispatcher.UIThread.RunJobs();
        var search = window.GetVisualDescendants().OfType<TextBox>().First(t => t.PlaceholderText == "이름 검색");
        search.Text = "025";
        Assert.EndsWith("scene_025.png", window.Editor.CurrentPicture);
        window.Editor.Reload();
        HeadlessUi.Pump(window.Editor.Matching);
        Assert.Equal("b", window.Editor.Stand!.Outfit);
        Assert.Equal("03", window.Editor.Stand.Expression);
        Assert.EndsWith("scene_025.png", window.Editor.CurrentPicture);
        Click(window, "확대 보기");
        Click(window, "← 목록");
        Click(window, "확대 보기");
        Assert.Single(window.GetVisualDescendants().OfType<ImageViewer>());
    }, 32);

    [Fact]
    public void 대량_그림은_보이는_행만_생성하고_작은_창에서도_원본을_표시한다() => Run((window, _, _) =>
    {
        window.Editor.SelectTab(1);
        Dispatcher.UIThread.RunJobs();
        var images = window.GetVisualDescendants().OfType<Image>().Count();
        Assert.InRange(images, 3, 90);
        RenderShots.Save(window, "browser");
        window.Width = 780;
        window.Height = 540;
        Dispatcher.UIThread.RunJobs();
        RenderShots.Save(window, "browser-small");
        window.Editor.SelectTab(0);
        Dispatcher.UIThread.RunJobs();
        RenderShots.Save(window, "character-small");
        var viewer = window.GetVisualDescendants().OfType<ImageViewer>().Single();
        Assert.True(viewer.Bounds.Height > 90);
        window.Width = 1180;
        window.Height = 760;
        Dispatcher.UIThread.RunJobs();
        RenderShots.Save(window, "character-editor");
    }, 200);
}
