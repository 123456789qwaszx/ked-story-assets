namespace Sa.Core.Tests;

/// <summary>인물을 화면에 적을 글 — 화면은 이것을 그대로 그린다.</summary>
public sealed class CharacterSheetTests
{
    [Fact]
    public void 값을_맞춘_인물은_값과_파일의_자리를_적는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "b", "01");
        FakeProject.AddCharacterFile(project, "mina", """
            { "format": "ked-character/1", "scale": 0.585366, "offset": [0, 223.9024], "emoji": [0, 800], "outfits": { "b": { "emoji": [0, 760] } } }
            """);

        CharacterSheet sheet = SheetOf(project, "mina");

        Assert.Equal("옷 2 · 표정 2", sheet.Summary);
        Assert.Equal(new[] { "배율 0.585366", "서는 자리 (0, 223.9024)", "이모지의 자리 (0, 800)", "옷 b의 이모지 자리 (0, 760)" }, sheet.ValueLines.ToArray());
        Assert.Equal("assets/portraits/mina/character.json", sheet.FileLine);
        Assert.Null(sheet.FileSeverity);
    }

    [Fact]
    public void 인물_파일이_없으면_기본값과_살펴볼_것이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");

        CharacterSheet sheet = SheetOf(project, "mina");

        Assert.Equal(new[] { "배율 1", "서는 자리 (0, 0)", "이모지의 자리 — 무대의 기본 자리" }, sheet.ValueLines.ToArray());
        Assert.Contains("인물 파일이 없다", sheet.FileLine);
        Assert.Equal(Severity.Look, sheet.FileSeverity);
    }

    [Fact]
    public void 인물_파일이_깨졌으면_까닭과_잘못이다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddCharacterFile(project, "mina", "{ 깨진 글");

        CharacterSheet sheet = SheetOf(project, "mina");

        Assert.Contains("읽지 못했다", sheet.FileLine);
        Assert.Equal(Severity.Wrong, sheet.FileSeverity);
    }

    private static CharacterSheet SheetOf(string project, string key)
    {
        AssetLibrary library = AssetLibrary.Read(project);
        return CharacterSheet.Of(library, Assert.Single(library.Characters, character => character.Key == key));
    }
}
