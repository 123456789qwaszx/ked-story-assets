using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Sa.Core.Tests.OriginFixture;
using static Sa.Core.OriginState;

namespace Sa.Core.Tests;

public sealed class OriginTests
{
    [Theory]
    [InlineData("original", Same, Same, Same)]
    [InlineData("mixed", Changed, Changed, Changed)]
    public void D01_D02(string variant, OriginState night, OriginState second, OriginState settings)
    {
        using Bench bench = new();
        var root = Copy(bench, variant);
        var index = new AssetOrigin(root);
        var background = index.Inspect(Night);
        Assert.Null(background.Problem);
        Assert.Equal(OriginRecord.Recorded, background.Record);
        Assert.StartsWith("168e67743499", background.OriginId);
        Assert.Equal(night, background.Selected.State);
        var mina = index.Inspect(One);
        Assert.Equal(OriginRecord.Recorded, mina.Record);
        Assert.StartsWith("f7294f8dc394", mina.OriginId);
        Assert.Equal(Same, mina.Selected.State);
        Assert.Equal(second, mina.Files.Single(f => f.Path == Two).State);
        Assert.Equal(settings, mina.Files.Single(f => f.Role == OriginRole.Settings).State);
        if (variant == "mixed") Assert.Equal(Added, index.Inspect(Three).Selected.State);
    }

    [Fact]
    public void D03_D04_D08()
    {
        using Bench bench = new();
        var other = new AssetOrigin(Copy(bench, "alternate")).Inspect("assets/backgrounds/night_168e6774.png");
        Assert.Equal(Same, other.Selected.State);
        Assert.Equal("나래", other.Source!.Creator);
        var root = Copy(bench);
        var index = new AssetOrigin(root);
        string file = Path.Combine(root, Night);
        string ledger = Path.Combine(root, "ked-sources.json");
        var time = File.GetLastWriteTimeUtc(file);
        File.Copy(Fixture("Blue.png"), file, true);
        File.SetLastWriteTimeUtc(file, time);
        Assert.Equal(Changed, index.Inspect(Night).Selected.State);
        var text = File.ReadAllText(ledger);
        File.WriteAllText(ledger, text.Replace("나래", "가을"));
        Assert.Equal("가을", index.Inspect(Night).Source!.Creator);
        Reapply(root);
        var result = index.Inspect(Night);
        Assert.StartsWith("9cdaabe11bd1", result.Id);
        Assert.Equal(other.OriginId, result.OriginId);
        Assert.Equal(Changed, result.Selected.State);
        File.Copy(Fixture("Red.png"), file, true);
        Assert.Equal(Same, index.Inspect(Night).Selected.State);
    }

    [Fact]
    public void D05_IndependentFilesAndReadFailure()
    {
        using Bench bench = new();
        var root = Copy(bench);
        var index = new AssetOrigin(root);
        using (File.Open(Path.Combine(root, Two), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(Unknown, index.Inspect(Two).Selected.State);
            Assert.Equal(Same, index.Inspect(One).Selected.State);
        }
        File.Delete(Path.Combine(root, Two));
        Assert.Equal(Missing, index.Inspect(Two).Selected.State);
        Assert.Equal(Same, index.Inspect(One).Selected.State);
        File.Copy(Fixture("Blue.png"), Path.Combine(root, Two));
        FakeProject.AddTunedCharacterFile(root, "mina");
        Assert.Equal(Changed, index.Inspect(Settings).Selected.State);
        Assert.All(index.Inspect(One).Files.Where(f => f.Role == OriginRole.Media), f => Assert.Equal(Same, f.State));
    }

    [Fact]
    public void D06_AllOrNothing()
    {
        using Bench bench = new();
        var root = Copy(bench);
        var index = new AssetOrigin(root);
        var file = Path.Combine(root, "ked-sources.json");
        var original = File.ReadAllText(file);
        void Check(string text, OriginRecord record = OriginRecord.Invalid, OriginState state = Unknown)
        {
            File.WriteAllText(file, text);
            var result = index.Inspect(Night);
            Assert.Equal(record, result.Record);
            Assert.Equal(state, result.Selected.State);
            if (record == OriginRecord.Invalid) Assert.Null(result.Source);
            Assert.Equal(text, File.ReadAllText(file));
        }
        var doc = JsonNode.Parse(original)!;
        var credits = doc["credits"]!.AsArray();
        credits[0]!["source"] = null;
        Check(doc.ToJsonString(), OriginRecord.NoTerms, Same);
        Check(original.Replace("ked-sources/2", "ked-sources/9"));
        Check(original.Replace("\"title\":", "\"extra\":1,\"title\":"));
        Check(original.Replace("\"title\":", "\"title\":\"x\",\"title\":"));
        Check(original.Replace("168e6774", "zzzzzzzz"));
        Check(original.Replace("1e89bf03", "1e89bf04"));
        Check(original.Replace("assets/portraits/mina", "assets/portraits/.."));
        Check(original.Replace("\"size\": 72", "\"size\": -1"));
        Check(original.Replace("\"size\": 72", "\"size\": 1073741825"));
        Check(original.Replace("개인 시험만 허용", " "));
        Check(original.Replace("ked-sources/2", "ked-sources/1"));
        Check(original.Replace("\"credits\": [", "\"credits\": [null,"));
        Check(original.Replace("\"files\": [", "\"files\": [null,"));
        Check(original.Replace("\"source\":", "\"notSource\":"));
        Check("{");
        Check(original.PadRight(8 * 1024 * 1024 + 1));
        var duplicate = credits[0]!.DeepClone();
        credits.Add(duplicate);
        Check(doc.ToJsonString());
        duplicate["target"] = "assets/backgrounds/Night.png";
        Check(doc.ToJsonString());
        duplicate["target"] = Night + "/extra.png";
        Check(doc.ToJsonString());
        duplicate["target"] = "assets/backgrounds/other.png";
        duplicate["source"] = credits[1]!["source"]!.DeepClone();
        Check(doc.ToJsonString());
        duplicate["source"] = null;
        duplicate["target"] = "assets/popups/night.png";
        Check(doc.ToJsonString());

        var old = JsonNode.Parse(original)!;
        old["format"] = "ked-sources/1";
        foreach (var entry in old["credits"]!.AsArray())
        {
            entry!.AsObject().Remove("originId");
            entry.AsObject().Remove("baseline");
            entry["id"] = entry["id"]!.GetValue<string>().ToUpperInvariant();
        }
        Check(old.ToJsonString(), OriginRecord.Recorded);
        var legacy = index.Inspect(Night);
        Assert.StartsWith("168e67743499", legacy.OriginId);
        Assert.Equal(legacy.Id, legacy.OriginId);
        File.Delete(file);
        Assert.Equal(OriginRecord.Absent, index.Inspect(Night).Record);
        Assert.Equal(Unknown, index.Inspect(Night).Selected.State);
    }

    [Fact]
    public void StoryOnlyCountsIndexedChapters()
    {
        using Bench bench = new();
        var root = Copy(bench);
        const string toc = "story/project.vnproject.json", part = "story/chapters/1.vnstory.json";
        var path = FakeProject.AddFile(root, toc, """{"files":[{"path":"chapters/1.vnstory.json"}]}""");
        FakeProject.AddFile(root, part, "본문");
        FakeProject.AddFile(root, "story/chapters/other.vnstory.json", "");
        var files = new[] { part, toc }.Select(name =>
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, name));
            return new { path = name, size = bytes.Length, sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) };
        }).ToArray();
        var baseline = new { format = "ked-content/1", target = "story", files };
        var id = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(baseline)));
        var credit = new { target = "story", id, originId = id, source = (object?)null, baseline };
        FakeProject.AddFile(root, "ked-sources.json", JsonSerializer.Serialize(new { format = "ked-sources/2", credits = new[] { credit } }));
        var index = new AssetOrigin(root);
        Assert.Equal(2, index.Inspect(toc).Files.Count);
        Assert.Equal(Same, index.Inspect(part).Selected.State);
        File.WriteAllText(path, "{");
        Assert.Equal(Unknown, index.Inspect(part).Selected.State);
        File.WriteAllText(path, """{"files":[]}""");
        Assert.Equal(Missing, index.Inspect(part).Selected.State);
    }
}
