using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public class CompactUsageTests
{
    private static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static IEnumerable<Button> Buttons(Window w) =>
        w.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible);

    private static bool Shows(Window w, string text) => w.GetVisualDescendants().OfType<TextBlock>()
        .Any(t => t.IsEffectivelyVisible && t.Text?.Contains(text) == true);

    private static void Browse(FakeScripts scripts, Action<MainWindow, string, FakeOutside> test)
    {
        using var bench = new Bench();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "lily", "a", "06");
        FakeProject.AddExpression(project, "lily", "b", "06");
        Directory.CreateDirectory(Path.Combine(project,"stories", "one"));
        Directory.CreateDirectory(Path.Combine(project,"stories", "two"));
        var outside = new FakeOutside { Bin = new FakeBin(bench.Work) };
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, scripts, outside);
            try
            {
                Assert.True(w.Editor.OpenAsset("assets/portraits/lily/a/06.png"));
                w.ChangeMode(true);
                w.Show();
                Dispatcher.UIThread.RunJobs();
                Click(Buttons(w).Single(b => b.Name == "CompactUses"));
                test(w, project, outside);
            }
            finally { scripts.Release(); w.Close(); }
        });
    }

    [Fact]
    public void 여러_이야기와_줄_미지정과_다른_옷을_구별한다()
    {
        var scripts = FakeScripts.Uses(
            new("face", "06", "one", "one.yarn", "s_1", "face", "lily", "a"),
            new("face", "06", "two", "two.yarn", "s_2", "face", "lily", "a"),
            new("face", "06", "two", "two.yarn", null, "face", "lily", "a"),
            new("face", "06", "one", "one.yarn", "other", "face", "lily", "b"));
        Browse(scripts.Hold(), (w, project, outside) =>
        {
            Assert.True(Shows(w, "사용처 미확인"));
            scripts.Release();
            HeadlessUi.Pump(w.Editor.Matching);
            w.UpdateLayout();
            Button Link(string text) => Buttons(w).Single(b => AutomationProperties.GetName(b)?.Contains(text) == true);
            Assert.True(Link("s_1").IsEnabled);
            Assert.False(Link("줄 미지정").IsEnabled);
            Click(Link("줄 미지정"));
            Assert.False(Shows(w, "other"));
            Assert.Empty(outside.Opened);
            Click(Link("s_2"));
            Assert.Equal(Path.Combine(project,"stories","two"), Assert.Single(outside.Opened));
            Assert.Equal("s_2", outside.LastLine);
            var stale = Link("s_1");
            FakeProject.AddFile(project, "game/story/one/changed.yarn");
            Click(stale);
            Assert.Single(outside.Opened);
            Assert.Contains("미확인", w.Editor.StatusText);
            w.Editor.Reload();
            HeadlessUi.Pump(w.Editor.Matching);
            Click(stale);
            Assert.Single(outside.Opened);
        });
    }

    [Fact]
    public void 조회_중_대본_변경은_다시_확인한다()
    {
        var scripts = FakeScripts.Uses().Hold();
        Browse(scripts, (w, project, outside) =>
        {
            FakeProject.AddFile(project, "game/story/one/changed.yarn");
            scripts.Release();
            HeadlessUi.Pump(w.Editor.Matching);
            Assert.True(Shows(w, "사용처 미확인"));
            Click(Buttons(w).Single(b => b.Name == "RetryUsage"));
            HeadlessUi.Pump(w.Editor.Matching);
            Assert.True(Shows(w, "사용처 없음"));
            Assert.Empty(outside.Opened);
        });
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("partial")]
    [InlineData("old")]
    public void 조회_불가를_미사용으로_보지_않고_삭제를_막는다(string reason)
    {
        var scripts = reason switch
        {
            "partial" => new FakeScripts(ScriptMatch.Of([], [new("one.yarn", "읽기 실패")])),
            "old" => new FakeScripts(StAssetsOutput.Read(2, "", "unknown command assets")),
            _ => FakeScripts.None
        };
        Browse(scripts, (w, project, outside) =>
        {
            HeadlessUi.Pump(w.Editor.Matching);
            Assert.True(Shows(w, "사용처 미확인"));
            Assert.False(Shows(w, "사용처 없음"));
            w.ChangeMode(false);
            w.Editor.RemoveItem("표정", "a/06");
            HeadlessUi.Pump(w.Editor.Asking);
            Assert.Contains("미확인", w.Editor.RemovalSheet!.Line);
            w.Editor.ConfirmRemoval();
            Assert.Empty(outside.Bin!.Trashed);
            Assert.True(File.Exists(Path.Combine(project,"assets/portraits/lily/a/06.png")));
            Assert.Empty(outside.Opened);
        });
    }

    [Fact]
    public void 확인된_빈_목록과_다른_작품의_동명_파일을_구분한다() =>
        Browse(FakeScripts.Uses(), (w, project, outside) =>
        {
            HeadlessUi.Pump(w.Editor.Matching);
            Assert.True(Shows(w, "사용처 없음"));
            using var other = new Bench();
            string file = FakeProject.AddExpression(FakeProject.Make(other.Work),"lily","b","06");
            Assert.False(w.Editor.OpenAsset(file));
            Assert.Equal("a", w.Editor.Stand!.Outfit);
            Assert.Empty(outside.Opened);
        });
}
