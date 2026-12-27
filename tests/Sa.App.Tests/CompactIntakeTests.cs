using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    private static void PickAdd(MainWindow w, params string[] files)
    {
        bool asked = false;
        w.Editor.IntakePicker = options =>
        {
            Assert.True(options.AllowMultiple);
            asked = true;
            return Task.FromResult<IReadOnlyList<string>>(files);
        };
        Click(w, "CompactAdd");
        Assert.True(asked);
    }

    private static void SubmitAdd(MainWindow w)
    {
        var size = w.ClientSize;
        foreach (var id in new[] { "CancelAdd", "ConfirmAdd" })
        {
            var button = Visible<Button>(w, id);
            var pos = button.TranslatePoint(default, w)!.Value;
            Assert.InRange(pos.X, 0, size.Width - button.Bounds.Width + 1);
            Assert.InRange(pos.Y, 0, size.Height - button.Bounds.Height + 1);
        }
        Click(w, "ConfirmAdd");
        HeadlessUi.Pump(w.Editor.Matching);
        Text(w);
        Assert.True(w.Editor.IsCompact);
        Assert.Null(w.Editor.IntakeSheet);
        Assert.Equal(size, w.ClientSize);
    }

    [Theory]
    [InlineData(false, 320, 760)]
    [InlineData(true, 280, 420)]
    public void R06_EmptyThenSelected(bool audio, int width, int height)
    {
        using var bench = new Bench();
        var project = FakeProject.Make(bench.Work);
        string Source(string key) => FakeProject.AddBytes(bench.Work, key + (audio ? ".wav" : ".png"),
            audio ? FakeWav.Make() : FakePng.Make(240, 135));
        var a = Source("beach");
        var b = Source("garden");
        var other = Source("river");
        var bin = new FakeBin(bench.Work);
        Show(project, bin, (w, _, _) =>
        {
            w.ChangeMode(true);
            w.Width = width;
            w.Height = height;
            Text(w);
            Click(w, audio ? "CompactSection3" : "CompactSection0");
            PickAdd(w);
            Assert.Null(w.Editor.IntakeSheet);
            RenderShots.Save(w, $"R06-empty-{width}");
            PickAdd(w, b, a, a);
            Assert.Equal(2, w.Editor.IntakeSheet!.PlaceCount);
            RenderShots.Save(w, $"R06-add-{width}");
            Click(w, "CancelAdd");
            Assert.False(Directory.Exists(Path.Combine(project, "assets")));
            Drop(w, "CompactAddZone", b, a);
            SubmitAdd(w);
            var library = AssetLibrary.Read(project);
            Assert.Equal(2, audio ? library.Sounds.Count : library.Backgrounds.Count);
            if (audio)
            {
                Assert.Equal("beach", w.Editor.SoundKey);
                Assert.True(Visible<Button>(w, "CompactPlay").IsEnabled);
            }
            else
            {
                Assert.EndsWith("beach.png", w.Editor.CurrentPicture);
                Assert.NotNull(CompactImage(w));
            }
            Drop(w, "CompactPreview", a, b);
            Assert.Null(w.Editor.IntakeSheet);
            Assert.Contains("하나만", w.Editor.StatusText);
            PickAdd(w, a, other);
            Assert.Equal(IntakeState.Exists, w.Editor.IntakeSheet!.Rows[0].State);
            Assert.False(w.Editor.IntakeSheet.Rows[0].Replace);
            RenderShots.Save(w, $"R06-conflict-{width}");
            SubmitAdd(w);
            Assert.Contains("1개 건너뜀", w.Editor.StatusText);
            if (audio) Assert.Equal("river", w.Editor.SoundKey);
            else Assert.EndsWith("river.png", w.Editor.CurrentPicture);
            Assert.Empty(bin.Trashed);
            RenderShots.Save(w, $"R06-result-{width}");
        });
    }

    [Fact]
    public void R06_PictureKindsAndNestedKeys() => Run((w, project, bin) =>
    {
        w.ChangeMode(true);
        Text(w);
        Click(w, "CompactSection2");
        Assert.DoesNotContain(w.GetVisualDescendants(), c => c is Button { Name: "CompactAdd", IsEffectivelyVisible: true });
        Click(w, "CompactSection1");
        Drop(w, "CompactAddZone", Fixture("Blue.png"), Fixture("Red.png"));
        Visible<TextBox>(w, "AddName0").Text = "chapter/shore";
        Visible<ComboBox>(w, "AddKind").SelectedIndex = 1;
        Text(w);
        Assert.Contains("컷인 판", w.Editor.IntakeSheet!.Title);
        RenderShots.Save(w, "R06-picture");
        SubmitAdd(w);
        var library = AssetLibrary.Read(project);
        Assert.Contains(library.CutInPanels, p => p.Key == "chapter/shore");
        Assert.Contains(library.CutInPanels, p => p.Key == "red");
        Assert.EndsWith("shore.png", w.Editor.CurrentPicture);
        Assert.Empty(bin.Trashed);
    });

    [Fact]
    public void R06_FilterConflictAndPartialFailure() => Run((w, project, bin) =>
    {
        var work = Path.GetDirectoryName(project)!;
        var ledger = Path.Combine(project, "ked-sources.json");
        var before = Directory.GetFiles(project, "*", SearchOption.AllDirectories).ToDictionary(p => p, File.ReadAllBytes);
        var bytes = File.ReadAllBytes(Fixture("Blue.png"));
        var a = FakeProject.AddBytes(work, "night.png", bytes);
        var duplicate = FakeProject.AddBytes(work, "second/night.png", bytes);
        var bad = FakeProject.AddBytes(work, "bad.png", [1, 2]);
        var sound = FakeProject.AddBytes(work, "sound.wav", FakeWav.Make());
        var changed = FakeProject.AddBytes(work, "last.png", bytes);
        Select(w, Night);
        w.ChangeMode(true);
        Text(w);
        Visible<TextBox>(w, "CompactSearch").Text = "night";
        Text(w);
        Drop(w, "CompactAddZone", bad, changed, a, duplicate, sound);
        var sheet = w.Editor.IntakeSheet!;
        Assert.Equal(1, sheet.PlaceCount);
        Assert.Equal(3, sheet.Rows.Count(r => r.State == IntakeState.Blocked));
        var stamp = File.GetLastWriteTimeUtc(changed);
        File.Copy(Fixture("Red.png"), changed, true);
        File.SetLastWriteTimeUtc(changed, stamp);
        Visible<TextBox>(w, "AddName3").Text = "town/new";
        Text(w);
        Assert.Equal(2, w.Editor.IntakeSheet!.PlaceCount);
        RenderShots.Save(w, "R06-mixed");
        SubmitAdd(w);
        Assert.Contains("검색 해제", w.Editor.StatusText);
        Assert.Contains("1개 가져옴 · 1개 건너뜀 · 3개 실패", w.Editor.StatusText);
        Assert.Equal("", Visible<TextBox>(w, "CompactSearch").Text);
        Assert.EndsWith("new.png", w.Editor.CurrentPicture);
        Assert.Equal(bytes, File.ReadAllBytes(w.Editor.CurrentPicture!));
        Assert.Single(Directory.GetFiles(project, "*", SearchOption.AllDirectories).Except(before.Keys));
        foreach (var pair in before) Assert.Equal(pair.Value, File.ReadAllBytes(pair.Key));
        Assert.Equal(before[ledger], File.ReadAllBytes(ledger));
        Assert.Empty(bin.Trashed);
        RenderShots.Save(w, "R06-partial");
        Click(w, "RetryAdd");
        Assert.Equal(3, w.Editor.IntakeSheet!.Rows.Count);
        Assert.DoesNotContain(w.Editor.IntakeSheet.Rows, row => row.Source == "night.png");
        Assert.Equal(1, w.Editor.IntakeSheet.PlaceCount);
        SubmitAdd(w);
        Assert.Equal(3, AssetLibrary.Read(project).Backgrounds.Count);
        Assert.Equal(before[ledger], File.ReadAllBytes(ledger));
    });

    [Fact]
    public void R06_DestinationCreatedDuringConfirmation() => Run((w, project, bin) =>
    {
        Select(w, Night);
        w.ChangeMode(true);
        Text(w);
        PickAdd(w, Fixture("Blue.png"));
        var existing = FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "blue");
        var original = File.ReadAllBytes(existing);
        SubmitAdd(w);
        Assert.Contains("1개 실패", w.Editor.StatusText);
        Assert.Equal(original, File.ReadAllBytes(existing));
        Assert.Empty(bin.Trashed);
        Click(w, "RetryAdd");
        Assert.False(Visible<Button>(w, "ConfirmAdd").IsEnabled);
        Visible<TextBox>(w, "AddName0").Text = "blue_copy";
        Text(w);
        SubmitAdd(w);
        Assert.EndsWith("blue_copy.png", w.Editor.CurrentPicture);
        Assert.Equal(original, File.ReadAllBytes(existing));
    });

    [Fact]
    public void R06_LatePickerAndStaleAdd() => Run((w, project, bin) =>
    {
        var second = FakeProject.Make(Path.GetDirectoryName(project)!, "second");
        Select(w, Night);
        w.ChangeMode(true);
        Text(w);
        var pending = new TaskCompletionSource<IReadOnlyList<string>>();
        w.Editor.IntakePicker = _ => pending.Task;
        Click(w, "CompactAdd");
        w.Editor.OpenProject(second);
        HeadlessUi.Pump(w.Editor.Matching);
        pending.SetResult([Fixture("Blue.png")]);
        Text(w);
        Assert.Null(w.Editor.IntakeSheet);
        PickAdd(w, Fixture("Blue.png"));
        var stale = Visible<Button>(w, "ConfirmAdd");
        w.Editor.OpenProject(project);
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(Directory.Exists(Path.Combine(second, "assets")));
        Assert.Single(AssetLibrary.Read(project).Backgrounds);
        Assert.Empty(bin.Trashed);
    });
}
