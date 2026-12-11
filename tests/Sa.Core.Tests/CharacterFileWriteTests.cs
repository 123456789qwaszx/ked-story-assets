namespace Sa.Core.Tests;

/// <summary>
/// 인물 파일 쓰기(docs/PLAN.md §9.2) — 한 번에 바꿔 쓰기 · 모르는 칸 지키기 · 같으면 쓰지 않기 · 바깥에서 바뀌었으면 쓰지 않기 · 깨진 파일은 쓰지 않기.
/// 꼴은 견본과 같다(들여쓰기 두 칸 · 자리는 한 줄 배열). 값과 이름은 지어낸 것이다.
/// </summary>
public sealed class CharacterFileWriteTests
{
    private static readonly IReadOnlyDictionary<string, Point2> NoOutfits = new Dictionary<string, Point2>();

    [Fact]
    public void 없던_파일을_견본의_꼴로_만든다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");

        CharacterWrite write = CharacterFile.Write(file, expected: null, new CharacterValues(0.5, new Point2(0, 120), null, NoOutfits));

        Assert.Equal(CharacterWriteOutcome.Written, write.Outcome);
        string text = File.ReadAllText(file);
        Assert.Equal("{\n  \"format\": \"ked-character/1\",\n  \"scale\": 0.5,\n  \"offset\": [0, 120]\n}\n", text);
        Assert.Equal(text, write.Text);

        CharacterFileRead read = CharacterFile.Read(file);
        Assert.Null(read.Problem);
        Assert.Equal(0.5, read.Values.Scale);
        Assert.Equal(new Point2(0, 120), read.Values.Offset);
        Assert.Equal(text, read.Text);
    }

    [Fact]
    public void 이모지와_옷마다의_이모지를_쓴다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        Dictionary<string, Point2> outfits = new() { ["b"] = new Point2(0, 760) };

        CharacterFile.Write(file, null, new CharacterValues(1, new Point2(0, 0), new Point2(10, 800), outfits));

        Assert.Equal(
            "{\n  \"format\": \"ked-character/1\",\n  \"scale\": 1,\n  \"offset\": [0, 0],\n  \"emoji\": [10, 800],\n" +
            "  \"outfits\": {\n    \"b\": {\n      \"emoji\": [0, 760]\n    }\n  }\n}\n",
            File.ReadAllText(file));

        CharacterValues values = CharacterFile.Read(file).Values;
        Assert.Equal(new Point2(10, 800), values.Emoji);
        Assert.Equal(new Point2(0, 760), values.OutfitEmoji["b"]);
    }

    [Fact]
    public void 모르는_칸을_지키고_있던_칸의_자리도_그대로다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = """
            {
              "note": "손으로 적은 메모 — 웃는 얼굴",
              "scale": 0.5,
              "format": "ked-character/1",
              "outfits": { "b": { "memo": 1, "emoji": [0, 700] } },
              "future": { "list": [1, 2.50, "셋"] }
            }
            """;
        File.WriteAllText(file, before);

        CharacterWrite write = CharacterFile.Write(file, before, new CharacterValues(0.75, new Point2(0, 0), null, new Dictionary<string, Point2> { ["b"] = new Point2(0, 700) }));

        Assert.Equal(CharacterWriteOutcome.Written, write.Outcome);
        Assert.Equal(
            "{\n  \"note\": \"손으로 적은 메모 — 웃는 얼굴\",\n  \"scale\": 0.75,\n  \"format\": \"ked-character/1\",\n" +
            "  \"outfits\": {\n    \"b\": {\n      \"memo\": 1,\n      \"emoji\": [0, 700]\n    }\n  },\n" +
            "  \"future\": {\n    \"list\": [1, 2.50, \"셋\"]\n  },\n  \"offset\": [0, 0]\n}\n",
            File.ReadAllText(file));
    }

    [Fact]
    public void 이모지를_걷으면_칸도_걷고_다른_칸이_남은_옷은_지킨다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = """
            {
              "format": "ked-character/1",
              "emoji": [0, 800],
              "outfits": { "b": { "emoji": [0, 760] }, "c": { "emoji": [0, 700], "memo": "남긴다" } }
            }
            """;
        File.WriteAllText(file, before);

        CharacterFile.Write(file, before, new CharacterValues(1, new Point2(0, 0), null, NoOutfits));

        string after = File.ReadAllText(file);
        Assert.DoesNotContain("\"emoji\"", after);
        Assert.DoesNotContain("\"b\"", after);
        Assert.Contains("\"c\": {\n      \"memo\": \"남긴다\"\n    }", after);
    }

    [Fact]
    public void 같은_값이면_쓰지_않는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = "{ \"format\": \"ked-character/1\", \"scale\": 0.5,\n  \"offset\": [0, 120] }";
        File.WriteAllText(file, before);
        DateTime written = File.GetLastWriteTimeUtc(file);

        // 파일에 적힐 자리수 밖의 차이는 같은 값이다.
        CharacterWrite write = CharacterFile.Write(file, before, new CharacterValues(0.5000001, new Point2(0, 120.00001), null, NoOutfits));

        Assert.Equal(CharacterWriteOutcome.Same, write.Outcome);
        Assert.Equal(before, File.ReadAllText(file));
        Assert.Equal(written, File.GetLastWriteTimeUtc(file));
        Assert.Equal(before, write.Text);
    }

    [Fact]
    public void 읽은_뒤_바깥에서_바뀌었으면_쓰지_않는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        CharacterValues values = new(0.5, new Point2(0, 0), null, NoOutfits);

        // 읽을 때는 없었는데 그 사이에 생겼다.
        File.WriteAllText(file, "{ \"format\": \"ked-character/1\", \"scale\": 0.9 }");
        CharacterWrite appeared = CharacterFile.Write(file, expected: null, values);
        Assert.Equal(CharacterWriteOutcome.ChangedOutside, appeared.Outcome);
        Assert.Equal("{ \"format\": \"ked-character/1\", \"scale\": 0.9 }", File.ReadAllText(file));

        // 읽은 글과 다르다.
        CharacterWrite changed = CharacterFile.Write(file, "{ \"format\": \"ked-character/1\", \"scale\": 0.8 }", values);
        Assert.Equal(CharacterWriteOutcome.ChangedOutside, changed.Outcome);
        Assert.Equal("{ \"format\": \"ked-character/1\", \"scale\": 0.9 }", changed.Text);

        // 그 사이에 지워졌다.
        File.Delete(file);
        CharacterWrite deleted = CharacterFile.Write(file, "{ \"format\": \"ked-character/1\", \"scale\": 0.9 }", values);
        Assert.Equal(CharacterWriteOutcome.ChangedOutside, deleted.Outcome);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void 깨진_파일은_쓰지_않는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string broken = "{ \"format\": \"ked-character/1\", \"scale\": 0.5, ";
        File.WriteAllText(file, broken);

        CharacterWrite write = CharacterFile.Write(file, broken, new CharacterValues(0.7, new Point2(0, 0), null, NoOutfits));

        Assert.Equal(CharacterWriteOutcome.Broken, write.Outcome);
        Assert.NotNull(write.Problem);
        Assert.Equal(broken, File.ReadAllText(file));
        Assert.StartsWith("인물 파일.json이 깨져 있어 쓰지 않는다", write.Describe("인물 파일.json"));
    }

    [Fact]
    public void 한_번에_바꿔_쓰고_임시_파일을_남기지_않는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");

        CharacterWrite first = CharacterFile.Write(file, null, new CharacterValues(0.5, new Point2(0, 0), null, NoOutfits));
        CharacterFile.Write(file, first.Text, new CharacterValues(0.6, new Point2(0, 0), null, NoOutfits));

        Assert.Equal(new[] { "character.json" }, Directory.GetFiles(bench.Work).Select(Path.GetFileName).ToArray());
        Assert.Equal(0.6, CharacterFile.Read(file).Values.Scale);
    }

    [Fact]
    public void 배율은_여섯_자리_자리는_넷째_자리까지_적고_음의_0은_0이다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");

        CharacterFile.Write(file, null, new CharacterValues(1080.0 / 1845, new Point2(-0.00001, 223.902439), null, NoOutfits));

        Assert.Equal("{\n  \"format\": \"ked-character/1\",\n  \"scale\": 0.585366,\n  \"offset\": [0, 223.9024]\n}\n", File.ReadAllText(file));
    }

    [Fact]
    public void 인물_폴더가_없으면_못_썼다고_답한다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "없는 인물", "character.json");

        CharacterWrite write = CharacterFile.Write(file, null, new CharacterValues(0.5, new Point2(0, 0), null, NoOutfits));

        Assert.Equal(CharacterWriteOutcome.Failed, write.Outcome);
        Assert.StartsWith("x에 쓰지 못했다 — ", write.Describe("x"));
    }
}
