namespace Sa.Core;

/// <summary>
/// 인물 하나를 화면에 적을 글 — 화면은 이것을 그대로 그린다(무엇을 보일지는 여기서 정하고, 화면 없이 시험한다).
/// </summary>
/// <param name="Summary">한 줄 요약 — "옷 2 · 표정 45".</param>
/// <param name="FileLine">인물 파일의 형편 — 자리이거나, 없거나 못 읽은 까닭.</param>
/// <param name="FileSeverity">인물 파일이 점검에 걸리는 무게 — 괜찮으면 <c>null</c>.</param>
public sealed record CharacterSheet(string Summary, string FileLine, Severity? FileSeverity)
{
    public static CharacterSheet Of(AssetLibrary library, Character character)
    {
        string summary = $"옷 {character.Outfits.Count} · 표정 {character.ExpressionCount}";

        if (character.File.Problem is { } problem)
        {
            return new CharacterSheet(summary, $"인물 파일을 읽지 못했다 — 기본값으로 선다. {problem}", Severity.Wrong);
        }

        return character.File.Exists
            ? new CharacterSheet(summary, AssetProject.Relative(library.Project, Path.Combine(character.Folder, AssetProject.CharacterFileName)), null)
            : new CharacterSheet(summary, "인물 파일이 없다 — 배율 1 · 자리 0으로 선다", Severity.Look);
    }
}
