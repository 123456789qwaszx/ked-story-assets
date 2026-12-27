namespace Sa.Core.Tests;

/// <summary>
/// 재료를 훑는다 — 무엇을 그림으로 치는지는 플레이어와 같다(PNG만 · 대소문자를 가리지 않는다 · 초상은 인물/옷/표정 번호).
/// 인물과 그림의 이름은 지어낸 것이다.
/// </summary>
public sealed class AssetLibraryTests
{
    [Fact]
    public void 재료가_없는_프로젝트도_읽힌다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work, name: "빈 작품");

        AssetLibrary library = AssetLibrary.Read(project);

        Assert.Equal("빈 작품", library.Name);
        Assert.False(library.HasAssetsFolder);
        Assert.Empty(library.Characters);
        Assert.Equal(0, library.PictureCount);
        Assert.False(library.EmojiMotions.Exists);
        Assert.Empty(library.Strays);
        Assert.Empty(library.Problems);
    }

    [Fact]
    public void 인물은_이름_순_옷은_이름_순_표정은_번호_순이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "Sora", "b", "03");
        FakeProject.AddExpression(project, "Sora", "A", "10");
        FakeProject.AddExpression(project, "Sora", "A", "2");
        FakeProject.AddExpression(project, "mina", "a", "01", width: 200, height: 300);
        FakeProject.AddCharacterFile(project, "mina", """{"format":"ked-character/1","expressions":{"1":" 기본 ","02":"웃음","typo":"?"}}""");

        AssetLibrary library = AssetLibrary.Read(project);

        Assert.True(library.HasAssetsFolder);
        Assert.Equal(new[] { "mina", "sora" }, library.Characters.Select(character => character.Key).ToArray());

        Character sora = library.Characters[1];
        Assert.Equal(new[] { "a", "b" }, sora.Outfits.Select(outfit => outfit.Key).ToArray());
        Assert.Equal(new[] { "02", "10" }, sora.Outfits[0].Expressions.Select(expression => expression.Code).ToArray());
        Assert.Equal(3, sora.ExpressionCount);
        Assert.Empty(sora.ExpressionNames);

        Character mina = library.Characters[0];
        Expression expression = Assert.Single(Assert.Single(mina.Outfits).Expressions);
        Assert.Equal((200, 300), (expression.Width, expression.Height));
        Assert.Equal("기본", mina.ExpressionNames["01"]);
        Assert.Equal("웃음", mina.ExpressionNames["02"]);
        Assert.Equal(2, mina.ExpressionNames.Count);
        Assert.Empty(library.Strays);
    }

    [Fact]
    public void 그림의_이름은_종류의_폴더_아래_경로이고_소문자다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "Harbor_Day", width: 1920, height: 1080);
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "town/Night");
        FakeProject.AddPicture(project, AssetProject.CutInPanelsFolder, "panel_wave");
        FakeProject.AddPicture(project, AssetProject.PopupsFolder, "letter");
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "spark");

        AssetLibrary library = AssetLibrary.Read(project);

        Assert.Equal(new[] { "harbor_day", "town/night" }, library.Backgrounds.Select(picture => picture.Key).ToArray());
        Assert.Equal((1920, 1080), (library.Backgrounds[0].Width, library.Backgrounds[0].Height));
        Assert.Equal("panel_wave", Assert.Single(library.CutInPanels).Key);
        Assert.Equal("letter", Assert.Single(library.Popups).Key);
        Assert.Equal("spark", Assert.Single(library.Emojis).Key);
        Assert.Equal(5, library.PictureCount);
    }

    [Fact]
    public void 플레이어가_읽지_않는_파일을_종류와_함께_적는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        string jpg = FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg", "jpg인 척");
        string broken = FakeProject.AddFile(project, "assets/backgrounds/broken.png", "PNG가 아닌 글");
        string loose = FakeProject.AddFile(project, "assets/portraits/mina/loose.png");
        string deep = FakeProject.AddFile(project, "assets/portraits/mina/a/extra/02.png");
        string rootless = FakeProject.AddFile(project, "assets/portraits/nobody.png");
        string named = FakeProject.AddFile(project, "assets/portraits/mina/a/smile.png");
        string three = FakeProject.AddFile(project, "assets/portraits/mina/a/123.png");
        FakeProject.AddFile(project, "assets/backgrounds/메모.txt", "그림이 아닌 파일은 조용히 넘어간다");

        AssetLibrary library = AssetLibrary.Read(project);

        Assert.Empty(library.Backgrounds);
        Assert.Equal(1, Assert.Single(library.Characters).ExpressionCount);
        Assert.Equal(7, library.Strays.Count);
        Assert.Equal(StrayKind.NotPng, KindOf(library, jpg));
        Assert.Equal(StrayKind.BrokenPng, KindOf(library, broken));
        Assert.Equal(StrayKind.OutsidePortraitLayout, KindOf(library, loose));
        Assert.Equal(StrayKind.OutsidePortraitLayout, KindOf(library, deep));
        Assert.Equal(StrayKind.OutsidePortraitLayout, KindOf(library, rootless));
        Assert.Equal(StrayKind.BadExpressionName, KindOf(library, named));
        Assert.Equal(StrayKind.BadExpressionName, KindOf(library, three));
    }

    [Fact]
    public void 이모지의_움직임이_부르는_그림의_이름을_읽는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddEmojiMotions(project, "Spark", "drop", "spark");

        EmojiMotions motions = AssetLibrary.Read(project).EmojiMotions;

        Assert.True(motions.Exists);
        Assert.Null(motions.Problem);
        Assert.Equal(new[] { "drop", "spark" }, motions.SpriteKeys.ToArray());
    }

    [Fact]
    public void 클립이_바꿔_끼우는_그림도_쓰는_그림이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddSwappingEmojiMotions(project, "blink_1", "blink_2", "Blink_3", "blink_2");

        EmojiMotions motions = AssetLibrary.Read(project).EmojiMotions;

        Assert.Equal(new[] { "blink_1", "blink_2", "blink_3" }, motions.SpriteKeys.ToArray());
    }

    [Fact]
    public void 이모지의_움직임_파일이_깨졌으면_까닭을_적는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddFile(project, "game/emojis.json", "{ 깨진 글");

        EmojiMotions motions = AssetLibrary.Read(project).EmojiMotions;

        Assert.True(motions.Exists);
        Assert.NotNull(motions.Problem);
        Assert.Empty(motions.SpriteKeys);
    }

    [Theory]
    [InlineData("2", "02")]
    [InlineData("02", "02")]
    [InlineData(" 7 ", "")]
    [InlineData("123", "")]
    [InlineData("a1", "")]
    [InlineData("", "")]
    public void 표정_번호는_두_자리로_맞춘다(string name, string expected)
        => Assert.Equal(expected, AssetLibrary.NormalizeExpressionCode(name));

    [Fact]
    public void 표식은_파일이_바뀌면_달라진다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        string before = AssetLibrary.StampOf(project);

        Assert.Equal(before, AssetLibrary.StampOf(project));

        FakeProject.AddExpression(project, "mina", "a", "02");
        string added = AssetLibrary.StampOf(project);
        Assert.NotEqual(before, added);

        FakeProject.AddEmojiMotions(project, "spark");
        Assert.NotEqual(added, AssetLibrary.StampOf(project));
    }

    [Fact]
    public void 소리는_assets_audio의_WAV이고_키는_audio로_시작한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddSound(project, "Harbor_Theme", FakeWav.Make(bits: 16, channels: 2, sampleRate: 44100, frames: 88200));
        FakeProject.AddSound(project, "voice/mina_001");
        FakeProject.AddFile(project, "assets/audio/notes.txt", "소리가 아닌 메모");

        // assets/audio/ 밖의 WAV는 플레이어가 훑지 않는다.
        FakeProject.AddBytes(project, "assets/harbor_bell.wav", FakeWav.Make());

        AssetLibrary library = AssetLibrary.Read(project);

        Assert.Equal(new[] { "harbor_theme", "voice/mina_001" }, library.Sounds.Select(sound => sound.Key).ToArray());
        Assert.Equal(2.0, library.Sounds[0].Info.Seconds, 3);
        Assert.Equal(2, library.Sounds[0].Info.Channels);
        Assert.Empty(library.Strays);
    }

    [Fact]
    public void 플레이어가_읽지_못하는_소리는_읽지_않는_파일로_적는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string mp3 = FakeProject.AddSound(project, "rain", [0x49, 0x44, 0x33], extension: ".mp3");
        string adpcm = FakeProject.AddSound(project, "wind", FakeWav.Make(format: 2, bits: 4));
        string broken = FakeProject.AddSound(project, "door", "WAV인 척하는 글"u8.ToArray());

        AssetLibrary library = AssetLibrary.Read(project);

        Assert.Empty(library.Sounds);
        Assert.Equal(StrayKind.NotWav, KindOf(library, mp3));
        Assert.Equal(StrayKind.UnreadableWav, KindOf(library, adpcm));
        Assert.Equal(StrayKind.UnreadableWav, KindOf(library, broken));
        Assert.StartsWith("받지 않는 형식이다", Assert.Single(library.Strays, stray => stray.File == adpcm).Reason);
    }

    private static StrayKind KindOf(AssetLibrary library, string file)
        => Assert.Single(library.Strays, stray => stray.File == file).Kind;
}
