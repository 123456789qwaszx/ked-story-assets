using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    private static void Run(Action<MainWindow, string, FakeBin> body, string variant = "original", Action<string>? prepare = null)
    {
        using Bench bench = new();
        string root = Copy(bench, variant);
        prepare?.Invoke(root);
        Show(root, new FakeBin(bench.Work), body);
    }

    private static void Show(string root, FakeBin bin, Action<MainWindow, string, FakeBin> body, IScriptQuery? scripts = null)
    {
        HeadlessUi.Run(() =>
        {
            var w = new MainWindow(root, scripts ?? FakeScripts.Uses(), new FakeOutside { Bin = bin });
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
        Assert.Contains("원본 일치", Text(w));
        RenderShots.Save(w, "R04-compact");
        var red = CompactImage(w);
        var initial = RenderShots.Enabled ? Encode(red) : [];
        var time = File.GetLastWriteTimeUtc(file);
        File.Copy(Fixture("Blue.png"), file, true);
        File.SetLastWriteTimeUtc(file, time);
        Assert.True(w.Editor.OpenAsset(One));
        Assert.Contains("현재 파일 · 변경됨", Select(w, Night));
        Assert.Contains("변경됨", Text(w));
        var blue = CompactImage(w);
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
        if (RenderShots.Enabled) Assert.Equal(initial, Encode(CompactImage(w)));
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
}