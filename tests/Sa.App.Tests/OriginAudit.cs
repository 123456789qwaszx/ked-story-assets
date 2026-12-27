using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

// R04-1 관찰용. 현재 표시 문구나 결함을 기대값으로 고정하지 않는다.
public sealed class OriginAudit
{
    private const string Field = "assets/backgrounds/field.png";
    private const string Gate = "assets/backgrounds/gate.png";
    private const string Mina = "assets/portraits/mina";
    private const string One = Mina + "/a/01.png", Two = Mina + "/a/02.png", Three = Mina + "/a/03.png";

    private sealed class AuditFactAttribute : FactAttribute
    {
        public AuditFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("SA_ORIGIN_AUDIT") == null)
                Skip = "R04-1 임시 사본 경로 필요";
        }
    }

    [AuditFact]
    public void Observe()
    {
        var root = Path.GetFullPath(Environment.GetEnvironmentVariable("SA_ORIGIN_AUDIT")!);
        bool reopen = Environment.GetEnvironmentVariable("SA_ORIGIN_REOPEN") == "1";
        if (!reopen) Assert.False(Directory.Exists(root));
        else Assert.True(File.Exists(Path.Combine(root, "first.log")));
        Directory.CreateDirectory(root);
        using var log = new StreamWriter(Path.Combine(root, reopen ? "again.log" : "first.log")) { AutoFlush = true };
        foreach (string id in new[] { "C01", "C03", "C04", "C05", "C06", "C07", "C10-none", "C10-broken",
            "C10-miss", "C10-double", "C10-null", "C10-id", "C14", "C15-add", "C15-delete" })
        {
            var project = Path.Combine(root, id);
            if (!reopen) Prepare(root, id);
            HeadlessUi.Run(() => ObserveProject(project, id, reopen, log));
        }
    }

    private static void Prepare(string root, string id)
    {
        string project = FakeProject.Make(root, id);
        FakeProject.AddPicture(project, "backgrounds", "field");
        FakeProject.AddPicture(project, "backgrounds", "gate", 180, 100);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "a", "02", 160, 180);
        FakeProject.AddTunedCharacterFile(project, "mina");
        if (id == "C10-none") return;
        var credits = (id == "C10-double" ? new[] { Field, Field, Gate, Mina } : new[] { Field, Gate, Mina })
            .Where(target => id != "C10-miss" || target != Field)
            .Select((target, i) => new
            {
                id = id == "C10-id" ? "bad" : new string((char)('a' + i), 64), target,
                source = id == "C10-null" ? null : new { title = Path.GetFileName(target), creator = "작가", terms = "출처 표시" }
            });
        FakeProject.AddFile(project, "ked-sources.json", id == "C10-broken" ? "{" :
            JsonSerializer.Serialize(new { format = "ked-sources/1", credits }));
    }

    private static void ObserveProject(string project, string id, bool reopen, TextWriter log)
    {
        string At(string file) => Path.Combine(project, file);
        string work = Path.Combine(Path.GetDirectoryName(project)!, "work-" + id);
        FakeBin bin = new(work);
        var w = new MainWindow(project, FakeScripts.Uses(), new FakeOutside { Bin = bin });
        var view = w.Editor;
        w.Show();
        try
        {
            HeadlessUi.Pump(view.Matching);
            log.WriteLine(id);
            void Snapshot(string label)
            {
                log.WriteLine(label);
                foreach (var path in Directory.GetFiles(project, "*", SearchOption.AllDirectories).Order())
                    log.WriteLine($"{AssetProject.Relative(project, path)} {new FileInfo(path).Length} {Hash(path)}");
                foreach (var path in Directory.Exists(bin.Folder) ? Directory.GetFiles(bin.Folder) : [])
                    log.WriteLine($"bin/{Path.GetFileName(path)} {Hash(path)}");
            }
            IEnumerable<Control> Controls()
            {
                Dispatcher.UIThread.RunJobs();
                w.UpdateLayout();
                HeadlessUi.Pump(view.ReadingOrigins);
                return w.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible);
            }
            void Detail(string file)
            {
                bool found = view.OpenAsset(file);
                log.WriteLine($"select {file} {found} core={AssetsView.OriginText(new AssetOrigin(project).Inspect(At(file)))}");
                if (!found) return;
                log.WriteLine("wide=" + string.Join("/", Controls().OfType<TextBlock>().Select(t => t.Text)
                    .Where(t => t?.Contains("가져올 때 기록") == true)));
                Preview();
            }
            void Preview()
            {
                w.ChangeMode(true);
                Assert.True(view.IsCompact);
                log.WriteLine("tip=" + string.Join("/", Controls().Select(ToolTip.GetTip).OfType<string>()
                    .Where(t => t.Contains("가져올 때 기록")).Select(t => t.Replace('\n', '|'))));
                if (id == "C06" && RenderShots.Enabled)
                {
                    HeadlessUi.Pump(Thumbnails.Pending);
                    foreach (var image in Controls().OfType<Image>().Where(i => i.Width == 224))
                    {
                        if (image.Source is not Avalonia.Media.Imaging.Bitmap bitmap) continue;
                        using var bytes = new MemoryStream();
                        bitmap.Save(bytes, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
                        log.WriteLine("preview=" + Convert.ToHexString(SHA256.HashData(bytes.ToArray())));
                    }
                }
                w.ChangeMode(false);
            }
            void Check()
            {
                if (id is "C04" or "C05" or "C15-add" or "C15-delete")
                {
                    Detail(One);
                    Detail(Two);
                    if (id.StartsWith("C15")) Detail(Three);
                    log.WriteLine("folder=" + AssetsView.OriginText(new AssetOrigin(project).Inspect(At(Mina))));
                }
                else { Detail(Gate); Detail(Field); }
            }
            Snapshot("initial");
            Check();
            if (reopen || id == "C01") return;
            string Input(string file) => FakeProject.AddBytes(work, Path.GetFileName(file), FakePng.Make(240, 150));
            void Import(string zone, params string[] paths)
            {
                view.DropFiles(zone, paths);
                for (int i = 0; i < paths.Length; ++i)
                    if (view.IntakeSheet!.Rows[i].State == IntakeState.Exists) view.SetIntakeReplace(i, true);
                log.WriteLine("warning=" + string.Join("/", Controls().OfType<TextBlock>().Select(t => t.Text)
                    .Where(t => t?.Contains("이용 조건") == true).Select(t => t!.Replace('\n', '|'))));
                if (id == "C14") File.Move(paths[1], paths[1] + ".away");
                view.ConfirmIntake();
                HeadlessUi.Pump(view.Matching);
                var status = view.StatusText;
                log.WriteLine("immediate-wide=" + string.Join("/", Controls().OfType<TextBlock>().Select(t => t.Text)
                    .Where(t => t?.Contains("가져올 때 기록") == true)));
                Preview();
                log.WriteLine(status.Replace(project, "<project>").Replace(work, "<work>"));
            }
            void Restore(string file)
            {
                var original = Directory.GetFiles(bin.Folder).Single();
                if (File.Exists(At(file))) File.Move(At(file), Path.Combine(work, "replaced.png"));
                File.Move(original, At(file));
                view.Reload();
                HeadlessUi.Pump(view.Matching);
            }
            void Remove(string zone, string key)
            {
                view.RemoveItem(zone, key);
                HeadlessUi.Pump(view.Asking);
                view.ConfirmRemoval();
                HeadlessUi.Pump(view.Matching);
                log.WriteLine(view.StatusText);
            }
            switch (id)
            {
                case "C04":
                    Import("옷 a", Input(Two));
                    break;
                case "C05":
                    view.SetEditorNumber("배율", 0.7);
                    log.WriteLine("save=" + view.FlushCharacterEdit());
                    break;
                case "C06":
                    var stamp = AssetLibrary.StampOf(project);
                    var time = File.GetLastWriteTimeUtc(At(Field));
                    var size = new FileInfo(At(Field)).Length;
                    for (uint n = 1; n < 256; n++)
                    {
                        var png = FakePng.Make(192, 108, (n << 24) | 0x00A8C8FF);
                        if (png.Length != size || n == 0x7F) continue;
                        File.WriteAllBytes(At(Field), png);
                        log.WriteLine("red=" + n);
                        break;
                    }
                    Assert.NotEqual(FakePng.Make(192, 108), File.ReadAllBytes(At(Field)));
                    File.SetLastWriteTimeUtc(At(Field), time);
                    log.WriteLine($"sameTime={time == File.GetLastWriteTimeUtc(At(Field))} sameStamp={stamp == AssetLibrary.StampOf(project)}");
                    view.ReloadIfChanged();
                    Preview();
                    break;
                case "C14":
                    Import("그림 배경", Input(Field), Input(Gate));
                    Snapshot("batch");
                    Check();
                    Remove("그림 배경", "field");
                    Snapshot("removed");
                    Check();
                    File.Move(Directory.GetFiles(bin.Folder, "1-*").Single(), At(Field));
                    view.Reload();
                    HeadlessUi.Pump(view.Matching);
                    break;
                case "C15-add":
                    Import("옷 a", Input(Three));
                    break;
                case "C15-delete":
                    Remove("표정", "a/02");
                    break;
                default:
                    Import("그림 배경", Input(Field));
                    if (id == "C07")
                    {
                        Snapshot("replaced");
                        Check();
                        Restore(Field);
                    }
                    break;
            }
            Snapshot("after");
            Check();
        }
        finally { w.Close(); }
    }

    private static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
}
