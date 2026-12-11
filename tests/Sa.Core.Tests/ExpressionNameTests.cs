namespace Sa.Core.Tests;

/// <summary>
/// 표정의 이름(docs/PLAN.md §7 A10) — 인물 파일의 칸 <c>"expressions"</c>. 툴만 쓰는 칸이라 꼴이 틀려도 파일은 깨진 것이 아니다(플레이어는 넘어간다).
/// </summary>
public sealed class ExpressionNameTests
{
    private static readonly IReadOnlyDictionary<string, Point2> NoOutfits = new Dictionary<string, Point2>();

    [Fact]
    public void 이름을_번호_순으로_쓰고_한글은_그대로다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        CharacterValues values = new(1, new Point2(0, 0), null, NoOutfits)
        {
            ExpressionNames = new Dictionary<string, string> { ["05"] = " 화남 ", ["1"] = "웃음", ["02"] = "  " },
        };

        CharacterFile.Write(file, null, values);

        Assert.Equal(
            "{\n  \"format\": \"ked-character/1\",\n  \"scale\": 1,\n  \"offset\": [0, 0],\n  \"expressions\": {\n    \"01\": \"웃음\",\n    \"05\": \"화남\"\n  }\n}\n",
            File.ReadAllText(file));
        Assert.Equal(new Dictionary<string, string> { ["01"] = "웃음", ["05"] = "화남" }, CharacterFile.Read(file).Values.ExpressionNames);
    }

    [Fact]
    public void 이름을_모두_지우면_칸을_걷는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = "{ \"format\": \"ked-character/1\", \"expressions\": { \"01\": \"웃음\" } }";
        File.WriteAllText(file, before);

        CharacterFile.Write(file, before, new CharacterValues(1, new Point2(0, 0), null, NoOutfits));

        Assert.DoesNotContain("expressions", File.ReadAllText(file));
    }

    [Fact]
    public void 이름만_바뀌어도_쓰고_같으면_쓰지_않는다()
    {
        using Bench bench = new();
        string file = Path.Combine(bench.Work, "character.json");
        string before = "{ \"format\": \"ked-character/1\", \"expressions\": { \"01\": \"웃음\" } }";
        File.WriteAllText(file, before);
        CharacterValues same = new(1, new Point2(0, 0), null, NoOutfits) { ExpressionNames = new Dictionary<string, string> { ["1"] = "웃음 " } };
        CharacterValues renamed = same with { ExpressionNames = new Dictionary<string, string> { ["01"] = "미소" } };

        Assert.Equal(CharacterWriteOutcome.Same, CharacterFile.Write(file, before, same).Outcome);
        Assert.Equal(CharacterWriteOutcome.Written, CharacterFile.Write(file, before, renamed).Outcome);
        Assert.Equal("미소", CharacterFile.Read(file).Values.ExpressionNames["01"]);
    }

    [Fact]
    public void 꼴이_틀린_이름은_넘어가고_파일은_깨진_것이_아니다()
    {
        CharacterFileRead list = CharacterFile.Parse("{ \"format\": \"ked-character/1\", \"scale\": 0.5, \"expressions\": [\"웃음\"] }");
        CharacterFileRead mixed = CharacterFile.Parse("{ \"format\": \"ked-character/1\", \"expressions\": { \"01\": \"웃음\", \"abc\": \"x\", \"02\": 3, \"3\": \"놀람\" } }");

        Assert.Null(list.Problem);
        Assert.Equal(0.5, list.Values.Scale);
        Assert.Empty(list.Values.ExpressionNames);
        Assert.Null(mixed.Problem);
        Assert.Equal(new Dictionary<string, string> { ["01"] = "웃음", ["03"] = "놀람" }, mixed.Values.ExpressionNames);
    }
}
