namespace Sa.Core.Tests;

/// <summary>
/// 「화면 높이에 맞추기」(docs/PLAN.md §7 A8 · C11) — 배율 = 1080 ÷ 그림 높이, 자리 y = (그림 높이 − 1080) ÷ 2 × 배율.
/// 그림 높이 1845 · 2022는 견본의 그림과 같은 높이다(그림은 지어낸 것이다) — 견본의 값과 같은 답이 나와야 한다.
/// </summary>
public sealed class CharacterFitTests
{
    [Theory]
    [InlineData(1845, 0.585366, 223.9024)]
    [InlineData(2022, 0.534125, 251.5727)]
    [InlineData(1080, 1, 0)]
    [InlineData(900, 1.2, -108)]
    public void 그림_높이로_배율과_자리_y를_셈한다(int height, double scale, double offsetY)
    {
        ScreenFit fit = CharacterFit.ToScreenHeight(Character(("a", height)))!;

        Assert.Equal(scale, fit.Scale);
        Assert.Equal(offsetY, fit.OffsetY);
        Assert.Equal(height, fit.PictureHeight);
        Assert.Equal("옷 a의 01", fit.Basis);
        Assert.Equal(string.Empty, fit.Note);
    }

    [Fact]
    public void 표정이_없으면_셈하지_않는다()
    {
        Assert.Null(CharacterFit.ToScreenHeight(new Character("mina", "/x/mina", [new Outfit("a", [])], new CharacterFileRead(false, CharacterValues.Default, null))));
    }

    [Fact]
    public void 옷마다_높이가_다르면_첫_옷으로_셈하고_그렇다고_말한다()
    {
        ScreenFit fit = CharacterFit.ToScreenHeight(Character(("a", 1845), ("b", 2022)))!;

        Assert.Equal(0.585366, fit.Scale);
        Assert.Equal("옷 · 표정마다 그림의 높이가 다르다(1845 · 2022) — 옷마다 배율은 아직 플레이어가 받지 않는다", fit.Note);
        Assert.Equal(
            "화면 높이에 맞췄다 — 옷 a의 01의 높이 1845 → 배율 0.585366 · 자리 y 223.9024 · 옷 · 표정마다 그림의 높이가 다르다(1845 · 2022) — 옷마다 배율은 아직 플레이어가 받지 않는다",
            fit.Describe());
    }

    private static Character Character(params (string Outfit, int Height)[] outfits)
        => new("mina", "/x/mina",
            outfits.Select(o => new Outfit(o.Outfit, [new Expression("01", $"/x/mina/{o.Outfit}/01.png", 1000, o.Height)])).ToList(),
            new CharacterFileRead(false, CharacterValues.Default, null));
}
