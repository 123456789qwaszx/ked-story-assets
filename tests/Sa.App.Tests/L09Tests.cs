using Avalonia.Threading;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public class L09Tests
{
    [Fact]
    public void 검색에서_표정과_그림으로_이동하고_선택을_복원한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "lily", "b", "01");
        FakeProject.AddExpression(project, "lily", "b", "02");
        FakeProject.AddPicture(project, "backgrounds", "clear_sky");
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, FakeScripts.None, new FakeOutside());
            w.Show();
            try
            {
                HeadlessUi.Pump(w.Editor.Matching);
                void Search(string key)
                {
                    w.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
                    Dispatcher.UIThread.RunJobs();
                    var input = w.GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "GlobalQuery");
                    input.Text = key;
                    input.Focus();
                    Dispatcher.UIThread.RunJobs();
                    w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                    Dispatcher.UIThread.RunJobs();
                }
                w.Editor.SelectTab(0, secondary: true);
                Search("02");
                Assert.Equal("lily", w.Editor.CharacterDetail!.Key);
                Assert.Equal("02", w.Editor.Stand!.Expression);
                Search("clear_sky");
                Assert.Equal(1, w.Editor.SelectedTab);
                Assert.EndsWith("clear_sky.png", w.Editor.CurrentPicture);
                w.Editor.SelectTab(0);
                Assert.Equal("02", w.Editor.Stand!.Expression);
                w.Editor.SelectTab(0, secondary: true);
                w.Editor.Reload();
                HeadlessUi.Pump(w.Editor.Matching);
                w.Editor.SelectTab(0);
                Assert.Equal("02", w.Editor.Stand!.Expression);
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                Assert.Contains(w.GetVisualDescendants(), c => c is ImageViewer && c.IsEffectivelyVisible);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void 보이스_만_줄에서_누락과_연결된_오디오를_구별한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddSound(project, "spoken");
        var uses = Enumerable.Range(0,10000).Select(i => new ScriptUse("voice",
            i == 8000 ? "audio/lost" : "AUDIO/SPOKEN", "morning", "intro.yarn", $"m_{i:0000}", "voice")).ToArray();
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, FakeScripts.Uses(uses), new FakeOutside());
            w.Show();
            try
            {
                w.Editor.SelectTab(2, secondary: true);
                HeadlessUi.Pump(w.Editor.Matching);
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                IEnumerable<T> Visible<T>() where T : Control =>
                    w.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);
                var rows = Visible<ListBox>().Single(c => c.Name == "VoiceList");
                Assert.Equal(10000, rows.ItemCount);
                Assert.InRange(Visible<Button>().Count(b => b.Content as string == "오디오 열기"), 1, 99);
                var filter = Visible<CheckBox>().Single(c => c.Content as string == "누락만");
                filter.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                Assert.Equal(1, rows.ItemCount);
                Assert.Equal("m_8000", ((ScriptUse)rows.Items[0]!).Line);
                Assert.False(Visible<Button>().Single(b => b.Content as string == "파일 누락").IsEnabled);
                filter.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                Visible<Button>().First(b => b.Content as string == "오디오 열기").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(2, w.Editor.SelectedTab);
                Assert.Equal("audio/spoken", w.Editor.SoundKey);
                HeadlessUi.Pump(w.Editor.Scanning);
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void 점검_두번째_페이지에서_검색하면_원래의_항목으로_이동한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        var entries = Enumerable.Range(1, 85).Select(n =>
            new ScriptUse("background", $"night_{n:000}", "test", "night.yarn", $"n{n}", "bg_spawn"));
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, FakeScripts.Uses(entries.ToArray()), new FakeOutside());
            w.Show();
            try
            {
                HeadlessUi.Pump(w.Editor.Matching);
                w.Editor.SelectTab(3);
                void Update()
                {
                    Dispatcher.UIThread.RunJobs();
                    w.UpdateLayout();
                }
                Update();
                IEnumerable<Button> Buttons(string name) => w.GetVisualDescendants().OfType<Button>()
                    .Where(b => b.IsEffectivelyVisible && b.Content as string == name);
                Assert.Equal(40, Buttons(AssetsView.MissingAction).Count());
                Buttons("다음").Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Update();
                var query = w.GetVisualDescendants().OfType<TextBox>().Single(b => b.Name == "CheckQuery");
                query.Text = "night_072";
                Update();
                Buttons(AssetsView.MissingAction).Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Update();
                Assert.Equal(1, w.Editor.SelectedTab);
                Assert.Contains(w.GetVisualDescendants().OfType<SelectableTextBlock>(), t => t.Text == "assets/backgrounds/night_072.png");
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void 샘플_화면_캡처()
    {
        if (Environment.GetEnvironmentVariable("SILVER_SAMPLE") is not string path || !RenderShots.Enabled) return;
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(path, FakeScripts.None, new FakeOutside()) { Width = 1600, Height = 900 };
            Assert.True(w.Editor.OpenAsset(Path.Combine(path, "assets", "portraits", "반디", "기본", "02.png")));
            w.Editor.ChooseStand(background: "해변 연습실");
            w.Show();
            try
            {
                HeadlessUi.Pump(w.Editor.Matching);
                Assert.Equal("02", w.Editor.Stand!.Expression);
                Assert.Equal("해변 연습실", w.Editor.Stand.Background);
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(w, "Story-Assets-L10");
                w.Width = 1180;
                w.Height = 760;
                w.Editor.SelectCharacter("앨리스");
                RenderShots.Save(w, "Small");
                w.Editor.ChooseStand(expression: "02");
                Dispatcher.UIThread.RunJobs();
                w.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "ViewMode").SelectedIndex = 1;
                Dispatcher.UIThread.RunJobs();
                RenderShots.Save(w, "Placement");
                w.Editor.SelectTab(0, secondary: true);
                RenderShots.Save(w, "Cast");
                w.Editor.SelectTab(1);
                RenderShots.Save(w, "Images");
                w.Editor.SelectTab(2);
                HeadlessUi.Pump(w.Editor.Scanning);
                RenderShots.Save(w, "Audio");
                w.Editor.SelectTab(2, secondary: true);
                RenderShots.Save(w, "Voices");
                w.Editor.SelectTab(3);
                RenderShots.Save(w, "Check");
            }
            finally { w.Close(); }
        });
    }
}
