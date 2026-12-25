using System.Buffers.Binary;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class PreviewTests
{
    private static void Run(Action<MainWindow, string, FakeOutside> verify)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        Directory.CreateDirectory(Path.Combine(project, "story", "staging"));
        foreach (string outfit in new[] { "a", "b" })
        for (int i = 1; i <= (outfit == "a" ? 6 : 3); i++)
            FakeProject.AddExpression(project, "maru", outfit, $"{i:00}", 166, 184);
        FakeProject.AddExpression(project, "sera", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "maru");
        FakeProject.AddPicture(project, "backgrounds", "dune_day");
        FakeProject.AddPicture(project, "backgrounds", "dune_dusk");
        byte[] wav = FakeWav.Make(frames: 22050 * 12);
        for (int i = 0; i < 22050 * 12; i++)
        {
            double envelope = 0.35 + 0.2 * Math.Sin(i / 13000d) + 0.3 * Math.Exp(-(i % 11025) / 4900d);
            BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(44 + 2 * i), (short)(envelope * Math.Sin(i / 8d) * 32767));
        }
        FakeProject.AddSound(project, "harbor_theme", wav);
        FakeProject.AddSound(project, "footsteps");
        FakeProject.AddSound(project, "maru_002");
        var scripts = FakeScripts.Uses(
            new("face", "03", "morning", "arrival.yarn", "m_003", "face", "maru", "b"),
            new("background", "dune_dusk", "morning", "arrival.yarn", "m_005", "bg_spawn"),
            new("bgm", "audio/harbor_theme", "morning", "arrival.yarn", "m_001", "bgm"),
            new("bgm", "audio/harbor_theme", "morning", "arrival.yarn", "m_008", "bgm"),
            new("sfx", "audio/footsteps", "morning", "arrival.yarn", "m_005", "sfx"),
            new("voice", "audio/maru_002", "morning", "arrival.yarn", "m_002", "voice"));
        HeadlessUi.Run(() =>
        {
            var outside = new FakeOutside();
            MainWindow window = new(project, scripts, outside);
            window.Show();
            try { HeadlessUi.Pump(window.Editor.Matching); verify(window, project, outside); }
            finally { window.Close(); }
        });
    }

    private static void Click(MainWindow window, string title)
    {
        var button = window.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == title);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void 연결은_이전_요청을_지키고_마지막_선택을_보낸다() => Run((window, project, outside) =>
    {
        Directory.CreateDirectory(Path.Combine(project, ".ked"));
        string path = Path.Combine(project, PlayerLink.RequestFileName);
        using (File.Open(Path.Combine(project, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            File.WriteAllText(path, "previous");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(-10));
            window.Editor.SetLive(true);
            window.Editor.ChooseStand("a", "02");
            window.Editor.ChooseStand("b", "03", "dune_day", "sera");
            window.Editor.PumpStand();

            using var json = JsonDocument.Parse(File.ReadAllText(path));
            var figure = json.RootElement.GetProperty("stand");
            Assert.Equal("03", figure.GetProperty("expression").GetString());
            Assert.Equal("dune_day", figure.GetProperty("background").GetString());
            window.Editor.SetEditorNumber("자리 y", 266);
            window.Editor.FlushCharacterEdit();
            window.Editor.PumpStand();
            Assert.True(File.Exists(path));
            RenderShots.Save(window, "P07-Player");
            window.Editor.ChooseStand("a", "02");
            window.Editor.PumpStand();
            Assert.Contains("\"02\"", File.ReadAllText(path));
            File.WriteAllText(path, "external");
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(-5));
            window.Editor.ChooseStand("a", "01");
            window.Editor.PumpStand();
            Assert.Equal("external", File.ReadAllText(path));
            File.Delete(path);
        }
        window.Editor.PumpStand();
        window.Editor.ChooseStand("a", "01");
        window.Editor.PumpStand();
        Assert.False(File.Exists(path));
        Assert.Empty(outside.Started);
    });

    [Fact]
    public void 플레이어_기동_중에는_마지막_선택만_보내고_종료하면_다시_켜지_않는다() => Run((window, project, outside) =>
    {
        outside.Player = Path.Combine(project, "KedPlayer.exe");
        Directory.CreateDirectory(Path.Combine(project, ".ked"));
        string path = Path.Combine(project, PlayerLink.RequestFileName);
        window.Editor.SetLive(true);
        window.Editor.ChooseStand("a", "06");
        window.Editor.PumpStand();
        Assert.False(File.Exists(path));
        using (File.Open(Path.Combine(project, PlayerLink.LockFileName), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            window.Editor.PumpStand();
            Assert.Contains("\"06\"", File.ReadAllText(path));
        }
        window.Editor.PumpStand();
        Assert.Contains("연결이 종료", window.Editor.StatusText);
        window.Editor.ChooseStand("a", "03");
        window.Editor.PumpStand();
        Assert.Single(outside.Started);
        Assert.Contains("\"06\"", File.ReadAllText(path));
    });

    [Fact]
    public void 도감과_줄을_양쪽으로_오간다() => Run((window, project, outside) =>
    {
        bool Open(string name) => window.Editor.OpenAsset(Path.Combine(project, "assets", name));
        Assert.False(Open("../unknown.png"));
        Assert.True(Open("portraits/maru/b/03.png"));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("03", window.Editor.Stand?.Expression);
        Click(window, "morning · arrival.yarn · m_003 · face");
        Assert.Equal("m_003", outside.LastLine);
        Assert.True(Open("backgrounds/dune_dusk.png"));
        Assert.Equal(1, window.Editor.SelectedTab);
        Dispatcher.UIThread.RunJobs();
        Click(window, "morning · arrival.yarn · m_005 · bg_spawn");
        Assert.Equal("m_005", outside.LastLine);
        RenderShots.Save(window, "P08-References");
        Assert.True(Open(AssetProject.AudioFolder + "/harbor_theme.wav"));
        Assert.Equal(2, window.Editor.SelectedTab);
        Assert.Equal("audio/harbor_theme", window.Editor.SoundKey);
        HeadlessUi.Pump(window.Editor.Scanning);
        Click(window, "morning · arrival.yarn · m_008 · bgm");
        Assert.Equal("m_008", outside.LastLine);
        Assert.Equal(2048, window.GetVisualDescendants().OfType<Waveform>().Single().Peaks.Length);
        RenderShots.Save(window, "P09-Audio");
    });

    [Fact]
    public void 표정_기준과_빈칸을_확인한다() => Run((window, project, outside) =>
    {
        Click(window, "기준 지정");
        var matrix = window.GetVisualDescendants().OfType<Expander>().Single(e => e.Header as string == "의상별 표정   ·   빈칸 3");
        matrix.IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        Button Cell(string code) => matrix.GetVisualDescendants().OfType<Button>().Single(b => Equals(b.Tag, ("b", code)));
        Assert.False(Cell("06").IsEnabled);
        Cell("03").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("b", window.Editor.Stand?.Outfit);
        Assert.Equal("03", window.Editor.Stand?.Expression);
        var viewer = window.GetVisualDescendants().OfType<ImageViewer>().Single();
        Image[] Layers() => viewer.GetVisualDescendants().OfType<Image>().ToArray();
        Click(window, "A");
        Assert.Equal(0, Layers().Last().Opacity);
        Click(window, "B");
        Assert.Equal(0, Layers().First().Opacity);
        Click(window, "겹치기");
        Assert.Equal(0.5, Layers().Last().Opacity);
        matrix.BringIntoView();
        RenderShots.Save(window, "P10-Compare");
        Click(window, "해제");
        Assert.Single(Layers());
    });

    private sealed class Output : IAudioOutput
    {
        public bool Paused, Disposed;
        public int Finished;
        public List<short[]> Blocks { get; } = [];
        public void Enqueue(short[] samples) => Blocks.Add(samples);
        public bool TryFinish() { if (Finished <= 0) return false; Finished--; return true; }
        public void Pause(bool paused) => Paused = paused;
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public void 재생_일시정지_이동_반복_종료()
    {
        using Bench bench = new();
        string file = FakeProject.AddSound(FakeProject.Make(bench.Work), "test", FakeWav.Make(frames: 300, sampleRate: 1000));
        Output device = new();
        using var player = new AudioPreview(new WavPreview(file), _ => device = new Output());
        player.Toggle();
        Assert.Equal(4, device.Blocks.Count);
        player.Toggle();
        Assert.True(device.Paused);
        device.Finished = 1;
        player.Tick();
        Assert.Equal(0, player.Position);
        player.Toggle();
        Assert.Equal(50, player.Position);
        var old = device;
        player.Seek(280);
        Assert.True(old.Disposed);
        Assert.Equal(20, Assert.Single(device.Blocks).Length);
        player.Loop = true;
        player.Tick();
        Assert.Equal(4, device.Blocks.Count);
        device.Finished = 2;
        player.Tick();
        Assert.Equal(50, player.Position);
        player.Loop = false;
        player.Seek(290);
        device.Finished = 1;
        player.Tick();
        Assert.False(player.Playing);
        Assert.True(device.Disposed);
        Assert.Equal(0, player.Position);
    }
}
