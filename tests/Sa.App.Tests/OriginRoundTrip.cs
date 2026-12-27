using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    private static Bitmap CompactImage(MainWindow w) => Assert.IsAssignableFrom<Bitmap>(
        w.GetVisualDescendants().OfType<Image>().Single(i => i.IsEffectivelyVisible && i.Width == 224).Source);

    private static byte[] Encode(Bitmap bitmap)
    {
        using MemoryStream stream = new();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        return stream.ToArray();
    }

    // No Launcher installation or personal library in normal test runs.
    [Fact]
    public void RoundTrip()
    {
        using Bench bench = new();
        var external = Environment.GetEnvironmentVariable("SA_R04_EDIT_ROOT");
        string project;
        if (external == null) project = Copy(bench);
        else
        {
            Assert.True(RenderShots.Enabled);
            project = Prepared(external);
        }
        var ledger = Path.Combine(project, "ked-sources.json");
        var original = File.ReadAllBytes(ledger);
        var red = File.ReadAllBytes(Fixture("Red.png"));
        var blue = File.ReadAllBytes(Fixture("Blue.png"));
        var index = new AssetOrigin(project);
        byte[] Read(string path) => File.ReadAllBytes(Path.Combine(project, path));

        // Check every precondition before the first edit. A second invocation must fail closed.
        Assert.Equal(red, Read(Night));
        Assert.Equal(red, Read(One));
        Assert.Equal(blue, Read(Two));
        Assert.Equal("{}"u8.ToArray(), Read(Settings));
        foreach (var path in new[] { Night, One, Two, Settings })
        {
            var item = index.Inspect(path);
            Assert.Equal(OriginRecord.Recorded, item.Record);
            Assert.Equal(OriginState.Same, item.Selected.State);
            Assert.Equal(item.OriginId, item.Id);
            Assert.Equal("개인 시험만 허용", item.Source!.Terms);
        }

        Show(project, new FakeBin(bench.Work), (w, _, bin) =>
        {
            void Check(string path, string color, string state)
            {
                var detail = Select(w, path);
                Assert.Contains("가져올 때 기록 · 나래", detail);
                Assert.Contains("현재 파일 · " + state, detail);
                w.ChangeMode(true);
                Assert.True(w.Editor.IsCompact);
                Assert.Contains("현재 파일 · " + state, Text(w));
                if (RenderShots.Enabled)
                {
                    using Bitmap expected = new(Fixture(color + ".png"));
                    Assert.Equal(Encode(expected), Encode(CompactImage(w)));
                }
                w.ChangeMode(false);
            }

            void Replace(string path, string zone, byte[] bytes)
            {
                var input = FakeProject.AddBytes(bench.Work, Path.GetFileName(path), bytes);
                var view = w.Editor;
                view.DropFiles(zone, [input]);
                Assert.Equal(IntakeState.Exists, Assert.Single(view.IntakeSheet!.Rows).State);
                view.SetIntakeReplace(0, true);
                Assert.Equal(2, Text(w).Split("현재 파일 · 원본 일치").Length - 1);
                view.ConfirmIntake();
                HeadlessUi.Pump(view.Matching);
                Assert.Contains("현재 파일 · 변경됨", Text(w));
                Assert.Equal(original, File.ReadAllBytes(ledger));
                Assert.Equal(bytes, Read(path));
            }

            Check(Night, "Red", "원본 일치");
            Replace(Night, "그림 배경", blue);
            Check(Night, "Blue", "변경됨");
            Check(Two, "Blue", "원본 일치");
            Replace(Two, "옷 a", red);
            Check(Two, "Red", "변경됨");
            Check(One, "Red", "원본 일치");
            Assert.Contains("이미지 1개 변경", Text(w));
            Assert.Equal(2, bin.Trashed.Count);
        });

        Assert.Equal(red, Read(One));
        Assert.Equal(original, File.ReadAllBytes(ledger));
        CheckEdited(project);
    }

    private static string Prepared(string root)
    {
        Assert.True(Path.IsPathFullyQualified(root));
        for (var parent = new DirectoryInfo(root); parent != null; parent = parent.Parent)
            Assert.False(parent.Attributes.HasFlag(FileAttributes.ReparsePoint));
        Assert.Equal("Launcher R04", File.ReadAllText(Path.Combine(root, "test-only.txt")));
        string project = Path.Combine(root, "project");
        Assert.Equal(project, AssetProject.Find(project));
        foreach (var path in new[] { Night, One, Two, Settings, "ked-sources.json" })
        {
            var current = project;
            foreach (var part in path.Split('/'))
            {
                current = Path.Combine(current, part);
                Assert.False(File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint));
            }
        }
        Assert.Equal(File.ReadAllBytes(Path.Combine(root, "original.json")),
            File.ReadAllBytes(Path.Combine(project, "ked-sources.json")));
        return project;
    }

    private static void CheckEdited(string project)
    {
        var index = new AssetOrigin(project);
        foreach (var path in new[] { Night, One, Two, Settings })
        {
            var item = index.Inspect(path);
            Assert.Equal(OriginRecord.Recorded, item.Record);
            Assert.Equal(path is Night or Two ? OriginState.Changed : OriginState.Same, item.Selected.State);
            Assert.StartsWith(path == Night ? "168e67743499" : "f7294f8dc394", item.OriginId);
        }
    }

    [Fact]
    public void ReadReappliedWithoutLibrary()
    {
        using Bench bench = new();
        var root = Environment.GetEnvironmentVariable("SA_R04_REVIEW_ROOT");
        if (root == null)
        {
            Run((w, _, _) =>
            {
                var text = Select(w, Night);
                Assert.Contains("나래", text);
                Assert.Contains("현재 파일 · 변경됨", text);
            }, "mixed", Reapply);
            return;
        }
        CheckEdited(Prepared(root));
        foreach (var name in new[] { "direct", "reapplied" })
        {
            // Reopen just the project data outside the directory containing Launcher's library.
            var project = Path.Combine(bench.Work, name);
            foreach (var path in new[] { "ked-project.json", "ked-sources.json", Night, One, Two, Settings })
                FakeProject.AddBytes(project, path, File.ReadAllBytes(Path.Combine(root, name, path)));
            CheckEdited(project);
            Show(project, new FakeBin(bench.Work), (w, _, _) =>
            {
                Assert.Contains("현재 파일 · 변경됨", Select(w, Night));
                Assert.Contains("현재 파일 · 원본 일치", Select(w, One));
                Assert.Contains("현재 파일 · 변경됨", Select(w, Two));
            });
        }
    }
}
