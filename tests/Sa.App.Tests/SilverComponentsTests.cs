using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.App.Silver;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class SilverComponentsTests
{
    private static void Visit(Action<MainWindow, StudioWindow, string> check, string? json = null)
    {
        using var bench = new Bench();
        string project = FakeProject.Make(bench.Work);
        for (int i = 1; i <= 4; ++i) FakeProject.AddExpression(project, "maru", "a", $"{i:00}");
        FakeProject.AddExpression(project, "maru", "b", "01");
        FakeProject.AddExpression(project, "sera", "a", "01");
        var path = json == null ? FakeProject.AddTunedCharacterFile(project, "maru") : FakeProject.AddCharacterFile(project, "maru", json);
        HeadlessUi.Run(() =>
        {
            var owner = new MainWindow(project, FakeScripts.None, new FakeOutside());
            owner.Show();
            HeadlessUi.Pump(owner.Matching);
            var window = Assert.IsType<StudioWindow>(owner.CreateStudio());
            window.Width = 1180;
            window.Height = 760;
            _ = window.ShowDialog(owner);
            try
            {
                Dispatcher.UIThread.RunJobs();
                check(owner, window, path);
            }
            finally
            {
                if (window.IsVisible) window.Close();
                owner.Close();
            }
        });
    }

    private static void Click(Control parent, string name)
    {
        var button = parent.GetVisualDescendants().OfType<Button>().First(b => AutomationProperties.GetName(b) == name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void 인물별_표정과_시안을_기억하고_닫을_때_원본은_그대로다() => Visit((_, window, path) =>
    {
        string before = File.ReadAllText(path);
        Click(window, "이전 표정");
        Assert.Equal("04", window.Face.Code);
        window.Edit(new Placement(.75, new Point2(92, 11)));
        Assert.Equal(Framing.Placement, window.Mode);
        Click(window, "전신");
        Click(window, "sera");
        Assert.Equal(1d, window.Current.Scale);
        Click(window, "maru");
        Assert.Equal(.75, window.Current.Scale);
        Assert.Equal("04", window.Face.Code);
        window.ToggleFocus();
        window.ToggleFocus();
        window.Close();
        Assert.Equal(before, File.ReadAllText(path));
    });

    [Fact]
    public void 직접_입력한_배치를_적용하고_기존_편집기에서_되돌린다() => Visit((owner, window, path) =>
    {
        string before = File.ReadAllText(path);
        var field = window.GetVisualDescendants().OfType<TextBox>().First(t => AutomationProperties.GetName(t) == "위치 X");
        field.Focus();
        field.Text = "-56.5";
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Equal(-56.5, window.Current.Offset.X);
        Assert.Equal(before, File.ReadAllText(path));
        window.Apply();
        Assert.Equal(-56.5, CharacterFile.Read(path).Values.Offset.X);
        Assert.Equal(-56.5, owner.CharacterEditor!.Values.Offset.X);
        owner.TraverseHistory(false);
        Assert.Equal(before, File.ReadAllText(path));
    });

    [Fact]
    public void 의상_배율만_고치면_위치_상속과_다른_필드가_남는다() => Visit((_, window, path) =>
    {
        window.Edit(window.Current with { Scale = .85 });
        window.Apply();
        var values = CharacterFile.Read(path).Values;
        Assert.Equal(1, values.Scale);
        Assert.Equal(.85, values.ScaleFor("a"));
        Assert.Null(values.AnchorOf("a")!.Offset);
        Assert.Contains("other", File.ReadAllText(path));
    }, """{"format":"ked-character/1","outfits":{"A":{"scale":0.3}},"other":42}""");

    [Fact]
    public void 외부에서_바뀐_파일은_적용해도_덮어쓰지_않는다() => Visit((_, window, path) =>
    {
        window.Edit(window.Current with { Scale = .85 });
        const string other = """{"format":"ked-character/1","scale":0.6}""";
        File.WriteAllText(path, other);
        window.Apply();
        Assert.True(window.IsVisible);
        Assert.Equal(other, File.ReadAllText(path));
    });

    [Fact]
    public void 슬라이더_포인터와_안내선이_배치로_연결된다() => Visit((_, window, path) =>
    {
        var slider = window.GetVisualDescendants().OfType<SilverSlider>().First(b => AutomationProperties.GetName(b) == "위치 X");
        var point = slider.TranslatePoint(new Point(slider.Bounds.Width * .55, 14), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Assert.True(window.Current.Offset.X > 0);
        Assert.Equal(Framing.Placement, window.Mode);
        Click(window, "배치 안내선");
        Click(window, "저장된 배치 복원");
        Assert.Equal(CharacterFile.Read(path).Values.Offset, window.Current.Offset);
    });

    private sealed class Output : IAudioOutput
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
        public void Enqueue(short[] samples) { }
        public void Pause(bool paused) { }
        public bool TryFinish() => false;
    }

    [Fact]
    public void 재생_탐색_곡_전환과_닫기에서_장치를_회수한다()
    {
        using var bench = new Bench();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddSound(project, "breeze");
        FakeProject.AddSound(project, "train");
        var tracks = AssetLibrary.Read(project).Sounds;
        HeadlessUi.Run(() =>
        {
            List<Output> outputs = [];
            using var bar = new MusicBar(tracks, _ => { var device = new Output(); outputs.Add(device); return device; });
            var host = new Window { Content = bar, Width = 1040, Height = 100 };
            host.Show();
            try
            {
                HeadlessUi.Pump(bar.Scanning);
                Click(bar, "재생");
                Click(bar, "한 곡 반복");
                Click(bar, "음소거");
                bar.Seek(.5);
                Assert.True(outputs[0].Disposed);
                Assert.Equal(tracks[0].Info.Frames / 2, bar.Player!.Position);
                Click(bar, "다음 곡");
                HeadlessUi.Pump(bar.Scanning);
                Assert.True(bar.Player!.Playing && bar.Player.Loop);
                Assert.Equal(0, bar.Player.Volume);
                Click(bar, "일시 정지");
                Assert.False(bar.Player.Playing);
                bar.Dispose();
                Assert.All(outputs, d => Assert.True(d.Disposed));
            }
            finally { host.Close(); }
        });
    }
}
