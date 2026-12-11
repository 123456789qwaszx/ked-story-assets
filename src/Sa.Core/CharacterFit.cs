namespace Sa.Core;

/// <summary>「화면 높이에 맞추기」의 답 — 배율과 자리 y(자리 x는 손대지 않는다) · 무엇으로 셈했는지 · 덧붙일 말.</summary>
/// <param name="Basis">셈에 쓴 그림 — "옷 a의 01".</param>
/// <param name="Note">옷 · 표정마다 그림의 높이가 다르면 그 말. 아니면 빈 글.</param>
public sealed record ScreenFit(double Scale, double OffsetY, int PictureHeight, string Basis, string Note)
{
    /// <summary>알림 줄에 적을 글.</summary>
    public string Describe()
        => $"화면 높이에 맞췄다 — {Basis}의 높이 {PictureHeight} → 배율 {Scale} · 자리 y {OffsetY}" + (Note.Length > 0 ? $" · {Note}" : string.Empty);
}

/// <summary>
/// 「화면 높이에 맞추기」(docs/PLAN.md §7 A8 · C11) — 그림의 높이가 화면 높이에 꼭 차게 선다.
/// 배율 = 화면 높이 ÷ 그림 높이, 자리 y = (그림 높이 − 화면 높이) ÷ 2 × 배율. 견본 일곱의 값이 이 셈과 같다(그림 높이 1845 · 2022).
/// 손으로 고치는 것은 키가 작거나 큰 인물뿐이다.
/// </summary>
public static class CharacterFit
{
    /// <summary>
    /// 그 인물의 첫 옷 · 첫 표정의 높이로 셈한다. 표정이 하나도 없으면 <c>null</c>(셈할 그림이 없다).
    /// 옷 · 표정마다 높이가 다르면 그렇다고 덧붙인다 — 옷마다 배율은 플레이어가 받아야 한다(M2b · §4.3).
    /// </summary>
    public static ScreenFit? ToScreenHeight(Character character, int screenHeight = AssetProject.ScreenHeight)
    {
        if (character.Outfits.FirstOrDefault(outfit => outfit.Expressions.Count > 0) is not { } outfit)
        {
            return null;
        }

        Expression basis = outfit.Expressions[0];

        if (basis.Height <= 0)
        {
            return null;
        }

        // 자리는 반올림하기 전의 배율로 셈한다 — 견본의 값이 그렇다(223.9024 — 반올림한 배율로 셈하면 223.9025).
        double exact = (double)screenHeight / basis.Height;
        double scale = CharacterFile.RoundScale(exact);
        double offsetY = CharacterFile.RoundPoint((basis.Height - screenHeight) / 2.0 * exact);

        int[] heights = character.Outfits.SelectMany(o => o.Expressions).Select(expression => expression.Height).Distinct().Order().ToArray();
        string note = heights.Length > 1
            ? $"옷 · 표정마다 그림의 높이가 다르다({string.Join(" · ", heights)}) — 옷마다 배율은 아직 플레이어가 받지 않는다"
            : string.Empty;

        return new ScreenFit(scale, offsetY, basis.Height, $"옷 {outfit.Key}의 {basis.Code}", note);
    }
}
