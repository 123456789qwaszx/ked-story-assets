using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "a", "02");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddPicture(project, "backgrounds", "field");
        FakeProject.AddPicture(project, "backgrounds", "town/gate");
        FakeProject.AddSound(project, "step");
        return project;
    }

    // 바깥의 원본 — 프로젝트 밖의 "내려받은 폴더".
    private static string Source(string work, string name, byte[] bytes)
    {
        string folder = Path.Combine(work, "내려받기");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        File.WriteAllBytes(file, bytes);
        return file;
    }

    [Fact]
    public void WorkspaceKeepsSharedKeysCreditsAndSelectionAcrossReplacement()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string credits = Path.Combine(project,"ked-sources.json");
        string source = System.Text.Json.JsonSerializer.Serialize(new
        {
            format = "ked-sources/1",
            credits = new[] { "assets/backgrounds/field.png", "assets/portraits/mina" }
                .Select(target => new { target, id = new string('a',64),
                    source = new { title = "예제",creator = "작가",terms = "출처 표시" } })
        });
        File.WriteAllText(credits,source);
        FakeBin bin = new(bench.Work);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(project, FakeScripts.None, new FakeOutside { Bin = bin });
            w.Show();
            HeadlessUi.Pump(w.Editor.Matching);
            try
            {
                var session = Ked.Workspace.WorkspaceWire.NewId();
                w.ConnectWorkspace(session,project);
                var wire = new Ked.Workspace.WorkspaceWire(session,"assets",project);
                void Focus()
                {
                    var task = wire.Send(wire.Create("focus"));
                    HeadlessUi.Pump(task);
                    Assert.Equal("completed",task.GetAwaiter().GetResult()?.Result);
                }
                Focus();
                Assert.True(w.Editor.OpenAsset("assets/backgrounds/field.png"));
                Text(w);
                Pick(w, "CompactReplace", Source(bench.Work,"Field.png",FakePng.Make(400,250)));
                Accept(w);
                var field = AssetLibrary.Read(project).Backgrounds.Single(b => b.Key == "field");
                Assert.Equal(400,field.Width);
                Assert.Contains("출처 표시",new AssetOrigin(project).Inspect(field.File).Source?.Terms);
                Assert.True(w.Editor.OpenAsset("assets/portraits/mina/a/02.png"));
                Text(w);
                Pick(w, "CompactReplace", Source(bench.Work,"02.png",FakePng.Make(270,540)));
                Accept(w);
                Focus();
                Assert.EndsWith("02.png", w.Editor.SelectedFile);
                Assert.Equal(2,bin.Trashed.Count);
                Assert.Contains("작가",new AssetOrigin(project).Inspect(bin.Trashed.Last()).Source?.Creator);
                Assert.Equal(source,File.ReadAllText(credits));
                RenderShots.Save(w,"W09-expressions");
            }
            finally { w.Close(); }
        });
    }
}