using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    private static T Visible<T>(MainWindow w, string name) where T : Control =>
        w.GetVisualDescendants().OfType<T>().Single(c => c.IsEffectivelyVisible && c.Name == name);

    private static void Click(MainWindow w, string name)
    {
        var button = Visible<Button>(w, name);
        Assert.True(button.IsEffectivelyEnabled, name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Text(w);
    }

    private static void Drop(MainWindow w, string name, params string[] names)
    {
        var area = name == "SelectedRow"
            ? Visible<ListBox>(w, "CompactList").GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "night.png")
            : Visible<Control>(w, name);
        using var data = new DataTransfer();
        foreach (var path in names)
        {
            var file = w.StorageProvider.TryGetFileFromPathAsync(new Uri(path)).GetAwaiter().GetResult();
            Assert.NotNull(file);
            data.Add(DataTransferItem.CreateFile(file));
        }
        var args = new DragEventArgs(DragDrop.DropEvent, data, area, new Point(2, 2), KeyModifiers.None);
        area.RaiseEvent(args);
        Assert.True(args.Handled);
        Text(w);
    }

    private static void Pick(MainWindow w, string button, string? file)
    {
        bool asked = false;
        w.Editor.ReplacementPicker = options =>
        {
            asked = true;
            Assert.False(options.AllowMultiple);
            return Task.FromResult<IReadOnlyList<string>>(file == null ? [] : [file]);
        };
        Click(w, button);
        Assert.True(asked);
    }

    private static void Accept(MainWindow w)
    {
        Click(w, "ConfirmReplacement");
        HeadlessUi.Pump(w.Editor.Matching);
        Text(w);
        Assert.Null(w.Editor.IntakeSheet);
        Assert.Contains("같은 장면을 다시 재생", w.Editor.StatusText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void R05_PickDropCancelAndKeepKey(bool compact) => Run((w, project, bin) =>
    {
        var view = w.Editor;
        var file = Path.GetFullPath(Night, project);
        string external = FakeProject.AddBytes(Path.GetDirectoryName(project)!, "다른 이름.png", File.ReadAllBytes(Fixture("Blue.png")));
        string wrong = FakeProject.AddBytes(Path.GetDirectoryName(project)!, "bad.png", [1,2,3]);
        Select(w, Night);
        if (compact)
        {
            w.ChangeMode(true);
            w.Width = 280;
            w.Height = 420;
        }
        Text(w);
        string button = compact ? "CompactReplace" : "ReplacePicture";
        string area = compact ? "CompactPreview" : "PictureDrop";
        var size = w.ClientSize;
        Pick(w, button, null);
        Assert.Null(view.IntakeSheet);
        Pick(w, button, file);
        Assert.Contains("같은 파일", view.StatusText);
        Drop(w, area, wrong);
        Assert.Null(view.IntakeSheet);
        Assert.Contains("PNG", view.StatusText);
        Drop(w, area, external, wrong);
        Assert.Null(view.IntakeSheet);
        Assert.Contains("하나만", view.StatusText);
        Pick(w, button, external);
        Assert.NotNull(view.IntakeSheet);
        var confirm = Visible<Button>(w, "ConfirmReplacement");
        var point = confirm.TranslatePoint(default, w)!.Value;
        Assert.InRange(point.X, 0, size.Width - confirm.Bounds.Width + 1);
        Assert.InRange(point.Y, 0, size.Height - confirm.Bounds.Height + 1);
        RenderShots.Save(w, compact ? "R05-minimum" : "R05-wide");
        Click(w, "CancelReplacement");
        Assert.Empty(bin.Trashed);
        Assert.Equal(size, w.ClientSize);
        Assert.Equal(file, view.CurrentPicture);
        Drop(w, compact ? "SelectedRow" : area, external);
        Assert.Contains("원본 일치", Text(w));
        Accept(w);
        Assert.Equal(size, w.ClientSize);
        Assert.Equal(compact, view.IsCompact);
        Assert.Equal(file, view.CurrentPicture);
        Assert.Equal(File.ReadAllBytes(external), File.ReadAllBytes(file));
        Assert.Contains("변경됨", Text(w));
        Assert.Equal(file, Assert.Single(bin.Trashed));
        Assert.Single(AssetLibrary.Read(project).Backgrounds);
        if (compact) RenderShots.Save(w, "R05-minimum-done");
    });

    [Fact]
    public void R05_CompactFaceAndWideAudio() => Run((w, project, bin) =>
    {
        var first = File.ReadAllBytes(Path.Combine(project, One));
        Select(w, Two);
        w.ChangeMode(true);
        Text(w);
        Pick(w, "CompactReplace", Fixture("Red.png"));
        Accept(w);
        Assert.Equal(first, File.ReadAllBytes(Path.Combine(project, One)));
        Assert.Equal(first, File.ReadAllBytes(Path.Combine(project, Two)));
        Assert.Equal("02", w.Editor.Stand!.Expression);
        Assert.Contains("이미지 1개 변경", Text(w));
        Click(w, "CompactSection3");
        var wav = FakeProject.AddBytes(Path.GetDirectoryName(project)!, "sound.wav", FakeWav.Make(frames: 1000));
        Drop(w, "CompactPreview", wav);
        RenderShots.Save(w, "R05-audio");
        Click(w, "CancelReplacement");
        w.ChangeMode(false);
        Text(w);
        Pick(w, "ReplaceSound", wav);
        Accept(w);
        Assert.Equal("se/bell", w.Editor.SoundKey);
        Assert.Equal(File.ReadAllBytes(wav), File.ReadAllBytes(Path.Combine(project, "assets/audio/Se/Bell.WAV")));
        Assert.Equal(2, bin.Trashed.Count);
    }, prepare: project => FakeProject.AddSound(project, "Se/Bell", extension: ".WAV"));

    [Fact]
    public void R05_LatePickerAndStaleConfirm() => Run((w, project, bin) =>
    {
        var second = FakeProject.Make(Path.GetDirectoryName(project)!, "second");
        FakeProject.AddPicture(second, "backgrounds", "night");
        Select(w, Night);
        var deferred = new TaskCompletionSource<IReadOnlyList<string>>();
        w.Editor.ReplacementPicker = _ => deferred.Task;
        Click(w, "ReplacePicture");
        w.Editor.OpenProject(second);
        HeadlessUi.Pump(w.Editor.Matching);
        Select(w, Night);
        deferred.SetResult([Fixture("Blue.png")]);
        Text(w);
        Assert.Null(w.Editor.IntakeSheet);
        Pick(w, "ReplacePicture", Fixture("Blue.png"));
        var stale = Visible<Button>(w, "ConfirmReplacement");
        w.Editor.OpenProject(project);
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Empty(bin.Trashed);
        Assert.Null(w.Editor.IntakeSheet);
    });

    [Fact]
    public void R05_ChangedInputAndReadOnlyTarget() => Run((w, project, bin) =>
    {
        var destination = Path.GetFullPath(Night, project);
        var original = File.ReadAllBytes(destination);
        var input = FakeProject.AddBytes(Path.GetDirectoryName(project)!, "input.png", File.ReadAllBytes(Fixture("Blue.png")));
        Select(w, Night);
        w.ChangeMode(true);
        Text(w);
        Pick(w, "CompactReplace", input);
        var stamp = File.GetLastWriteTimeUtc(input);
        File.WriteAllBytes(input, original);
        File.SetLastWriteTimeUtc(input, stamp);
        Click(w, "ConfirmReplacement");
        HeadlessUi.Pump(w.Editor.Matching);
        Assert.Contains("실패", w.Editor.StatusText);
        Assert.Empty(bin.Trashed);
        Assert.Equal(original, File.ReadAllBytes(destination));
        var attributes = File.GetAttributes(destination);
        try
        {
            File.SetAttributes(destination, attributes | FileAttributes.ReadOnly);
            Reload(w);
            Text(w);
            Assert.False(Visible<Button>(w, "CompactReplace").IsEnabled);
            Drop(w, "CompactPreview", Fixture("Blue.png"));
            Assert.Null(w.Editor.IntakeSheet);
            Assert.Empty(bin.Trashed);
        }
        finally { File.SetAttributes(destination, attributes); }
    });

    private sealed class SampleAttribute : TheoryAttribute
    {
        public SampleAttribute()
        {
            if (Environment.GetEnvironmentVariable("SA_R05_PACKAGES") == null) Skip = "R05 package root required";
        }
    }

    [Sample]
    [InlineData("classic", "Long/final", "6B5C39DF47B6DA4198ED94BA32546EAB2019D9E09CDC27DAEB2F71476F60E0D4", "booth_listen")]
    [InlineData("cycle", "R03", "969F706645C8E7F33DB9C27C9336F66B7948A648DE531C5F115297925EAA5357", "harbor")]
    public void R05_Sample(string variant, string build, string digest, string key)
    {
        using Bench bench = new();
        string id = "ked-template-" + variant;
        string zip = Path.Combine(Environment.GetEnvironmentVariable("SA_R05_PACKAGES")!, id,
            "Builds", build, "templates", id, "0.7.2", id + "-v0.7.2-win-x64.zip");
        static string Hash(string path)
        {
            using var input = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(input));
        }
        Assert.Equal(digest, Hash(zip));
        var project = Path.Combine(bench.Work, "내 이야기");
        using (var archive = ZipFile.OpenRead(zip))
        {
            const string prefix = "sample-project/";
            foreach (var entry in archive.Entries.Where(e => e.FullName.StartsWith(prefix, StringComparison.Ordinal) && e.Name != ""))
            {
                string file = Path.GetFullPath(entry.FullName[prefix.Length..], project);
                Assert.StartsWith(project + Path.DirectorySeparatorChar, file);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                entry.ExtractToFile(file);
            }
            using var manifest = archive.GetEntry("ked-template.json")!.Open();
            FakeProject.AddFile(project, "ked-project.json", JsonSerializer.Serialize(new
            {
                format = "ked-project/2", projectId = Guid.NewGuid().ToString("N"), name = "내 이야기",
                template = new { id, version = "0.7.2", fingerprint = Convert.ToHexStringLower(SHA256.HashData(manifest)), contentVersion = 1, saveVersion = 1 }
            }));
        }
        var target = Path.Combine(project, "assets", "backgrounds", key + ".png");
        var before = Directory.GetFiles(project, "*", SearchOption.AllDirectories).ToDictionary(f => f, Hash);
        var other = FakeProject.AddBytes(bench.Work, "새 배경.png", FakePng.Make(1280, 720, 0x217C7EFF));
        var bin = new FakeBin(bench.Work);
        var cli = Path.Combine(Environment.GetEnvironmentVariable("SA_R05_PACKAGES")!, "ked-story-tools", "artifacts", "R03", "cli", "st.exe");
        File.WriteAllText(Path.Combine(bench.Work, "st.txt"), cli);
        var scripts = new StScriptQuery(bench.Work);
        Show(project, bin, (w, _, _) =>
        {
            Select(w, target);
            w.ChangeMode(true);
            Text(w);
            RenderShots.Save(w, $"R05-{variant}-selected");
            Pick(w, "CompactReplace", other);
            Assert.Contains(w.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible &&
                b.Content is TextBlock { Text: { } label } && label.Contains(variant == "classic" ? "summer_frequency" : "ch_open"));
            RenderShots.Save(w, $"R05-{variant}-compare");
            Accept(w);
            Assert.Equal(target, w.Editor.CurrentPicture);
            RenderShots.Save(w, $"R05-{variant}-done");
        }, scripts);
        Show(project, bin, (w, _, _) =>
        {
            Select(w, target);
            w.ChangeMode(true);
            Text(w);
            if (RenderShots.Enabled)
            {
                using var input = File.OpenRead(other);
                using var expected = Bitmap.DecodeToWidth(input, 480);
                Assert.Equal(Encode(expected), Encode(CompactImage(w)));
            }
        }, scripts);
        Assert.Equal(Hash(other), Hash(target));
        Assert.NotEqual(before[target], Hash(target));
        Assert.Equal(before.Count, Directory.GetFiles(project, "*", SearchOption.AllDirectories).Length);
        foreach (var entry in before.Where(pair => pair.Key != target)) Assert.Equal(entry.Value, Hash(entry.Key));
        Assert.Equal(digest, Hash(zip));
    }
}
