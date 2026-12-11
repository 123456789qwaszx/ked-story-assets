namespace Sa.Core;

/// <summary>점검에 걸린 것의 무게.</summary>
public enum Severity
{
    /// <summary>잘못 — 틀면 빠져 보인다.</summary>
    Wrong,

    /// <summary>살펴볼 것 — 틀어지지는 않는다.</summary>
    Look,
}

/// <summary>점검의 규칙 — docs/PLAN.md §5의 표와 짝이 맞는다. 규칙을 더하면 그 표에도 적는다.</summary>
public enum CheckRule
{
    /// <summary>읽지 못하는 파일 — PNG가 아니다 · 깨졌다.</summary>
    UnreadableFile,

    /// <summary>플레이어가 읽지 못하는 소리 — WAV가 아니다 · 받지 않는 WAV다 · 깨졌다(§5의 9).</summary>
    UnreadableSound,

    /// <summary>규칙 밖의 자리나 이름 — 초상이 제자리에 없다 · 표정 파일의 이름이 번호가 아니다.</summary>
    OutOfLayout,

    /// <summary>깨진 인물 파일.</summary>
    BrokenCharacterFile,

    /// <summary>이모지의 움직임이 부르는데 그림이 없다.</summary>
    MissingEmojiPicture,

    /// <summary>한 옷 안에서 표정마다 그림 크기가 다르다.</summary>
    ExpressionSizeMismatch,

    /// <summary>값을 맞추지 않은 인물 — 인물 파일이 없다.</summary>
    UntunedCharacter,

    /// <summary>이모지의 그림은 있는데 어느 움직임도 쓰지 않는다.</summary>
    UnusedEmojiPicture,
}

/// <summary>점검에 걸린 것 하나 — 화면의 한 줄이다. 글은 여기서 정한다(화면 없이 시험한다).</summary>
/// <param name="What">무엇의 종류 — "배경" · "표정" · "인물" · "파일".</param>
/// <param name="Name">그것의 이름.</param>
/// <param name="Why">왜 걸렸는가 — 그리고 틀면 어떻게 되는가.</param>
/// <param name="Where">어디 — 프로젝트에서 본 자리나 견줄 값.</param>
public sealed record Finding(CheckRule Rule, Severity Severity, string What, string Name, string Why, string Where);

/// <summary>
/// <b>재료의 점검</b> — 훑은 모습(<see cref="AssetLibrary"/>)을 보고 걸린 것을 낸다. 읽기만 한다 — 아무것도 고치지 않는다.
///
/// 여기 있는 것은 <b>폴더만 보고 아는 규칙</b>이다(docs/PLAN.md §5 — M1a).
/// 대본과 맞대야 아는 규칙("대본이 부르는데 없다" · "아무 대본도 부르지 않는다")은 M1b에서 더한다 —
/// 대본이 무엇을 부르는지는 Story Tools(<c>st</c>)에게 묻는다. 이 툴이 yarn을 직접 읽지 않는다.
/// </summary>
public static class AssetChecks
{
    /// <summary>걸린 것 — 잘못이 먼저, 그 안에서는 규칙의 차례.</summary>
    public static IReadOnlyList<Finding> Run(AssetLibrary library)
    {
        List<Finding> findings = [];

        Strays(library, findings);
        BrokenCharacterFiles(library, findings);
        MissingEmojiPictures(library, findings);
        ExpressionSizes(library, findings);
        UntunedCharacters(library, findings);
        UnusedEmojiPictures(library, findings);

        return findings.OrderBy(finding => finding.Severity).ThenBy(finding => finding.Rule).ToList();
    }

    public static string Label(Severity severity) => severity == Severity.Wrong ? "잘못" : "살펴볼 것";

    private static void Strays(AssetLibrary library, List<Finding> findings)
    {
        foreach (Stray stray in library.Strays)
        {
            string where = AssetProject.Relative(library.Project, stray.File);
            string name = Path.GetFileName(stray.File);

            findings.Add(stray.Kind switch
            {
                StrayKind.NotPng => new Finding(CheckRule.UnreadableFile, Severity.Wrong, "파일", name,
                    "PNG만 읽는다 — 이 파일은 없는 것으로 본다", where),
                StrayKind.BrokenPng => new Finding(CheckRule.UnreadableFile, Severity.Wrong, "파일", name,
                    "PNG로 읽지 못했다 — 깨졌거나 PNG가 아니다", where),
                StrayKind.OutsidePortraitLayout => new Finding(CheckRule.OutOfLayout, Severity.Wrong, "초상", name,
                    "초상은 portraits/<인물>/<옷>/<표정 번호>.png 자리에 둔다 — 이 파일은 읽지 않는다", where),
                StrayKind.NotWav => new Finding(CheckRule.UnreadableSound, Severity.Wrong, "소리", name,
                    "WAV만 읽는다 — 이 파일은 없는 것으로 본다(ogg · mp3는 아직 읽지 않는다)", where),
                StrayKind.UnreadableWav => new Finding(CheckRule.UnreadableSound, Severity.Wrong, "소리", name,
                    $"플레이어가 읽지 못하는 WAV다 — {stray.Reason}. 틀면 소리 없이 넘어간다", where),
                _ => new Finding(CheckRule.OutOfLayout, Severity.Wrong, "표정", name,
                    "표정 파일의 이름은 번호다(01.png) — 이 파일은 읽지 않는다", where),
            });
        }
    }

    private static void BrokenCharacterFiles(AssetLibrary library, List<Finding> findings)
    {
        foreach (Character character in library.Characters)
        {
            if (character.File.Problem is { } problem)
            {
                findings.Add(new Finding(CheckRule.BrokenCharacterFile, Severity.Wrong, "인물", character.Key,
                    $"인물 파일을 읽지 못했다 — 기본값(배율 1 · 자리 0)으로 선다. {problem}",
                    AssetProject.Relative(library.Project, Path.Combine(character.Folder, AssetProject.CharacterFileName))));
            }
        }
    }

    private static void MissingEmojiPictures(AssetLibrary library, List<Finding> findings)
    {
        HashSet<string> pictures = library.Emojis.Select(picture => picture.Key).ToHashSet(StringComparer.Ordinal);

        foreach (string sprite in library.EmojiMotions.SpriteKeys)
        {
            if (!pictures.Contains(sprite))
            {
                findings.Add(new Finding(CheckRule.MissingEmojiPicture, Severity.Wrong, "이모지 그림", sprite,
                    "이모지의 움직임이 부르는데 그림이 없다",
                    $"{AssetProject.AssetsFolder}/{AssetProject.EmojisFolder}/{sprite}{AssetProject.PictureExtension}"));
            }
        }
    }

    private static void ExpressionSizes(AssetLibrary library, List<Finding> findings)
    {
        foreach (Character character in library.Characters)
        {
            foreach (Outfit outfit in character.Outfits)
            {
                // 가장 많은 크기가 그 옷의 크기다(같으면 번호가 앞선 쪽). 거기서 벗어난 표정을 적는다.
                List<IGrouping<(int Width, int Height), Expression>> sizes = outfit.Expressions
                    .GroupBy(expression => (expression.Width, expression.Height))
                    .OrderByDescending(group => group.Count())
                    .ThenBy(group => group.First().Code, StringComparer.Ordinal)
                    .ToList();

                if (sizes.Count < 2)
                {
                    continue;
                }

                List<Expression> odd = sizes.Skip(1).SelectMany(group => group).OrderBy(expression => expression.Code, StringComparer.Ordinal).ToList();
                string shown = string.Join(" · ", odd.Take(3).Select(expression => $"{expression.Code}는 {expression.Width}×{expression.Height}"));
                string more = odd.Count > 3 ? $" 외 {odd.Count - 3}" : string.Empty;

                findings.Add(new Finding(CheckRule.ExpressionSizeMismatch, Severity.Look, "인물", $"{character.Key} · 옷 {outfit.Key}",
                    "표정마다 그림 크기가 다르다 — 표정이 바뀔 때 인물이 튄다",
                    $"대부분 {sizes[0].Key.Width}×{sizes[0].Key.Height} · {shown}{more}"));
            }
        }
    }

    private static void UntunedCharacters(AssetLibrary library, List<Finding> findings)
    {
        foreach (Character character in library.Characters)
        {
            if (!character.File.Exists && character.ExpressionCount > 0)
            {
                findings.Add(new Finding(CheckRule.UntunedCharacter, Severity.Look, "인물", character.Key,
                    "값을 맞추지 않았다 — 인물 파일이 없어 배율 1 · 자리 0으로 선다",
                    AssetProject.Relative(library.Project, character.Folder) + "/"));
            }
        }
    }

    private static void UnusedEmojiPictures(AssetLibrary library, List<Finding> findings)
    {
        // 움직임 파일이 없거나 못 읽었으면 견줄 것이 없다 — 모든 그림을 "안 쓴다"고 하지 않는다.
        if (!library.EmojiMotions.Exists || library.EmojiMotions.Problem is not null)
        {
            return;
        }

        HashSet<string> used = library.EmojiMotions.SpriteKeys.ToHashSet(StringComparer.Ordinal);

        foreach (Picture picture in library.Emojis)
        {
            if (!used.Contains(picture.Key))
            {
                findings.Add(new Finding(CheckRule.UnusedEmojiPicture, Severity.Look, "이모지 그림", picture.Key,
                    "그림은 있는데 어느 이모지의 움직임도 쓰지 않는다",
                    AssetProject.Relative(library.Project, picture.File)));
            }
        }
    }
}
