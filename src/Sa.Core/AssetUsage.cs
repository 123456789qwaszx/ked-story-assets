namespace Sa.Core;

/// <summary>대본이 부르는 재료의 갈래 — 폴더에서 무엇과 맞대는가.</summary>
public enum UseKind
{
    /// <summary>배경 · 큰 카드의 바탕 — <c>assets/backgrounds</c>.</summary>
    Background,

    /// <summary>컷인 판 — <c>assets/cutin-panels</c>.</summary>
    CutInPanel,

    /// <summary>팝업 — <c>assets/popups</c>.</summary>
    Popup,

    /// <summary>인물 — <c>assets/portraits/&lt;인물&gt;/</c>.</summary>
    Character,

    /// <summary>표정 — 그 인물 · 옷의 표정 번호.</summary>
    Face,

    /// <summary>배경 음악 · 효과음 · 목소리 — <c>assets/audio</c>.</summary>
    Sound,

    /// <summary>이모지 — <c>game/emojis.json</c>의 이름.</summary>
    Emoji,
    EmojiImage,
}

/// <summary>
/// <b>대본이 부르는 것과 폴더를 맞댄 모습</b>.
/// 대본의 이름을 폴더의 키로 맞추는 규칙은 플레이어와 같다(docs/PLAN.md §9.1):
///   그림 · 소리 · 인물 · 옷은 대소문자를 가리지 않는다 · 표정 번호는 두 자리로 · 이모지의 이름은 대소문자를 가린다.
/// 소리의 키는 assets/audio/ 기준이다.
/// </summary>
public sealed class AssetUsage
{
    /// <summary>장면 정보가 없을 때의 표시.</summary>
    public const string NoScene = "(장면 미지정)";

    private static readonly Dictionary<string, UseKind> Kinds = new(StringComparer.Ordinal)
    {
        ["background"] = UseKind.Background,
        ["cutin_panel"] = UseKind.CutInPanel,
        ["popup"] = UseKind.Popup,
        ["character"] = UseKind.Character,
        ["face"] = UseKind.Face,
        ["audio"] = UseKind.Sound,
        ["emoji_image"] = UseKind.EmojiImage,
        ["bgm"] = UseKind.Sound,
        ["sfx"] = UseKind.Sound,
        ["voice"] = UseKind.Sound,
        ["emoji"] = UseKind.Emoji,
    };

    private readonly Dictionary<(UseKind Kind, string Key), List<ScriptUse>> _byKey = [];

    private AssetUsage(IReadOnlyList<ScriptUse> uses)
    {
        foreach (ScriptUse use in uses)
        {
            if (KindOf(use.Catalog) is { } kind)
            {
                if (kind == UseKind.Face && use.Character == null) continue;
                (UseKind, string) key = kind == UseKind.Face
                    ? (UseKind.Character, KeyOf(UseKind.Character, use.Character!))
                    : (kind, use.Resolved?.Value ?? KeyOf(kind, use.Name));

                if (!_byKey.TryGetValue(key, out List<ScriptUse>? list))
                {
                    _byKey[key] = list = [];
                }

                list.Add(use);
            }
        }
    }

    /// <summary>맞댄 결과로 짓는다. 맞대지 못했으면 <c>null</c> — 화면은 "사용 장면"을 보이지 않는다.</summary>
    public static AssetUsage? Of(ScriptMatch? match) => match is { Matched: true, Problems.Count: 0 } ? new AssetUsage(match.Uses) : null;

    /// <summary>그 목록(catalog)이 무엇과 맞대는가 — 모르는 목록(<c>motion</c> · <c>stage</c> · 프리셋 …)이면 <c>null</c>.</summary>
    public static UseKind? KindOf(string catalog) => Kinds.TryGetValue(catalog, out UseKind kind) ? kind : null;

    /// <summary>대본의 이름을 폴더의 키로 — 이모지만 적힌 그대로, 그 밖은 소문자 · <c>/</c>.</summary>
    public static string KeyOf(UseKind kind, string name)
        => kind == UseKind.Emoji ? name : name.Normalize().ToLowerInvariant();

    /// <summary>그 재료(폴더의 키)를 부르는 곳 — 대본의 차례.</summary>
    public IReadOnlyList<ScriptUse> UsesOf(UseKind kind, string key)
        => _byKey.TryGetValue((kind, key), out List<ScriptUse>? uses) ? uses : [];
}