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
        Assert.Equal(320, w.Width);
        Assert.True(w.Editor.OpenAsset("assets/portraits/lily/a/02.png"));
        w.Width = width;
        w.Height = width == 280 ? 420 : 700;
        Update(w);
        Assert.Equal(280, w.MinWidth);
        Assert.EndsWith("02.png", w.Editor.SelectedFile);
        Click(w, "CompactSection0");
        var search = Visible<TextBox>(w,"CompactSearch");
        search.Text = "없는 그림";
        Update(w);
        Assert.Null(Visible<ContentControl>(w,"CompactPreview").Content);
        search.Text = "시장/밤";
        search.Focus();
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Update(w);
        Assert.EndsWith("밤.png", w.Editor.SelectedFile);
        Click(w, "CompactSection1");
        Assert.Contains("popups", w.Editor.SelectedFile);
        Click(w, "CompactSection3");
        Assert.EndsWith("bell.wav", w.Editor.SelectedFile);
        Click(w, "CompactSection0");
        Assert.Equal("시장/밤", search.Text);
        Assert.Contains("backgrounds", w.Editor.SelectedFile);
        Assert.True(Visible<ListBox>(w,"CompactList").Bounds.Height > 50);
        RenderShots.Save(w, $"A01-{width}");
        var list = Visible<ListBox>(w, "CompactList");
        double height = list.Bounds.Height;
        Click(w, "CompactFold");
        Assert.True(list.Bounds.Height > height);
        Click(w, "CompactFold");
        w.Width = 1180;
        Update(w);
        Assert.Same(list, Visible<ListBox>(w, "CompactList"));
        Assert.EndsWith("밤.png", w.Editor.SelectedFile);
        Assert.Equal("시장/밤", search.Text);
        Assert.Empty(outside.Opened);
        Assert.Equal(before.Keys.Order(), files());
        foreach (var (path, bytes) in before) Assert.Equal(bytes, File.ReadAllBytes(path));
    });

    [Fact]
    public void 폴더를_접고_다른_분류에_다녀온다() => Browse((w, _, _) =>
    {
        Click(w, "CompactSection0");
        var list = Visible<ListBox>(w, "CompactList");
        var folder = list.GetVisualDescendants().OfType<Button>().Single(b => (b.Content as TextBlock)?.Text?.EndsWith("시장") == true);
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
        w.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
        Update(w);
        var box = Visible<TextBox>(w, "GlobalQuery");
        box.Text = "bell";
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Update(w);
        Assert.EndsWith("bell.wav", w.Editor.SelectedFile);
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
    public void 오디오는_직접_재생하고_숨기거나_떠날_때_해제한다()
    {
        List<Device> devices = [];
        Browse((w, _, _) =>
        {
            w.Editor.OpenAudio = _ => { var d = new Device(); devices.Add(d); return d; };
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
            Assert.EndsWith("wind.wav", w.Editor.SelectedFile);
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
            Click(w, "CompactUses");
            Assert.True(devices[4].Closed);
            Click(w, "CompactUses");
            Click(w, "CompactPlay");
            Assert.False(devices[5].Closed);
        });
        Assert.True(devices[5].Closed);
    }

    [Fact]
    public void 출력_장치_오류를_좁은_창에_표시한다() => Browse((w, _, _) =>
    {
        w.Editor.OpenAudio = _ => throw new IOException("장치 없음");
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

    [Fact]
    public void 빈_창에서_작품을_열고_외부_파일_선택과_검색을_같은_목록에서_처리한다()
    {
        using var bench = new Bench();
        string project = FakeProject.Make(bench.Work);
        string actor = FakeProject.AddExpression(project, "actor_1", "a", "03");
        string settings = FakeProject.AddCharacterFile(project, "actor_1",
            """{"format":"ked-character/1","expressions":{"03":"놀람"},"custom":true}""");
        var original = File.ReadAllBytes(settings);
        FakeProject.AddPicture(project, "backgrounds", "room");
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(null, FakeScripts.None);
            w.Show();
            try
            {
                Assert.Equal(320, w.Width);
                w.Editor.OpenProject(project);
                HeadlessUi.Pump(w.Editor.Matching);
                Update(w);
                Assert.EndsWith("room.png", w.Editor.SelectedFile);
                Click(w, "CompactFold");
                Assert.True(w.Editor.OpenAsset(actor));
                Update(w);
                Assert.NotNull(Visible<ContentControl>(w, "CompactPreview").Content);
                var list = Visible<ListBox>(w, "CompactList");
                Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), b => b.Text?.Contains("actor_1") == true);
                Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), b => b.Text?.Contains("놀람") == true);
                Click(w, "CompactSection0");
                w.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
                Update(w);
                Visible<TextBox>(w, "GlobalQuery").Text = "놀람";
                w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                Update(w);
                Assert.Equal(actor, w.Editor.SelectedFile);
                Assert.NotNull(Visible<ListBox>(w, "CompactList").SelectedItem);
                Assert.Equal(original, File.ReadAllBytes(settings));
            }
            finally { w.Close(); }
        });
    }
}
