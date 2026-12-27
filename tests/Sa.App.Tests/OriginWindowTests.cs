using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed class OriginWindowTests
{
    private static void Run(Action<MainWindow, string, FakeBin> body, string variant = "original", Action<string>? prepare = null)
    {
        using Bench bench = new();
        string root = Copy(bench, variant);
        prepare?.Invoke(root);
        FakeBin bin = new(bench.Work);
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(root, FakeScripts.Uses(), new FakeOutside { Bin = bin });
            w.Show();
            try
            {
                HeadlessUi.Pump(w.Editor.Matching);
                body(w, root, bin);
            }
            finally { w.Close(); }
        });
    }

    private static string Text(MainWindow w)
    {
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
        HeadlessUi.Pump(w.Editor.ReadingOrigins);
        HeadlessUi.Pump(Thumbnails.Pending);
        var labels = w.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Name == "OriginInfo");
        return string.Join("\n", labels.Select(t => t.Text));
    }

    private static string Select(MainWindow w, string path)
    {
        Assert.True(w.Editor.OpenAsset(path));
        return Text(w);
    }

    private static void Reload(MainWindow w)
    {
        w.Editor.Reload();
        HeadlessUi.Pump(w.Editor.Matching);
    }

    [Fact]
    public void C01_C03_C06_C07_D01_D08() => Run((w, root, _) =>
    {
        var file = Path.Combine(root, Night);
        var ledger = Path.Combine(root, "ked-sources.json");
        var before = Select(w, Night);
        Assert.Contains("가져올 때 기록 · 나래", before);
        Assert.Contains("현재 파일 · 원본 일치", before);
        w.ChangeMode(true);
        Assert.Contains("원본 일치", Text(w));
        Bitmap Picture() => Assert.IsAssignableFrom<Bitmap>(w.GetVisualDescendants().OfType<Image>()
            .Single(i => i.IsEffectivelyVisible && i.Width == 224).Source);
        static byte[] Encode(Bitmap bitmap)
        {
            using MemoryStream stream = new();
            bitmap.Save(stream, new PngBitmapEncoderOptions());
            return stream.ToArray();
        }
        RenderShots.Save(w, "R04-compact");
        var red = Picture();
        var initial = RenderShots.Enabled ? Encode(red) : [];
        var time = File.GetLastWriteTimeUtc(file);
        File.Copy(Fixture("Blue.png"), file, true);
        File.SetLastWriteTimeUtc(file, time);
        w.ChangeMode(false);
        Assert.True(w.Editor.OpenAsset(One));
        Assert.Contains("현재 파일 · 변경됨", Select(w, Night));
        w.ChangeMode(true);
        Assert.Contains("변경됨", Text(w));
        var blue = Picture();
        Assert.NotSame(red, blue);
        if (RenderShots.Enabled) Assert.NotEqual(initial, Encode(blue));
        var text = File.ReadAllText(ledger);
        var date = File.GetLastWriteTimeUtc(ledger);
        File.WriteAllText(ledger, text.Replace("나래", "가을"));
        File.SetLastWriteTimeUtc(ledger, date);
        Reload(w);
        Assert.Contains("가을", Text(w));
        File.Copy(Fixture("Red.png"), file, true);
        File.SetLastWriteTimeUtc(file, time);
        Reload(w);
        Assert.Contains("원본 일치", Text(w));
        if (RenderShots.Enabled) Assert.Equal(initial, Encode(Picture()));
    });

    [Fact]
    public void D02_C04_C15() => Run((w, _, _) =>
    {
        Assert.Contains("변경됨", Select(w, Night));
        Assert.Contains("원본 일치", Select(w, One));
        Assert.Contains("이미지 1개 변경 · 1개 추가 · 설정 변경", Text(w));
        Assert.Contains("변경됨", Select(w, Two));
        Assert.True(w.Editor.OpenAsset(One));
        Assert.True(w.Editor.OpenAsset(Two));
        Assert.Contains("추가됨 · 이용 조건 별도 확인", Select(w, Three));
        Assert.DoesNotContain("현재 파일 · 원본 일치", Text(w));
        RenderShots.Save(w, "R04-mixed");
        w.ChangeMode(true);
        Assert.Contains("이미지 1개 변경 · 1개 추가 · 설정 변경", Text(w));
    }, "mixed");

    [Fact]
    public void D03() => Run((w, _, _) =>
    {
        Assert.Contains("원본 일치", Select(w, "assets/backgrounds/night_168e6774.png"));
    }, "alternate");

    [Fact]
    public void D04() => Run((w, _, _) => Assert.Contains("변경됨", Select(w, Night)), "mixed", Reapply);

    [Fact]
    public void D05_C04_C15_ReplaceAddRemove() => Run((w, root, bin) =>
    {
        var view = w.Editor;
        var ledger = File.ReadAllBytes(Path.Combine(root, "ked-sources.json"));
        Select(w, Two);
        var input = FakeProject.AddBytes(Path.GetDirectoryName(root)!, "02.png", File.ReadAllBytes(Fixture("Red.png")));
        view.DropFiles("옷 a", [input]);
        view.SetIntakeReplace(0, true);
        Assert.Equal(2, Text(w).Split("현재 파일 · 원본 일치").Length - 1);
        RenderShots.Save(w, "R04-replace");
        view.ConfirmIntake();
        HeadlessUi.Pump(view.Matching);
        Assert.Contains("이미지 1개 변경", Text(w));
        Assert.Contains("원본 일치", Select(w, One));
        var add = FakeProject.AddBytes(Path.GetDirectoryName(root)!, "03.png", File.ReadAllBytes(input));
        view.DropFiles("옷 a", [add]);
        view.ConfirmIntake();
        HeadlessUi.Pump(view.Matching);
        Assert.Contains("추가됨", Text(w));
        view.RemoveItem("표정", "a/02");
        HeadlessUi.Pump(view.Asking);
        view.ConfirmRemoval();
        HeadlessUi.Pump(view.Matching);
        Assert.Contains("1개 누락", Select(w, One));
        File.Move(Directory.GetFiles(bin.Folder, "0-*").Single(), Path.Combine(root, Two));
        Reload(w);
        Assert.DoesNotContain("누락", Text(w));
        Assert.Equal(ledger, File.ReadAllBytes(Path.Combine(root, "ked-sources.json")));
    });

    [Fact]
    public void C05_SettingsHistory() => Run((w, root, _) =>
    {
        var png = File.ReadAllBytes(Path.Combine(root, One));
        Assert.DoesNotContain("설정 변경", Select(w, One));
        w.Editor.SetEditorNumber("배율", 0.7);
        Assert.Equal(CharacterWriteOutcome.Written, w.Editor.FlushCharacterEdit());
        Assert.Contains("원본 일치", Text(w));
        Assert.Contains("설정 변경", Text(w));
        w.Editor.TraverseHistory(false);
        Assert.DoesNotContain("설정 변경", Text(w));
        w.Editor.TraverseHistory(true);
        Assert.Contains("설정 변경", Text(w));
        Assert.Equal(png, File.ReadAllBytes(Path.Combine(root, One)));
    }, prepare: root =>
    {
        // The shared fixture contains {}. Give the editor valid settings and a matching baseline.
        var file = FakeProject.AddTunedCharacterFile(root, "mina");
        var ledger = Path.Combine(root, "ked-sources.json");
        var doc = JsonNode.Parse(File.ReadAllText(ledger))!;
        var actor = doc["credits"]![1]!;
        var baseline = actor["baseline"]!;
        var settings = baseline["files"]![2]!;
        settings["size"] = new FileInfo(file).Length;
        settings["sha256"] = Hash(File.ReadAllBytes(file));
        var id = Hash(System.Text.Encoding.UTF8.GetBytes(baseline.ToJsonString()));
        actor["id"] = id;
        actor["originId"] = id;
        File.WriteAllText(ledger, doc.ToJsonString());
        static string Hash(byte[] bytes) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
    });

    [Fact]
    public void C10_D06() => Run((w, root, _) =>
    {
        var file = Path.Combine(root, "ked-sources.json");
        var doc = JsonNode.Parse(File.ReadAllText(file))!;
        var row = doc["credits"]![0]!;
        row["source"] = null;
        File.WriteAllText(file, doc.ToJsonString());
        Assert.Contains("조건 미기록", Select(w, Night));
        doc["credits"]!.AsArray().Add(row.DeepClone());
        File.WriteAllText(file, doc.ToJsonString());
        Assert.Contains("기록 오류", Select(w, Night));
        Assert.DoesNotContain("나래", Select(w, One));
        doc["credits"]!.AsArray().RemoveAt(2);
        var hash = row["baseline"]!["files"]![0]!["sha256"]!;
        File.WriteAllText(file, doc.ToJsonString().Replace(hash.GetValue<string>(), new string('0', 64)));
        Assert.Contains("기록 오류", Select(w, One));
        File.WriteAllText(file, "{");
        Assert.Contains("기록 오류", Select(w, One));
        doc["format"] = "ked-sources/1";
        foreach (var credit in doc["credits"]!.AsArray())
        {
            credit!.AsObject().Remove("originId");
            credit.AsObject().Remove("baseline");
        }
        File.WriteAllText(file, doc.ToJsonString());
        Assert.Contains("기준 없음", Select(w, One));
        File.Delete(file);
        Assert.Contains("출처 미기록", Select(w, Night));
    });

    [Fact]
    public void C14_PartialFailureAndRestore() => Run((w, root, bin) =>
    {
        var view = w.Editor;
        Select(w, Night);
        var outside = Path.GetDirectoryName(root)!;
        var input = FakeProject.AddBytes(outside, "night.png", File.ReadAllBytes(Fixture("Blue.png")));
        var second = FakeProject.AddBytes(outside, "other.png", File.ReadAllBytes(input));
        var existing = FakeProject.AddPicture(root, "backgrounds", "other");
        var original = File.ReadAllBytes(existing);
        Reload(w);
        Select(w, Night);
        view.DropFiles("그림 배경", [input, second]);
        view.SetIntakeReplace(0, true);
        view.SetIntakeReplace(1, true);
        File.Move(second, second + ".away");
        view.ConfirmIntake();
        HeadlessUi.Pump(view.Matching);
        Assert.Contains("1개 실패", view.StatusText);
        Assert.Contains("변경됨", Text(w));
        Assert.Contains("가져올 파일이나 폴더를 찾을 수 없습니다", view.StatusText);
        Assert.Equal(original, File.ReadAllBytes(existing));
        Assert.Contains("출처 미기록", Select(w, "assets/backgrounds/other.png"));
        Select(w, Night);
        view.RemoveItem("그림 배경", "night");
        HeadlessUi.Pump(view.Asking);
        view.ConfirmRemoval();
        HeadlessUi.Pump(view.Matching);
        Assert.False(view.OpenAsset(Night));
        File.Move(Directory.GetFiles(bin.Folder, "1-*").Single(), Path.Combine(root, Night));
        Reload(w);
        Assert.Contains("변경됨", Select(w, Night));
    });
}
