namespace Sa.Core.Tests;

/// <summary>
/// 인물 파일을 플레이어와 같은 규칙으로 읽는다(런타임 <c>ProjectCharacters</c>) — 플레이어가 받지 않는 파일을 받으면
/// 툴은 괜찮다 하는데 틀면 기본값으로 선다. 그래서 받지 않는 꼴도 하나씩 지킨다.
/// </summary>
public sealed class CharacterFileTests
{
    [Fact]
    public void 파일이_없으면_없다고_답하고_기본값이다()
    {
        using Bench bench = new();

        CharacterFileRead read = CharacterFile.Read(Path.Combine(bench.Work, "character.json"));

        Assert.False(read.Exists);
        Assert.Null(read.Problem);
        Assert.Equal(CharacterValues.Default, read.Values);
    }

    [Fact]
    public void 적힌_값을_읽는다()
    {
        CharacterFileRead read = CharacterFile.Parse("""
            {
              "format": "ked-character/1",
              "scale": 0.585366,
              "offset": [0, 223.9024],
              "emoji": [10, 800],
              "outfits": { "b": { "emoji": [0, 760] }, "c": {} },
              "모르는 칸": true
            }
            """);

        Assert.True(read.Exists);
        Assert.Null(read.Problem);
        Assert.Equal(0.585366, read.Values.Scale);
        Assert.Equal(new Point2(0, 223.9024), read.Values.Offset);
        Assert.Equal(new Point2(10, 800), read.Values.Emoji);
        Assert.Equal(new Point2(0, 760), Assert.Single(read.Values.OutfitEmoji).Value);
        Assert.Equal("b", read.Values.OutfitEmoji.Keys.Single());
    }

    [Fact]
    public void 적지_않은_칸은_기본값이다()
    {
        CharacterFileRead read = CharacterFile.Parse("""{ "format": "ked-character/1" }""");

        Assert.Null(read.Problem);
        Assert.Equal(1, read.Values.Scale);
        Assert.Equal(new Point2(0, 0), read.Values.Offset);
        Assert.Null(read.Values.Emoji);
        Assert.Empty(read.Values.OutfitEmoji);
    }

    [Theory]
    [InlineData("""{ 깨진 글""", "JSON")]
    [InlineData("""[1, 2]""", "JSON 객체")]
    [InlineData("""{ "scale": 0.5 }""", "format")]
    [InlineData("""{ "format": "ked-character/2", "scale": 0.5 }""", "format")]
    [InlineData("""{ "format": "ked-character/1", "scale": 0 }""", "scale")]
    [InlineData("""{ "format": "ked-character/1", "scale": "0.5" }""", "scale")]
    [InlineData("""{ "format": "ked-character/1", "offset": [0] }""", "offset")]
    [InlineData("""{ "format": "ked-character/1", "offset": { "x": 0, "y": 0 } }""", "offset")]
    [InlineData("""{ "format": "ked-character/1", "emoji": [0, "위"] }""", "emoji")]
    [InlineData("""{ "format": "ked-character/1", "outfits": [] }""", "outfits")]
    [InlineData("""{ "format": "ked-character/1", "outfits": { "b": { "emoji": 800 } } }""", "outfits")]
    public void 플레이어가_받지_않는_꼴은_까닭을_답하고_기본값이다(string text, string expected)
    {
        CharacterFileRead read = CharacterFile.Parse(text);

        Assert.True(read.Exists);
        Assert.Contains(expected, read.Problem);
        Assert.Equal(CharacterValues.Default, read.Values);
    }
}
