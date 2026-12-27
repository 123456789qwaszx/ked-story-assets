namespace Sa.Core;

public enum AssetTargetKind { Picture, Sound, Expression }

public sealed record AssetTarget(
    AssetTargetKind Kind, string Path, UseKind? Use, string Key, string? Character = null, string? Outfit = null,
    IReadOnlyList<string>? EmojiNames = null);

public static class AssetReferences
{
    private const string DefaultOutfit = "a";

    /// <summary>그림 하나. <paramref name="use"/>는 배경 · 컷인 판 · 팝업이면 그 갈래, 이모지면 <c>null</c>.</summary>
    public static AssetTarget ForPicture(AssetLibrary library, UseKind? use, Picture picture)
        => new(AssetTargetKind.Picture, picture.File, use, picture.Key,
            EmojiNames: use is null ? library.EmojiMotions.NamesUsing(picture.Key) : null);

    public static AssetTarget ForSound(Sound sound) => new(AssetTargetKind.Sound, sound.File, UseKind.Sound, sound.Key);

    public static AssetTarget ForExpression(Character character, Outfit outfit, Expression expression)
        => new(AssetTargetKind.Expression, expression.File, null, expression.Code, character.Key, outfit.Key);

    /// <summary>대본이 그것을 부르는 곳 — 대본의 차례. 맞대지 못했으면 빈 목록(그때는 <see cref="ScriptMatch.Why"/>를 보인다).</summary>
    public static IReadOnlyList<ScriptUse> UsesOf(AssetTarget target, ScriptMatch match)
    {
        if (!match.Matched)
        {
            return [];
        }

        return match.Uses.Where(use => Calls(target, use)).ToList();
    }

    /// <summary>곳 하나의 글 — "dune_bazaar · game/script/x.yarn · 줄 db01_001 (bg_spawn)".</summary>
    public static string Where(ScriptUse use)
        => use.Scene == null && use.Resolved != null ? $"{use.Command} · {use.File}"
            : $"{use.Scene ?? AssetUsage.NoScene} · {use.Where}{(use.Command.Length > 0 ? $" ({use.Command})" : string.Empty)}";

    private static bool Calls(AssetTarget target, ScriptUse use)
    {
        bool SameCharacter() => use.Character is { } c && AssetUsage.KeyOf(UseKind.Character, c) == target.Character;
        string PoseOf() => use.Pose is { Length: > 0 } pose ? AssetUsage.KeyOf(UseKind.Character, pose) : DefaultOutfit;

        switch (target.Kind)
        {
            case AssetTargetKind.Picture when target.Use is null:
                return use.Catalog == "emoji_image" && use.Name == target.Key
                    || use.Catalog == "emoji" && target.EmojiNames is { } names && names.Contains(AssetUsage.KeyOf(UseKind.Emoji, use.Name));

            case AssetTargetKind.Picture or AssetTargetKind.Sound:
                return AssetUsage.KindOf(use.Catalog) == target.Use && AssetUsage.KeyOf(target.Use!.Value, use.Name) == target.Key;

            case AssetTargetKind.Expression:
                return use.Catalog == "face" && SameCharacter() && PoseOf() == target.Outfit
                    && AssetLibrary.NormalizeExpressionCode(use.Name) == target.Key;

            default:
                return false;
        }
    }
}
