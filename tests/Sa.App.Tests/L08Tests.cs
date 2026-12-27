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
                Assert.StartsWith("대본 참조", editor.MatchText);
                Assert.Equal("배경 unused", Assert.Single(editor.FindingViews).Title);
                editor.SelectTab(1);
                editor.RemoveItem("그림 배경", "field");
                HeadlessUi.Pump(editor.Asking);
                Assert.Equal("그래도 휴지통으로", editor.RemovalSheet!.ConfirmText);
                Assert.Equal("z_depart_room · game/script/z_depart_room.yarn · 줄 demo_001 (bg_spawn)", Assert.Single(editor.RemovalSheet.Uses));
                editor.CloseSheet();

                File.Delete(location);
                editor.RemoveItem("그림 배경", "field");
                HeadlessUi.Pump(editor.Asking);
                Assert.Equal("확인 대기", editor.RemovalSheet!.ConfirmText);
                editor.ConfirmRemoval();
                Assert.True(File.Exists(field));
                editor.CloseSheet();

                File.WriteAllText(location, Environment.GetEnvironmentVariable("L08_ST"));
                File.Move(field, field + ".bak");
                editor.ReloadIfChanged();
                HeadlessUi.Pump(editor.Matching);
                int index = editor.FindingViews.ToList().FindIndex(f => f.Title == "배경 field");
                editor.Act(index, AssetsView.StoryToolsAction);
                Assert.Equal(Path.Combine(project, "story", "staging"), Assert.Single(outside.Opened));
                Assert.Equal("demo_001", outside.LastLine);

                File.Delete(yarn);
                editor.ReloadIfChanged();
                HeadlessUi.Pump(editor.Matching);
                Assert.StartsWith("대본 검사 실패", editor.MatchText);
                Assert.DoesNotContain(editor.FindingViews, f => f.Title == "배경 unused");
            }
            finally { w.Close(); }
        });
    }

    [Fact]
    public void ProjectSwitchClearsPendingRemovalAndUsage()
    {
        using Bench bench = new();
        var a = FakeProject.Make(bench.Work, "첫 작품");
        var b = FakeProject.Make(bench.Work, "둘째 작품");
        foreach (string root in new[] { a, b }) FakeProject.AddPicture(root, "backgrounds", "field");
        var scripts = FakeScripts.Uses(new ScriptUse("background", "field", "first", "game/script/first.yarn", "demo_001", "bg_spawn"));
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(a, scripts, new FakeOutside());
            w.Show();
            var editor = w.Editor;
            try
            {
                HeadlessUi.Pump(editor.Matching);
                Assert.Equal("사용처 · first", Assert.Single(editor.PictureSections[0].Scenes));
                scripts.Hold();
                editor.RemoveItem("그림 배경", "field");
                var pending = editor.Asking;
                scripts.Answer = ScriptMatch.Of([], []);
                editor.OpenProject(b);
                Assert.Empty(Assert.Single(editor.PictureSections[0].Scenes));
                scripts.Release();
                HeadlessUi.Pump(Task.WhenAll(pending, editor.Matching));
                Assert.Null(editor.RemovalSheet);
                Assert.Equal("사용처 없음", Assert.Single(editor.PictureSections[0].Scenes));
            }
            finally { scripts.Release(); w.Close(); }
        });
    }
}
