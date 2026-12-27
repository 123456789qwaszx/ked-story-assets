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
        FakeProject.AddSound(project, "effects/wind");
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
        Assert.Equal("effects/bell", w.Editor.SoundKey);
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
        Assert.Equal(2, Visible<ListBox>(w, "CompactList").ItemCount);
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
        Assert.Equal("effects/bell", w.Editor.SoundKey);
        Assert.NotNull(Visible<ListBox>(w, "CompactList").SelectedItem);
    });
    private sealed class Device : IAudioOutput
    {
        public bool Closed { get; private set; }
        public void Dispose() => Closed = true;
        public void Enqueue(short[] samples) { }
        public bool TryFinish() => false;
        public void Pause(bool paused) { }
    }

    [Fact]
    public void 저장_대기와_확인창을_지키고_점검_후에도_되돌린다() => Browse((w, project, outside) =>
    {
        var editor = w.Editor;
        string file = Path.Combine(project, "assets/portraits/lily/character.json");
        FakeProject.AddTunedCharacterFile(project, "lily");
        editor.Reload();
        HeadlessUi.Pump(editor.Matching);
        editor.SetEditorNumber("배율", 0.7);
        w.ChangeMode(true);
        Assert.False(editor.IsCompact);
        Assert.Equal(0.5, CharacterFile.Read(file).Values.Scale);
        var frame = new DispatcherFrame();
        using var timeout = DispatcherTimer.RunOnce(() => frame.Continue = false, TimeSpan.FromMilliseconds(600));
        Dispatcher.UIThread.PushFrame(frame);
        Assert.Equal(0.7, CharacterFile.Read(file).Values.Scale);
        editor.ChooseStand(expression: "02", background: "시장/밤");
        Click(w, "CompactMode");
        Click(w, "CompactCheck");
        Assert.Equal(3, editor.SelectedTab);
        Click(w, "CompactMode");
        Click(w, "WideMode");
        Assert.Equal(0, editor.SelectedTab);
        Assert.Equal("02", editor.Stand!.Expression);
        Assert.Equal("시장/밤", editor.Stand.Background);
        editor.TraverseHistory(false);
        Assert.Equal(0.5, CharacterFile.Read(file).Values.Scale);
        editor.StartNewCharacter();
        w.ChangeMode(true);
        Assert.False(editor.IsCompact);
        editor.CloseSheet();
        Click(w, "CompactMode");
        Assert.Empty(outside.Started);
    });

    [Fact]
    public void 오디오는_직접_재생하고_숨기거나_떠날_때_해제한다()
    {
        List<Device> devices = [];
        Browse((w, _, _) =>
        {
            w.Editor.OpenAudio = _ => { var d = new Device(); devices.Add(d); return d; };
            Click(w, "CompactMode");
            Click(w, "CompactSection3");
            Assert.Empty(devices);
            Click(w, "CompactPlay");
            Assert.False(Assert.Single(devices).Closed);
            w.Editor.StopWorkspacePreview();
            Assert.True(devices[0].Closed);
            devices.Clear();
            Click(w, "CompactPlay");
            RenderShots.Save(w, "A02-audio");
            Click(w, "CompactStop");
            Assert.True(devices[0].Closed);
            Click(w, "CompactPlay");
            var list = Visible<ListBox>(w, "CompactList");
            list.SelectedIndex = list.ItemCount - 1;
            Update(w);
            Assert.Equal("effects/wind", w.Editor.SoundKey);
            Assert.True(devices[1].Closed);
            Click(w, "CompactPlay");
            Click(w, "CompactFold");
            Assert.True(devices[2].Closed);
            Click(w, "CompactFold");
            Click(w, "CompactPlay");
            Click(w, "CompactSection0");
            Assert.True(devices[3].Closed);
            Click(w, "CompactSection3");
            Click(w, "CompactPlay");
            Click(w, "WideMode");
            Assert.True(devices[4].Closed);
            Click(w, "CompactMode");
            Click(w, "CompactPlay");
            Assert.False(devices[5].Closed);
        });
        Assert.True(devices[5].Closed);
    }

    [Fact]
    public void 출력_장치_오류를_좁은_창에_표시한다() => Browse((w, _, _) =>
    {
        w.Editor.OpenAudio = _ => throw new IOException("장치 없음");
        Click(w, "CompactMode");
        Click(w, "CompactSection3");
        Click(w, "CompactPlay");
        Assert.Equal("장치 없음", Visible<TextBlock>(w, "CompactMessage").Text);
        Assert.Equal("재생", Visible<Button>(w, "CompactPlay").Content);
    });

    [Fact]
    public void 긴_목록에서_분류별_스크롤_위치를_복원한다() => Browse((w, project, _) =>
    {
        for (int i = 0; i < 42; i++)
            FakeProject.AddPicture(project, AssetProject.PopupsFolder, $"긴이름으로만든그림파일테스트화면_{i:D2}");
        w.Editor.Reload();
        HeadlessUi.Pump(w.Editor.Matching);
        Click(w, "CompactMode");
        Click(w, "CompactSection1");
        var scroll = Visible<ListBox>(w, "CompactList").FindDescendantOfType<ScrollViewer>()!;
        scroll.Offset = new(0, 175);
        Update(w);
        double offset = scroll.Offset.Y;
        Assert.True(offset > 0);
        Click(w, "CompactSection0");
        Click(w, "CompactSection1");
        scroll = Visible<ListBox>(w, "CompactList").FindDescendantOfType<ScrollViewer>()!;
        Assert.Equal(offset, scroll.Offset.Y, 1);
        RenderShots.Save(w, "A02-long");
    });
}
