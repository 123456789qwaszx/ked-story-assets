namespace Sa.Core.Tests;

/// <summary>
/// 옷마다의 배율 · 서는 자리(N3 — docs/PLAN.md §8.10 · 런타임 docs/PLAN_player.md §7.9) — 인물 파일의 <c>outfits.&lt;옷&gt;.scale</c> · <c>offset</c>.
/// 읽는 규칙은 플레이어와 같다: 옷의 <c>scale</c>도 0보다 커야 하고(아니면 파일 전체가 깨진 것), 적지 않은 칸은 칸마다 인물의 값이다.
/// 쓰는 길은 <c>CharacterFile.Write</c> 하나다 — 모르는 칸을 지키고, 옷의 칸은 배율 · 서는 자리 · 이모지의 차례다. 값과 이름은 지어낸 것이다.
/// </summary>
public sealed class OutfitAnchorTests
{
    private static readonly IReadOnlyDictionary<string, Point2> NoEmoji = new Dictionary<string, Point2>();

    [Fact]
    public void 옷의_배율과_자리를_읽고_적지_않은_칸은_칸마다_인물의_값이다()
    {
        CharacterFileRead read = CharacterFile.Parse("""
            { "format": "ked-character/1", "scale": 0.5, "offset": [10, 220],
              "outfits": { "tall": { "scale": 0.4 }, "low": { "offset": [0, 90], "emoji": [0, 700] }, "sit": { "emoji": [20, 600] } } }
            """);

        Assert.Null(read.Problem);
        CharacterValues values = read.Values;

        Assert.Equal(new OutfitAnchor(0.4, null), values.OutfitAnchors["tall"]);
        Assert.Equal(new OutfitAnchor(null, new Point2(0, 90)), values.OutfitAnchors["low"]);
        Assert.False(values.OutfitAnchors.ContainsKey("sit")); // 이모지만 적은 옷은 배율 · 자리가 없다

        Assert.Equal(0.4, values.ScaleFor("tall"));
        Assert.Equal(new Point2(10, 220), values.OffsetFor("tall"));
        Assert.Equal(0.5, values.ScaleFor("low"));
        Assert.Equal(new Point2(0, 90), values.OffsetFor("low"));
        Assert.Equal(0.5, values.ScaleFor("a"));
        Assert.Equal(0.4, values.ScaleFor("TALL")); // 옷의 이름은 대소문자를 가리지 않는다
        Assert.Equal(new Point2(0, 700), values.OutfitEmoji["low"]);
    }

    [Theory]
    [InlineData("""{ "format": "ked-character/1", "outfits": { "b": { "scale": 0 } } }""", "outfits.b.scale")]
    [InlineData("""{ "format": "ked-character/1", "outfits": { "b": { "scale": "0.5" } } }""", "outfits.b.scale")]
    [InlineData("""{ "format": "ked-character/1", "outfits": { "b": { "offset": [0] } } }""", "\"b\"")]
    public void 옷의_칸이_틀리면_파일이_깨진_것이다(string text, string expected)
    {
        CharacterFileRead read = CharacterFile.Parse(text);

        Assert.Contains(expected, read.Problem);
        Assert.Equal(CharacterValues.Default, read.Values);
    }

    [Fact]
    public void 옷의_값을_배율_자리_이모지의_차례로_쓴다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        CharacterValues values = new(0.5, new Point2(0, 200), null, new Dictionary<string, Point2> { ["b"] = new Point2(0, 760) })
        {
            OutfitAnchors = new Dictionary<string, OutfitAnchor> { ["b"] = new(0.534125, new Point2(0, 251.5727)), ["c"] = new(0.6, null) },
        };

        Assert.Equal(CharacterWriteOutcome.Written, CharacterFile.Write(file, null, values).Outcome);
        Assert.Equal(
            "{\n  \"format\": \"ked-character/1\",\n  \"scale\": 0.5,\n  \"offset\": [0, 200],\n" +
            "  \"outfits\": {\n    \"b\": {\n      \"scale\": 0.534125,\n      \"offset\": [0, 251.5727],\n      \"emoji\": [0, 760]\n    },\n" +
            "    \"c\": {\n      \"scale\": 0.6\n    }\n  }\n}\n",
            File.ReadAllText(file));

        CharacterValues read = CharacterFile.Read(file).Values;
        Assert.Equal(new OutfitAnchor(0.534125, new Point2(0, 251.5727)), read.OutfitAnchors["b"]);
        Assert.Equal(new OutfitAnchor(0.6, null), read.OutfitAnchors["c"]);

        // 같은 값이면 쓰지 않는다.
        string text = File.ReadAllText(file);
        Assert.Equal(CharacterWriteOutcome.Same, CharacterFile.Write(file, text, read).Outcome);
    }

    [Fact]
    public void 옷의_값을_걷으면_그_칸만_걷고_모르는_칸과_이모지는_지킨다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = """
            {
              "format": "ked-character/1",
              "scale": 0.5,
              "offset": [0, 200],
              "outfits": { "b": { "memo": "긴 치마", "emoji": [0, 760], "scale": 0.4, "offset": [0, 180] }, "c": { "scale": 0.6 } }
            }
            """;
        File.WriteAllText(file, before);

        CharacterValues values = CharacterFile.Parse(before).Values with { };
        values = values with { OutfitAnchors = new Dictionary<string, OutfitAnchor>() };

        Assert.Equal(CharacterWriteOutcome.Written, CharacterFile.Write(file, before, values).Outcome);
        Assert.Equal(
            "{\n  \"format\": \"ked-character/1\",\n  \"scale\": 0.5,\n  \"offset\": [0, 200],\n" +
            "  \"outfits\": {\n    \"b\": {\n      \"memo\": \"긴 치마\",\n      \"emoji\": [0, 760]\n    }\n  }\n}\n",
            File.ReadAllText(file));
    }

    [Fact]
    public void 옷에_새_칸을_넣으면_모르는_칸_앞에_차례대로_선다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = """
            { "format": "ked-character/1", "scale": 0.5, "outfits": { "b": { "emoji": [0, 760], "memo": 1 } } }
            """;
        File.WriteAllText(file, before);

        CharacterValues values = CharacterFile.Parse(before).Values with
        {
            OutfitAnchors = new Dictionary<string, OutfitAnchor> { ["b"] = new(null, new Point2(0, 180)) },
        };

        CharacterFile.Write(file, before, values);

        Assert.Contains("\"b\": {\n      \"offset\": [0, 180],\n      \"emoji\": [0, 760],\n      \"memo\": 1\n    }", File.ReadAllText(file));
    }

    [Fact]
    public void 옷의_화면_높이에_맞추기는_그_옷의_첫_표정으로_셈한다()
    {
        Character mina = new("mina", "/x/mina",
            [
                new Outfit("a", [new Expression("01", "/x/mina/a/01.png", 1000, 1845)]),
                new Outfit("b", [new Expression("02", "/x/mina/b/02.png", 1000, 2022)]),
                new Outfit("c", []),
            ],
            new CharacterFileRead(false, CharacterValues.Default, null));

        ScreenFit fit = CharacterFit.ToScreenHeight(mina, "B")!;

        Assert.Equal(0.534125, fit.Scale);
        Assert.Equal(251.5727, fit.OffsetY);
        Assert.Equal("의상 b · 표정 02", fit.Basis);
        Assert.Equal(string.Empty, fit.Note);
        Assert.Null(CharacterFit.ToScreenHeight(mina, "c"));
        Assert.Null(CharacterFit.ToScreenHeight(mina, "z"));
    }

    [Fact]
    public void 옷_줄의_형편과_플레이어의_판을_적는다()
    {
        CharacterValues values = new(0.5, new Point2(0, 0), null, NoEmoji)
        {
            OutfitAnchors = new Dictionary<string, OutfitAnchor>
            {
                ["b"] = new(0.4, new Point2(0, 1)),
                ["c"] = new(0.4, null),
                ["d"] = new(null, new Point2(0, 1)),
            },
        };

        Assert.Equal("인물의 값을 따른다", CharacterSheet.OutfitState(values, "a"));
        Assert.Equal("옷의 배율 · 서는 자리", CharacterSheet.OutfitState(values, "b"));
        Assert.Equal("옷의 배율 · 서는 자리는 인물의 값", CharacterSheet.OutfitState(values, "c"));
        Assert.Equal("옷의 서는 자리 · 배율은 인물의 값", CharacterSheet.OutfitState(values, "d"));

        (string old, Severity? oldWeight) = CharacterSheet.OutfitNotice(new Version(0, 4, 0));
        Assert.Equal(Severity.Look, oldWeight);
        Assert.Contains("깔린 플레이어는 0.4.0이다", old);

        (string fresh, Severity? freshWeight) = CharacterSheet.OutfitNotice(new Version(0, 5, 0));
        Assert.Null(freshWeight);
        Assert.StartsWith("옷마다의 배율 · 서는 자리는 플레이어 0.5부터 읽는다", fresh);
        Assert.Null(CharacterSheet.OutfitNotice(null).Severity);
    }
}
