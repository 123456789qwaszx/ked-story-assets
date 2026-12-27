using Ked.AssetKeys;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sa.Core;

/// <summary>
/// 대본이 부르는 재료 하나 — Story Tools의 <c>st assets</c>(꼴 <c>st-assets/3</c>)가 낸 <c>uses</c>의 한 칸. 이 툴은 yarn을 읽지 않는다 —
/// 대본이 무엇을 부르는지는 이 목록으로만 안다(docs/PLAN.md §2의 4).
/// </summary>
/// <param name="Catalog">명세 표의 목록 — <c>background</c> · <c>cutin_panel</c> · <c>popup</c> · <c>character</c> · <c>face</c> · <c>emoji</c> · <c>bgm</c> · <c>sfx</c> · <c>voice</c> …. 모르는 목록은 넘어간다.</param>
/// <param name="Name">대본에 적힌 그대로의 이름 — 맞출 때 이 툴이 소문자로 맞춘다.</param>
/// <param name="Scene">재생 Yarn 파일의 확장자를 뺀 장면 이름.</param>
/// <param name="File">대본 파일 — 프로젝트에서 본 자리(<c>/</c>로 잇는다).</param>
/// <param name="Line">그 커맨드가 딸린 줄의 ID. 줄에 딸리지 않으면 <c>null</c>.</param>
/// <param name="Character">표정 · 포즈일 때 그 슬롯의 인물 — <c>st</c>가 알 때만.</param>
/// <param name="Pose">표정일 때 그 인물의 옷 — <c>st</c>가 알 때만.</param>
public sealed record ScriptUse(string Catalog, string Name, string? Scene, string File, string? Line, string Command, string? Character = null, string? Pose = null, AssetKey? Resolved = null)
{
    /// <summary>"어디서"의 글 — "game/script/x.yarn · 줄 db01_003". 줄이 없으면 파일만.</summary>
    public string Where => Line is null ? File : $"{File} · 줄 {Line}";
}

/// <summary><c>st</c>가 읽지 못한 대본 하나.</summary>
public sealed record ScriptProblem(string File, string Why);

/// <summary>
/// <b>대본과 맞댄 결과</b> — 맞댔다(대본이 부르는 것의 목록) 또는 맞대지 못했다(까닭). 던지지 않는다 — 맞대지 못해도 폴더만 보는 점검은 그대로 선다.
/// </summary>
public sealed record ScriptMatch(IReadOnlyList<ScriptUse> Uses, IReadOnlyList<ScriptProblem> Problems, string? Why)
{
    /// <summary>점검 탭에 뜨는 한 줄 — 맞대는 동안.</summary>
    public const string MatchingText = "대본 검사 중…";

    /// <summary>맞댔는가. 거짓이면 <see cref="Why"/>가 까닭이다.</summary>
    public bool Matched => Why is null;

    public static ScriptMatch Of(IReadOnlyList<ScriptUse> uses, IReadOnlyList<ScriptProblem> problems) => new(uses, problems, null);

    public static ScriptMatch Failed(string why) => new([], [], why);

    /// <summary>점검 탭에 뜨는 한 줄 — 맞댔는지 · 못 맞댔으면 왜.</summary>
    public string Describe() => Matched
        ? $"대본 참조 {Uses.Count(u => u.Scene != null)}곳 · Story Tools · game/script"
        : $"대본 검사 실패 · {Why}. 프로젝트 폴더만 검사했습니다.";
}

/// <summary>대본에 묻는 쪽 — 진짜는 <see cref="StScriptQuery"/>(<c>st</c>를 부른다), 시험은 가짜를 준다.</summary>
public interface IScriptQuery
{
    /// <summary>그 프로젝트의 대본이 부르는 재료. 오래 걸릴 수 있다 — 창의 스레드에서 부르지 않는다. 던지지 않는다.</summary>
    ScriptMatch Ask(string project);
}

/// <summary>
/// <c>st assets &lt;프로젝트&gt; --json</c>의 출력을 읽는다 — 꼴은 Story Tools <c>docs/CLI.md</c> 「재료의 목록」이고, 그 꼴이 두 저장소의 약속이다.
/// 프로세스 없이 시험한다(종료 코드와 두 출력만 받는다).
/// </summary>
public static class StAssetsOutput
{
    /// <summary>이 툴이 읽는 꼴 — Story Tools가 뜻을 바꾸면 수를 올린다.</summary>
    public const string Format = "st-assets/3";

    /// <summary><c>st</c>의 종료 코드와 출력으로 맞댄 결과를 짓는다. 던지지 않는다.</summary>
    public static ScriptMatch Read(int exitCode, string stdout, string stderr, string? expectedProject = null)
    {
        try { return Parse(exitCode, stdout, stderr, expectedProject); }
        catch (Exception e) when (e is FormatException or JsonException or InvalidDataException or IOException or InvalidOperationException or UnauthorizedAccessException or ArgumentException)
        {
            return ScriptMatch.Failed($"사용처 검사 실패 — {e.Message}");
        }
    }

    private static ScriptMatch Parse(int exitCode, string stdout, string stderr, string? expectedProject)
    {
        // 2는 쓰는 법이 틀렸다는 뜻이다 — 이 툴이 넘기는 인자는 정해져 있으니, 옛 st가 assets를 모르는 것이다.
        if (exitCode == 2)
        {
            return ScriptMatch.Failed("st가 assets를 모른다 — st-assets/3 지원 Story Tools가 필요하다(런처에서 새 판을 받는다)");
        }

        JsonObject? root;

        try
        {
            root = JsonNode.Parse(stdout, documentOptions: new() { AllowDuplicateProperties = false }) as JsonObject;
        }
        catch (JsonException exception)
        {
            return ScriptMatch.Failed(exitCode != 0 && FirstLine(stderr) is { } refused
                ? $"st가 거절했다 — {refused}"
                : $"st의 출력을 읽지 못했다 — {exception.Message}");
        }

        if (root is null)
        {
            return ScriptMatch.Failed("st의 출력을 읽지 못했다 — JSON 하나가 아니다");
        }

        if (Text(root["format"]) is not { } format || format != Format)
        {
            return ScriptMatch.Failed($"st의 출력을 읽지 못했다 — 꼴이 {Text(root["format"]) ?? "적혀 있지 않다"}(이 툴은 {Format}을 읽는다)");
        }

        if (exitCode != 0 || root["ok"] is JsonValue ok && ok.TryGetValue(out bool okay) && !okay)
        {
            return ScriptMatch.Failed($"st가 거절했다 — {Text(root["message"]) ?? FirstLine(stderr) ?? $"종료 코드 {exitCode}"}");
        }

        if (root["uses"] is not JsonArray uses)
        {
            return ScriptMatch.Failed("st의 출력을 읽지 못했다 — uses가 없다");
        }

        if (root.ContainsKey("ok") && (root["ok"] is not JsonValue result || !result.TryGetValue(out bool accepted) || !accepted)
            || root["problems"] is not JsonArray errors || Required(root["project"]) is not { } project
            || Required(root["projectId"]) is not { Length: 32 } id || !id.All(char.IsAsciiHexDigitLower) || id.All(c => c == '0')
            || Required(root["fingerprint"]) is not { Length: 64 } digest || !digest.All(char.IsAsciiHexDigitLower) || digest.All(c => c == '0')
            || root["scripts"] is not JsonValue count || !count.TryGetValue(out int scripts) || scripts < 1
            || root.Count != (root.ContainsKey("ok") ? 8 : 7))
            return ScriptMatch.Failed("st의 검사 결과가 불완전합니다.");
        UsageSnapshot? snapshot = null;
        if (expectedProject != null)
        {
            if (!SameProject(project, expectedProject))
                return ScriptMatch.Failed("st가 요청한 프로젝트와 다른 결과를 보냈습니다.");
            snapshot = UsageSnapshot.Read(expectedProject);
            if (snapshot.ProjectId != id || snapshot.Fingerprint != digest || snapshot.Scripts.Count != scripts)
                return ScriptMatch.Failed("작품 ID, 재생본 지문 또는 대본 수가 다릅니다. 다시 검사하세요.");
        }

        List<ScriptUse> read = [];
        foreach (var item in uses)
        {
            if (item is not JsonObject use || Required(use["catalog"]) is not { } catalog
                || Required(use["name"]) is not { } name || Required(use["command"]) is not { } command
                || Required(use["scene"]) is not { } scene || scene is "." or ".."
                || scene.IndexOfAny(['/', '\\', ':', '\0']) >= 0
                || Text(use["file"]) is not { } file || file != $"game/script/{scene}.yarn"
                || !use.ContainsKey("line") || use["line"] != null && Required(use["line"]) == null
                || !use.ContainsKey("resolved") || snapshot != null && !snapshot.Scripts.Contains(scene + ".yarn")
                || use["character"] != null && Required(use["character"]) == null
                || use["pose"] != null && Required(use["pose"]) == null
                || use.Any(p => p.Key is not ("catalog" or "name" or "command" or "scene" or "file" or "line" or "character" or "pose" or "resolved")))
                return ScriptMatch.Failed("st의 사용처 일부를 읽을 수 없습니다.");

            var entry = new ScriptUse(catalog, name, scene, file, Text(use["line"]), command,
                Text(use["character"]), Text(use["pose"]), use["resolved"] == null ? null : UsageSnapshot.Key(use["resolved"]));
            if (entry.Resolved != UsageSnapshot.Expected(entry) || catalog is "audio" or "emoji_image")
                return ScriptMatch.Failed($"명령과 자료 키가 다릅니다 — {entry.Where}");
            read.Add(entry);
        }

        List<ScriptProblem> problems = [];
        foreach (var item in errors)
        {
            if (item is not JsonObject error || error.Count != 2 || Required(error["file"]) is not { } file
                || Required(error["why"]) is not { } why)
                return ScriptMatch.Failed("st의 오류 목록을 읽을 수 없습니다.");
            problems.Add(new(file, why));
        }
        return snapshot == null ? ScriptMatch.Of(read, problems)
            : ProjectUsage.Complete(expectedProject!, snapshot, read, problems);
    }

    private static bool SameProject(string actual, string expected)
    {
        try
        {
            return Path.IsPathFullyQualified(actual) && actual == Path.GetFullPath(actual) && string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(actual)),
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(expected)),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }
    }

    private static string? Required(JsonNode? node) => Text(node) is { } s && !string.IsNullOrWhiteSpace(s) ? s : null;

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue(out string? text) ? text : null;

    private static string? FirstLine(string text)
        => text.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0) is { } line
            ? (line.StartsWith("거절:", StringComparison.Ordinal) ? line["거절:".Length..].Trim() : line)
            : null;
}
