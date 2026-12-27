using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Interactivity;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class L08Tests
{
    private sealed class ToolsFactAttribute : FactAttribute
    {
        public ToolsFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("L08_CLASSIC") == null || Environment.GetEnvironmentVariable("L08_ST") == null)
                Skip = "L08_CLASSIC 및 L08_ST를 지정하면 실제 Tools 검사를 실행합니다.";
        }
    }

    [ToolsFact]
    public void ClassicUsageAndRecovery()
    {
        using Bench bench = new();
        string source = Environment.GetEnvironmentVariable("L08_CLASSIC")!;
        string project = Path.Combine(bench.Work, "한글 작품 사본");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(project, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
        FakeProject.AddFile(project, "game/template-assets.json", """{"format":"ked-template-assets/1","templateId":"ked-template-classic","assets":[]}""");
        string yarn = Path.Combine(project, "game", "script", "z_depart_room.yarn");
        File.WriteAllText(yarn, File.ReadAllText(yarn).Replace("<<at in shot_reset_all 0fr>>", "<<at in bg_spawn bg field>>"));
        var field = FakeProject.AddPicture(project, "backgrounds", "field");
        FakeProject.AddPicture(project, "backgrounds", "unused");
        var location = Path.Combine(bench.Work, StScriptQuery.LocationFileName);
        File.WriteAllText(location, Environment.GetEnvironmentVariable("L08_ST"));
        var query = new StScriptQuery(bench.Work);
        var outside = new FakeOutside { Bin = new FakeBin(bench.Work) };

        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, query, outside);
            w.Show();
            var editor = w.Editor;
            try
            {
                HeadlessUi.Pump(editor.Matching);
                Assert.True(editor.OpenAsset(field));
                w.UpdateLayout();
                w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactUses")
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Button Link() => w.GetVisualDescendants().OfType<Button>()
                    .Single(b => (b.Content as TextBlock)?.Text?.Contains("demo_001") == true);
                w.UpdateLayout();
                Link().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(Path.Combine(project, "story", "staging"), Assert.Single(outside.Opened));
                Assert.Equal("demo_001", outside.LastLine);

                void Refresh()
                {
                    editor.Reload();
                    HeadlessUi.Pump(editor.Matching);
                    w.UpdateLayout();
                }
                File.Delete(location);
                Refresh();
                Assert.Contains(w.GetVisualDescendants().OfType<Button>(), b => b.Name == "RetryUsage");
                File.WriteAllText(location, Environment.GetEnvironmentVariable("L08_ST"));
                Refresh();
                Assert.True(Link().IsEnabled);
                File.Delete(yarn);
                Refresh();
                Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("사용처 미확인") == true);
            }
            finally { w.Close(); }
        });
    }
}
