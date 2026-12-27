using System.Text.Json;
using Ked.AssetKeys;

namespace Sa.Core.Tests;

public sealed class R03Tests
{
    private sealed class FixturesFactAttribute : FactAttribute
    {
        public FixturesFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("KED_R03_FIXTURES") == null) Skip = "KED_R03_FIXTURES 필요";
        }
    }

    [FixturesFact]
    public void CommonKeysAndCollisions()
    {
        using Bench bench = new();
        string root = FakeProject.Make(bench.Work);
        var folder = Environment.GetEnvironmentVariable("KED_R03_FIXTURES")!;
        var rows = JsonSerializer.Deserialize<Dictionary<string, string[][]>>(File.ReadAllText(Path.Combine(folder, "keys.json")))!;
        foreach (var row in rows["valid"])
            FakeProject.AddBytes(root, row[1], row[0] == "Audio" ? FakeWav.Make() : FakePng.Make(16, 24));
        var library = AssetLibrary.Read(root);
        Assert.Empty(library.Problems);
        foreach (var row in rows["valid"])
            Assert.Equal(row[1], library.Index.Resolve(AssetKey.Parse(Enum.Parse<AssetKind>(row[0]), row[2])));
        foreach (var row in rows["invalid"])
            Assert.Throws<FormatException>(() => AssetKey.Parse(Enum.Parse<AssetKind>(row[0]), row[1]));
        foreach (var row in rows["collision"])
        {
            var kind = Enum.Parse<AssetKind>(row[0]);
            var error = Assert.Throws<FormatException>(() => new AssetIndex([(kind, row[1]), (kind, row[2])]));
            Assert.Contains(row[1], error.Message);
            Assert.Contains(row[2], error.Message);
        }
        var usage = File.ReadAllText(Path.Combine(folder, "usage.json"));
        Assert.False(StAssetsOutput.Read(0, usage, "", root).Matched);
        FakeProject.AddExpression(root, "Mina", "a", "01");
        var collision = AssetLibrary.Read(root);
        Assert.Contains(collision.Problems, p => p.Contains("/1.png") && p.Contains("/01.png"));
        Assert.Null(collision.Index.Resolve(AssetKey.Parse(AssetKind.Portrait, "mina/a/1")));
    }

    [Fact]
    public void NestedSoundKeepsItsPhysicalSpellingAndKeyAcrossReplacement()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        var outside = new FakeBin(bench.Work).AsOutside();
        var original = FakeProject.AddSound(project, "Se/Bell", extension: ".WAV");
        var source = FakeProject.AddBytes(bench.Work, "source.wav", FakeWav.Make(frames: 800));
        var target = IntakeTarget.Sounds(AssetLibrary.Read(project));
        var plan = AssetIntake.Plan(target, [source]);
        Assert.Equal(IntakeState.Blocked, plan.WithName(0, "audio/se/bell").Items[0].State);
        var replace = plan.WithName(0, "SE/bELL").WithReplace(0, true);
        Assert.Equal(original, Assert.Single(AssetIntake.Apply(replace, outside).Placed).Destination);
        Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(original));
        var added = AssetIntake.Plan(target, [source]).WithName(0, "Se/Night/BELL");
        Assert.Single(AssetIntake.Apply(added, outside).Placed);
        var sounds = AssetLibrary.Read(project).Sounds;
        Assert.Equal(["se/bell", "se/night/bell"], sounds.Select(s => s.Key));
        Assert.Equal(original, sounds[0].File);
        Assert.Equal("assets/audio/se/night/bell.wav", AssetProject.Relative(project, sounds[1].File).ToLowerInvariant());
        Assert.Equal(IntakeState.Blocked, AssetIntake.Plan(target, [source]).WithName(0, "../escape").Items[0].State);
    }

    [Fact]
    public void TemplateAndDefinitionsMustBeComplete()
    {
        using Bench bench = new();
        string root = FakeProject.Make(bench.Work);
        FakeProject.AddFile(root, "game/script/index.json", """{"chapters":["ch.progression.json"]}""");
        FakeProject.AddFile(root, "game/script/ch.progression.json", "{}");
        FakeProject.AddFile(root, "game/script/scene.yarn", "test");
        var snapshot = UsageSnapshot.Read(root);
        var template = """{"format":"ked-template-assets/1","templateId":"ked-template-classic","assets":[{"kind":"Background","key":"harbor"}]}""";
        void SetTemplate(string text) => FakeProject.AddFile(root, "game/template-assets.json", text);
        ScriptMatch Read(params ScriptUse[] uses) => ProjectUsage.Complete(root, snapshot, [.. uses], []);
        Assert.Null(AssetUsage.Of(Read()));
        SetTemplate(template);
        Assert.Null(AssetUsage.Of(Read()));
        FakeProject.AddPicture(root, "backgrounds", "harbor");
        FakeProject.AddBytes(root, "game/ui/images/harbor.png", FakePng.Make(3, 4));
        Assert.Single(AssetUsage.Of(Read())!.UsesOf(UseKind.Background, "harbor"));
        SetTemplate(template.Replace("classic", "cycle"));
        Assert.Null(AssetUsage.Of(Read()));
        SetTemplate(template.Replace("]}", """,{"kind":"Background","key":"harbor"}]}"""));
        Assert.Null(AssetUsage.Of(Read()));
        SetTemplate("""{"format":"ked-template-assets/1","templateId":"ked-template-classic","assets":[]}""");
        Assert.Empty(Read().Problems);
        FakeProject.AddSwappingEmojiMotions(root, "red/heart", "한글/heart");
        FakeProject.AddPicture(root, "emojis", "red/heart");
        Assert.Null(AssetUsage.Of(Read()));
        FakeProject.AddPicture(root, "emojis", "한글/Heart");
        var match = Read(new ScriptUse("emoji", "swap", "scene", "game/script/scene.yarn", "ln", "emoji"));
        var library = AssetLibrary.Read(root);
        foreach (var image in library.Emojis)
        {
            Assert.Single(AssetUsage.Of(match)!.UsesOf(UseKind.EmojiImage, image.Key));
            Assert.Equal(2, AssetReferences.UsesOf(AssetReferences.ForPicture(library, null, image), match).Count);
        }
        var motion = new ScriptUse("motion", "nod", "scene", "game/script/scene.yarn", "ln", "motion");
        Assert.Null(AssetUsage.Of(Read(motion)));
        FakeProject.AddFile(root, "game/script/scene.motions.json", """{"schema":"motions/2","motions":[{"name":"nod"}]}""");
        Assert.NotNull(AssetUsage.Of(Read(motion)));
        FakeProject.AddSwappingEmojiMotions(root, "red/heart", "../escape");
        Assert.Null(AssetUsage.Of(Read()));
    }
}
