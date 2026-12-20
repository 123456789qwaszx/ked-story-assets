using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class NavigationTests
{
    private static void Run(Action<MainWindow> test)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "lily", "a", "01");
        FakeProject.AddExpression(project, "lily", "a", "02");
        FakeProject.AddSound(project, "waves");
        FakeProject.AddSound(project, "spoken");
        var scripts = FakeScripts.Uses(
            new ScriptUse("voice", "audio/spoken", "morning", "intro.yarn", "m_001", "voice"),
            new ScriptUse("voice", "audio/lost", "morning", "intro.yarn", "m_002", "voice"));
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, scripts, new FakeOutside());
            w.Show();
            try
            {
                HeadlessUi.Pump(w.Editor.Matching);
                Update(w);
                test(w);
            }
            finally { w.Close(); }
        });
    }

    private static void Update(MainWindow w)
    {
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
    }

    private static IEnumerable<T> Visible<T>(MainWindow w) where T : Control =>
        w.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);

    private static void Click(MainWindow w, string name)
    {
        var button = Visible<Button>(w).Single(b => b.Name == name);
        Assert.True(button.IsEnabled);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Update(w);
    }

    private static TextBox Query(MainWindow w, string name) =>
        Visible<TextBox>(w).Single(t => t.Name == name);

    [Fact]
    public void 프로젝트는_창_제목에_보이고_인물_라이브러리를_오가도_표정을_유지한다() => Run(w =>
    {
        Assert.Equal("Story Assets — 지어낸 작품", w.Title);
        Assert.DoesNotContain(Visible<TextBlock>(w), t => t.Text == "지어낸 작품");
        Assert.Equal(new[] { "인물", "그림", "오디오", "점검" },
            Visible<Button>(w).Where(b => b.Name?.StartsWith("Section") == true).Select(b => AutomationProperties.GetName(b)));
        w.Editor.ChooseStand(expression: "02");
        Click(w, "OpenCast");
        Query(w, "CastQuery").Text = "lil";
        Click(w, "Section1");
        Click(w, "Section0");
        Assert.Equal("lil", Query(w, "CastQuery").Text);
        Click(w, "ReturnToEditor");
        Assert.Equal("02", w.Editor.Stand!.Expression);
        Click(w, "OpenCast");
        Assert.Equal("lil", Query(w, "CastQuery").Text);
        Query(w, "CastQuery").Focus();
        w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Update(w);
        Assert.Contains(Visible<Button>(w), b => b.Name == "OpenCast");
        Assert.Equal("02", w.Editor.Stand.Expression);
    });

    [Fact]
    public void 보이스와_파일_검색을_따로_유지하고_통합_검색은_누락_필터를_해제한다() => Run(w =>
    {
        Click(w, "Section2");
        Query(w, "AudioQuery").Text = "waves";
        w.Editor.SelectSound("audio/waves");
        Click(w, "AudioVoices");
        Query(w, "VoiceQuery").Text = "morning";
        Visible<CheckBox>(w).Single(c => c.Content as string == "누락만").IsChecked = true;
        Click(w, "Section3");
        Click(w, "Section2");
        Assert.Equal("morning", Query(w, "VoiceQuery").Text);
        Click(w, "AudioFiles");
        Assert.Equal("waves", Query(w, "AudioQuery").Text);
        Assert.Equal("audio/waves", w.Editor.SoundKey);
        Click(w, "AudioVoices");
        ScriptUse OnlyVoice() => Assert.IsType<ScriptUse>(Assert.Single(
            Visible<ListBox>(w).Single(c => c.Name == "VoiceList").Items.Cast<object>()));
        Assert.Equal("m_002", OnlyVoice().Line);
        w.KeyPress(Key.K, RawInputModifiers.Control, PhysicalKey.K, null);
        Update(w);
        var input = Query(w, "GlobalQuery");
        input.Text = "m_001";
        input.Focus();
        Update(w);
        w.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Update(w);
        Assert.Equal("m_001", OnlyVoice().Line);
        Visible<Button>(w).Single(b => b.Content as string == "오디오 열기")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Update(w);
        Assert.Equal("audio/spoken", w.Editor.SoundKey);
        Assert.Equal("", Query(w, "AudioQuery").Text);
        HeadlessUi.Pump(w.Editor.Scanning);
    });
}
