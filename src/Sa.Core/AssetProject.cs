using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sa.Core;

/// <summary>
/// <b>프로젝트 폴더의 약속</b> — 뿌리에 <c>ked-project.json</c>이 있는 폴더(런타임 docs/PLAN_player.md §4).
/// 재료는 <c>assets/</c>에, 플레이어가 읽는 글은 <c>game/</c>에 있다. 폴더와 파일의 이름은 플레이어의 것과 같아야 한다 —
/// 플레이어 쪽 정본은 런타임의 <c>ProjectPictures</c>(그림) · <c>ProjectCharacters</c>(인물 파일)다. 여기서 이름을 바꾸지 않는다.
/// </summary>
public static class AssetProject
{
    public const string FileName = "ked-project.json";

    /// <summary>
    /// 화면 높이(px) — 플레이어 무대 캔버스의 기준(1920×1080 · 높이에 맞춰 늘고 준다). 인물의 배율 · 자리는 이 픽셀이다.
    /// 플레이어의 창 크기와는 상관이 없다. 정본은 런타임의 무대 <c>CanvasScaler</c>(docs/PLAN.md §9.1 · C11).
    /// </summary>
    public const int ScreenHeight = 1080;

    public const string AssetsFolder = "assets";

    public const string PortraitsFolder = "portraits";

    public const string BackgroundsFolder = "backgrounds";

    public const string EmojisFolder = "emojis";

    public const string CutInPanelsFolder = "cutin-panels";

    public const string PopupsFolder = "popups";

    /// <summary>소리가 든 곳 — <c>assets/</c> 바로 아래. 소리의 키는 이 이름으로 시작한다(<c>audio/&lt;이름&gt;</c> — 런타임 <c>ProjectSounds</c>).</summary>
    public const string AudioFolder = "audio";

    /// <summary>플레이어는 WAV만 읽는다(플레이어 0.3 — 런타임 <c>WavReader</c>).</summary>
    public const string SoundExtension = ".wav";

    /// <summary>인물의 값 — <c>assets/portraits/&lt;인물&gt;/character.json</c>.</summary>
    public const string CharacterFileName = "character.json";

    /// <summary>플레이어는 PNG만 읽는다 — 다른 확장자는 없는 것으로 본다.</summary>
    public const string PictureExtension = ".png";

    public const string GameFolder = "game";

    public const string ScriptFolder = "script";
    public const string StoryFolder = "story";
    public const string StagingFolder = "staging";

    /// <summary>이모지의 움직임 — <c>game/emojis.json</c>(Character Rig가 쓴다).</summary>
    public const string EmojisFileName = "emojis.json";

    /// <summary>제작 프로젝트 루트만 받는다. 상위 프로젝트나 배포본으로 연결하지 않는다.</summary>
    public static string? Find(string path)
    {
        try
        {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            string file = Path.Combine(root, FileName);
            if (!File.Exists(file) || File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)
                || File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file), new() { AllowDuplicateProperties = false });
            var p = doc.RootElement;
            return p.ValueKind == JsonValueKind.Object && p.GetPropertyCount() == 4
                && Text(p, "format") == "ked-project/2" && !string.IsNullOrWhiteSpace(Text(p, "name"))
                && Hex(Text(p, "projectId"), 32) && Text(p, "projectId") != Guid.Empty.ToString("N")
                && p.TryGetProperty("template", out var t) && t.ValueKind == JsonValueKind.Object && t.GetPropertyCount() == 5
                && System.Text.RegularExpressions.Regex.IsMatch(Text(t, "id"), @"\A[a-zA-Z0-9_-]+\z")
                && System.Text.RegularExpressions.Regex.IsMatch(Text(t, "version"), @"\A[0-9]+\.[0-9]+\.[0-9]+\z")
                && Hex(Text(t, "fingerprint"), 64) && Positive(t, "contentVersion") && Positive(t, "saveVersion")
                ? root : null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }

        static string Text(JsonElement obj, string key) =>
            obj.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        static bool Hex(string value, int length) => value.Length == length && value.All(char.IsAsciiHexDigitLower);
        static bool Positive(JsonElement obj, string key) => obj.TryGetProperty(key, out var value)
            && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) && number > 0;
    }

    /// <summary>프로젝트의 이름 — 프로젝트 파일의 <c>name</c>. 없거나 읽지 못하면 폴더 이름. 던지지 않는다.</summary>
    public static string ReadName(string project)
    {
        string folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(project));

        try
        {
            if (JsonNode.Parse(File.ReadAllText(Path.Combine(project, FileName))) is JsonObject root
                && root["name"] is JsonValue value
                && value.TryGetValue(out string? name)
                && !string.IsNullOrWhiteSpace(name))
            {
                return name;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // 이름을 못 읽어도 재료는 볼 수 있다 — 폴더 이름으로 부른다.
        }

        return folderName;
    }

    /// <summary>프로젝트 안의 파일을 프로젝트에서 본 자리로 — <c>/</c>로 잇는다. 화면과 점검이 "어디"를 적을 때 쓴다.</summary>
    public static string Relative(string project, string file)
        => Path.GetRelativePath(project, file).Replace('\\', '/');
}
