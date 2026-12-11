namespace Sa.Core.Tests;

/// <summary>
/// 재료 빼기(N2) — 무엇이 휴지통으로 가는가 · 대본이 어디서 그것을 부르는가(옷 · 인물은 그 아래까지). 지우지 않는다 — 언제나 휴지통이다.
/// 대본이 부르는 곳은 <c>st assets</c>의 꼴을 본뜬 지어낸 목록이다.
/// </summary>
public sealed class AssetRemovalTests
{
    private static ScriptUse Use(string catalog, string name, string line, string command, string? character = null, string? pose = null)
        => new(catalog, name, "moon", "game/story/moon/a.yarn", line, command, character, pose);

    private static readonly ScriptMatch Match = ScriptMatch.Of(
    [
        Use("background", "Dune_Day", "l1", "bg_spawn"),
        Use("background", "dune_dusk", "l2", "bg_spawn"),
        Use("cutin_panel", "dune_day", "l3", "cutin_open"),
        Use("sfx", "audio/Step", "l4", "sfx"),
        Use("character", "Maru", "l5", "cast"),
        Use("pose", "B", "l5", "cast", "maru"),
        Use("face", "3", "l5", "cast", "maru", "b"),
        Use("face", "03", "l6", "face", "maru", "a"),
        Use("face", "03", "l7", "face", "maru"),
        Use("face", "03", "l8", "face", "dain", "b"),
        Use("emoji", "sweat", "l9", "emoji"),
        Use("emoji", "Sweat", "l10", "emoji"),
    ], []);

    private static AssetLibrary Library(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddPicture(project, "backgrounds", "dune_day");
        FakeProject.AddPicture(project, "emojis", "sweat_1", 64, 64);
        FakeProject.AddSound(project, "step");
        FakeProject.AddExpression(project, "maru", "a", "03");
        FakeProject.AddExpression(project, "maru", "b", "03");
        FakeProject.AddExpression(project, "maru", "b", "04");
        FakeProject.AddFile(project, "game/emojis.json", """
            { "schema": "emojis/2", "emojis": [
              { "name": "sweat", "rigs": [ { "name": "a", "sprite": "Sweat_1" } ] },
              { "name": "drop", "rigs": [ { "name": "a", "sprite": "drop" } ],
                "clips": [ { "name": "m", "tracks": [ { "rig": "a", "channel": "sprite", "keys": [ { "f": 1, "s": "sweat_1" } ] } ] } ] }
            ] }
            """);
        return AssetLibrary.Read(project);
    }

    private static IReadOnlyList<string?> Lines(RemovalTarget target) => AssetRemoval.UsesOf(target, Match).Select(use => use.Line).ToList();

    [Fact]
    public void 그림과_소리는_그_종류에서_대소문자를_가리지_않고_센다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);

        RemovalTarget day = AssetRemoval.ForPicture(library, "배경", UseKind.Background, library.Backgrounds[0]);
        Assert.Equal("배경 dune_day", day.Title);
        Assert.Equal(library.Backgrounds[0].File, day.Path);
        Assert.Equal(["l1"], Lines(day));   // 컷인 판의 같은 이름은 다른 그림이다

        Assert.Equal(["l4"], Lines(AssetRemoval.ForSound(library.Sounds[0])));
    }

    [Fact]
    public void 이모지_그림은_그_그림을_쓰는_이모지의_이름을_대본이_부르는_곳이다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);

        RemovalTarget sweat = AssetRemoval.ForPicture(library, "이모지", null, library.Emojis[0]);

        // 리그의 기본 그림(sweat) · 바꿔 끼우는 그림(drop) 모두. 이모지의 이름은 대소문자를 가린다 — Sweat는 다른 이모지다.
        Assert.Equal(["drop", "sweat"], sweat.EmojiNames);
        Assert.Equal(["l9"], Lines(sweat));
    }

    [Fact]
    public void 표정은_그_인물_옷의_번호이고_옷을_모르면_a다()
    {
        using Bench bench = new();
        Character maru = Library(bench.Work).Characters[0];

        RemovalTarget a03 = AssetRemoval.ForExpression(maru, maru.Outfits[0], maru.Outfits[0].Expressions[0]);
        Assert.Equal("표정 maru/a/03", a03.Title);
        Assert.Equal(["l6", "l7"], Lines(a03));

        RemovalTarget b03 = AssetRemoval.ForExpression(maru, maru.Outfits[1], maru.Outfits[1].Expressions[0]);
        Assert.Equal(["l5"], Lines(b03));   // 번호 "3"도 03이다
    }

    [Fact]
    public void 옷과_인물은_그_아래를_부르는_곳까지_센다()
    {
        using Bench bench = new();
        Character maru = Library(bench.Work).Characters[0];

        RemovalTarget outfit = AssetRemoval.ForOutfit(maru, maru.Outfits[1]);
        Assert.Equal("옷 maru/b — 표정 2개", outfit.Title);
        Assert.Equal(Path.Combine(maru.Folder, "b"), outfit.Path);
        Assert.Equal(["l5", "l5"], Lines(outfit));   // 포즈 b와 그 옷의 표정

        RemovalTarget person = AssetRemoval.ForCharacter(maru);
        Assert.Equal("인물 maru — 옷 2 · 표정 3", person.Title);
        Assert.Equal(maru.Folder, person.Path);
        Assert.Equal(["l5", "l5", "l5", "l6", "l7"], Lines(person));   // dain의 표정은 아니다
    }

    [Fact]
    public void 맞대지_못했으면_부르는지_모른다고_말한다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);
        RemovalTarget day = AssetRemoval.ForPicture(library, "배경", UseKind.Background, library.Backgrounds[0]);
        ScriptMatch failed = ScriptMatch.Failed("st의 자리가 없다");

        Assert.Empty(AssetRemoval.UsesOf(day, failed));
        Assert.Equal("대본이 부르는지 모른다 — st의 자리가 없다", AssetRemoval.Describe([], failed));
        Assert.Equal("대본이 아직 부른다 — 1곳", AssetRemoval.Describe(AssetRemoval.UsesOf(day, Match), Match));
        Assert.Equal("대본이 부르지 않는다", AssetRemoval.Describe([], Match));
        Assert.Equal("moon · game/story/moon/a.yarn · 줄 l1 (bg_spawn)", AssetRemoval.Where(AssetRemoval.UsesOf(day, Match)[0]));
    }

    [Fact]
    public void 빼기는_휴지통이고_보내지_못하면_그대로_둔다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);
        Character maru = library.Characters[0];
        FakeBin bin = new(bench.Work);

        Assert.Null(AssetRemoval.Remove(AssetRemoval.ForOutfit(maru, maru.Outfits[1]), bin.AsOutside()));
        Assert.Equal(["a"], AssetLibrary.Read(library.Project).Characters[0].Outfits.Select(o => o.Key));

        bin.Problem = "휴지통이 막혔다";
        Assert.Equal("휴지통이 막혔다", AssetRemoval.Remove(AssetRemoval.ForSound(library.Sounds[0]), bin.AsOutside()));
        Assert.Single(AssetLibrary.Read(library.Project).Sounds);
    }
}
