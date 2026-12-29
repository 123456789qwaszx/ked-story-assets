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
            if (Environment.GetEnvironmentVariable("L08_CLASSIC") == null || Environment.GetEnvironmentVariable("KED_R03_REPOS") == null)
                Skip = "L08_CLASSIC 및 KED_R03_REPOS를 지정하면 내장 조회 검사를 실행합니다.";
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
        var query = new LibraryQuery(Environment.GetEnvironmentVariable("KED_R03_REPOS")!);
        var outside = new FakeOutside { Bin = new FakeBin(bench.Work) };

        HeadlessUi.Run(() =>
        {
            var w = new PanelHost(project, query, outside);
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
                    Assert.Equal("demo_001", Assert.Single(outside.Lines));

                void Refresh()
                {
                    editor.Reload();
                    HeadlessUi.Pump(editor.Matching);
                    w.UpdateLayout();
                }
                query.Unavailable = true;
                Refresh();
                Assert.Contains(w.GetVisualDescendants().OfType<Button>(), b => b.Name == "RetryUsage");
                query.Unavailable = false;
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
