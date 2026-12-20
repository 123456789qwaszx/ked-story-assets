using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class CompactTests
{
    private static void Update(Window w)
    {
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
    }

    private static T Visible<T>(Window w, string name) where T : Control =>
        w.GetVisualDescendants().OfType<T>().Single(c => c.Name == name && c.IsEffectivelyVisible);

    private static void Click(Window w, string name)
    {
        var button = Visible<Button>(w, name);
        Assert.True(button.IsEffectivelyEnabled);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Update(w);
    }

    private static void Browse(Action<MainWindow,string,FakeOutside> test)
    {
        using var bench = new Bench();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "lily", "a", "01");
        FakeProject.AddExpression(project, "lily", "a", "02");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "시장/낮");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "시장/밤");
        FakeProject.AddPicture(project, AssetProject.PopupsFolder, "밤");
        FakeProject.AddSound(project, "effects/bell");
        var outside = new FakeOutside();
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, FakeScripts.None, outside);
            w.Show();
            try
            {
                HeadlessUi.Pump(w.Editor.Matching);
                Update(w);
                test(w, project, outside);
            }
            finally { w.Close(); }
        });
    }

    [Theory]
    [InlineData(280)]
    [InlineData(320)]
    [InlineData(360)]
    public void 탐색_너비와_분류를_바꿔도_선택과_원본을_지킨다(int width) => Browse((w, project, outside) =>
    {
        string[] files() => Directory.GetFiles(project, "*", SearchOption.AllDirectories).Order().ToArray();
        var before = files().ToDictionary(f => f, File.ReadAllBytes);
        w.Editor.ChooseStand(expression: "02");
        Click(w, "CompactMode");
        w.Width = width;
        w.Height = width == 280 ? 420 : 700;
        Update(w);
        Assert.True(w.Editor.IsCompact);
        Assert.Equal(280, w.MinWidth);
        Assert.Equal("02", w.Editor.Stand!.Expression);
        Click(w, "CompactSection0");
        var search = Visible<TextBox>(w,"CompactSearch");
        search.Text = "없는 그림";
        Update(w);
        Assert.Null(Visible<ContentControl>(w,"CompactPreview").Content);
        search.Text = "시장/밤";
        search.Focus();
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Update(w);
        Assert.EndsWith("밤.png", w.Editor.CurrentPicture);
        Click(w, "CompactSection1");
        Assert.Contains("popups", w.Editor.CurrentPicture);
        Click(w, "CompactSection3");
        Assert.Equal("audio/effects/bell", w.Editor.SoundKey);
        Click(w, "CompactSection0");
        Assert.Equal("시장/밤", search.Text);
        Assert.Contains("backgrounds", w.Editor.CurrentPicture);
        Assert.True(Visible<ListBox>(w,"CompactList").Bounds.Height > 50);
        RenderShots.Save(w, $"A01-{width}");
        var list = Visible<ListBox>(w, "CompactList");
        double height = list.Bounds.Height;
        Click(w, "CompactFold");
        Assert.True(list.Bounds.Height > height);
        Click(w, "CompactFold");
        Click(w, "WideMode");
        Assert.Equal(1, w.Editor.SelectedTab);
        Assert.EndsWith("밤.png", w.Editor.CurrentPicture);
        Click(w, "CompactMode");
        Assert.Equal("시장/밤", search.Text);
        Assert.Empty(outside.Started);
        Assert.Empty(outside.Opened);
        Assert.Equal(before.Keys.Order(), files());
        foreach (var (path, bytes) in before) Assert.Equal(bytes, File.ReadAllBytes(path));
    });

    [Fact]
    public void 폴더를_접고_다른_분류에_다녀온다() => Browse((w, _, _) =>
    {
        Click(w, "CompactMode");
        Click(w, "CompactSection0");
        var list = Visible<ListBox>(w, "CompactList");
        var folder = list.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString()?.EndsWith("시장") == true);
        folder.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Update(w);
        Click(w, "CompactSection1");
        Click(w, "CompactSection0");
        Assert.Equal(2, list.ItemCount);
        Assert.Null(Visible<ContentControl>(w, "CompactPreview").Content);
    });

    [Fact]
    public void 통합_검색으로_다른_분류의_파일을_선택한다() => Browse((w, _, _) =>
    {
        Click(w, "CompactMode");
        w.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
        Update(w);
        var box = Visible<TextBox>(w, "GlobalQuery");
        box.Text = "bell";
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Update(w);
        Assert.Equal(2, w.Editor.SelectedTab);
        Assert.Equal("audio/effects/bell", w.Editor.SoundKey);
        Assert.NotNull(Visible<ListBox>(w, "CompactList").SelectedItem);
    });
}
