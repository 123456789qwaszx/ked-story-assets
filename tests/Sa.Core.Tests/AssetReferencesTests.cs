namespace Sa.Core.Tests;

/// <summary>
/// 대본이 부르는 곳은 <c>st assets</c>의 꼴을 본뜬 지어낸 목록이다.
/// </summary>
public sealed class AssetReferencesTests
{
    private static ScriptUse Use(string catalog, string name, string line, string command, string? character = null, string? pose = null)
        => new(catalog, name, "moon", "game/script/a.yarn", line, command, character, pose);

    private static readonly ScriptMatch Match = ScriptMatch.Of(
    [
        Use("background", "Dune_Day", "l1", "bg_spawn"),
        Use("background", "dune_dusk", "l2", "bg_spawn"),
        Use("cutin_panel", "dune_day", "l3", "cutin_open"),
        Use("sfx", "Step", "l4", "sfx"),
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

    private static IReadOnlyList<string?> Lines(AssetTarget target) => AssetReferences.UsesOf(target, Match).Select(use => use.Line).ToList();

    [Fact]
    public void 그림과_소리는_그_종류에서_대소문자를_가리지_않고_센다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);

        AssetTarget day = AssetReferences.ForPicture(library, UseKind.Background, library.Backgrounds[0]);
        Assert.Equal(library.Backgrounds[0].File, day.Path);
        Assert.Equal(["l1"], Lines(day));   // 컷인 판의 같은 이름은 다른 그림이다

        Assert.Equal(["l4"], Lines(AssetReferences.ForSound(library.Sounds[0])));
    }

    [Fact]
    public void 이모지_그림은_그_그림을_쓰는_이모지의_이름을_대본이_부르는_곳이다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);

        AssetTarget sweat = AssetReferences.ForPicture(library, null, library.Emojis[0]);

        // 리그의 기본 그림(sweat) · 바꿔 끼우는 그림(drop) 모두. 이모지의 이름은 대소문자를 가린다 — Sweat는 다른 이모지다.
        Assert.Equal(["drop", "sweat"], sweat.EmojiNames);
        Assert.Equal(["l9"], Lines(sweat));
    }

    [Fact]
    public void 표정은_그_인물_옷의_번호이고_옷을_모르면_a다()
    {
        using Bench bench = new();
        Character maru = Library(bench.Work).Characters[0];

        AssetTarget a03 = AssetReferences.ForExpression(maru, maru.Outfits[0], maru.Outfits[0].Expressions[0]);
        Assert.Equal(["l6", "l7"], Lines(a03));

        AssetTarget b03 = AssetReferences.ForExpression(maru, maru.Outfits[1], maru.Outfits[1].Expressions[0]);
        Assert.Equal(["l5"], Lines(b03));   // 번호 "3"도 03이다
    }

    [Fact]
    public void 맞대지_못했으면_부르는지_모른다고_말한다()
    {
        using Bench bench = new();
        AssetLibrary library = Library(bench.Work);
        AssetTarget day = AssetReferences.ForPicture(library, UseKind.Background, library.Backgrounds[0]);
        ScriptMatch failed = ScriptMatch.Failed("st의 자리가 없다");

        Assert.Empty(AssetReferences.UsesOf(day, failed));
        Assert.Equal("moon · game/script/a.yarn · 줄 l1 (bg_spawn)", AssetReferences.Where(AssetReferences.UsesOf(day, Match)[0]));
    }
}
