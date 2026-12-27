using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ked.AssetKeys;

namespace Sa.Core;

public sealed record OriginListing(string Title, string Creator, string Terms);

internal sealed class OriginLedger
{
    // Property order and the default encoder are part of the ked-content/1 identity.
    internal sealed record Part(string Path, long Size, string Sha256);
    internal sealed record Manifest(string Format, string Target, Part[] Files);
    internal sealed record Credit(string Target, string Id, string OriginId, OriginListing? Source, Manifest? Baseline);
    private sealed record Legacy(string Target, string Id, OriginListing? Source);
    private sealed record Ledger<T>(string Format, T[] Credits);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false
    };

    internal const long MaxBytes = 1L << 30;
    internal const int MaxFiles = 4096;
    internal const string Manuscript = "story/project.vnproject.json";
    private readonly Dictionary<string, Credit> _targets = new(StringComparer.OrdinalIgnoreCase);
    internal Credit? Find(string target) => _targets.GetValueOrDefault(target);

    internal static OriginLedger Parse(byte[] bytes)
    {
        using var doc = JsonDocument.Parse(bytes, new() { AllowDuplicateProperties = false });
        var root = doc.RootElement;
        IEnumerable<Credit> entries = root.GetProperty("format").GetString() switch
        {
            "ked-sources/2" => root.Deserialize<Ledger<Credit>>(Json)!.Credits,
            "ked-sources/1" => root.Deserialize<Ledger<Legacy>>(Json)!.Credits.Select(old =>
                old == null ? throw new InvalidDataException("빈 출처 항목") :
                new Credit(old.Target, old.Id, old.Id, old.Source, null)),
            _ => throw new InvalidDataException("지원하지 않는 출처 기록 버전")
        };
        var ledger = new OriginLedger();
        Dictionary<string, (string Origin, OriginListing? Terms, bool Known)> evidence = [];
        foreach (var item in entries)
        {
            if (item == null) throw new InvalidDataException("빈 출처 항목");
            string kind = Unit(item.Target);
            var credit = item with { Id = Digest(item.Id), OriginId = Digest(item.OriginId) };
            var basis = (credit.OriginId, credit.Source, credit.Baseline != null);
            if (!evidence.TryAdd(credit.Id, basis) && evidence[credit.Id] != basis)
                throw new InvalidDataException("같은 패키지의 출처 기록이 서로 다릅니다.");
            if (!ledger._targets.TryAdd(item.Target, credit))
                throw new InvalidDataException("중복된 출처 대상");
            if (item.Source is { } source && (!Valid(source.Title, 80) || !Valid(source.Creator, 60) || !Valid(source.Terms, 300)))
                throw new InvalidDataException("제목, 창작자 또는 이용 조건 오류");
            if (item.Baseline is { } baseline) Validate(baseline, kind, credit.OriginId);
        }
        foreach (var path in ledger._targets.Keys)
            for (int i = path.IndexOf('/'); i >= 0; i = path.IndexOf('/', i + 1))
                if (ledger._targets.ContainsKey(path[..i])) throw new InvalidDataException("겹치는 출처 대상");
        return ledger;
    }

    private static bool Valid(string value, int limit) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= limit && value.Trim() == value && !value.Any(char.IsControl);

    private static string Digest(string value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigit) ? value.ToLowerInvariant()
            : throw new InvalidDataException("패키지 ID 또는 파일 지문 오류");

    private static void Validate(Manifest m, string kind, string origin)
    {
        if (m.Format != "ked-content/1" || Unit(m.Target) != kind || m.Files.Length is 0 or > MaxFiles)
            throw new InvalidDataException("원본 패키지 종류 또는 파일 수 오류");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        bool required = false;
        foreach (var part in m.Files)
        {
            if (part == null || part.Size is < 0 or > MaxBytes || (total += part.Size) > MaxBytes ||
                !paths.Add(part.Path) || part.Sha256 is not { Length: 64 } || !part.Sha256.All(char.IsAsciiHexDigit))
                throw new InvalidDataException("원본 파일 중복, 크기 또는 지문 오류");
            var role = Role(m.Target, part.Path);
            required |= kind switch
            {
                "story" => part.Path == Manuscript,
                "portraits" => role == OriginRole.Media,
                _ => true
            };
        }
        if (!required) throw new InvalidDataException("원본 필수 파일 누락");
        if (kind == "portraits") CheckPortraitKeys(paths);
        var canonical = JsonSerializer.SerializeToUtf8Bytes(m, Json);
        if (canonical.Length > 2 * 1024 * 1024 || Convert.ToHexStringLower(SHA256.HashData(canonical)) != origin)
            throw new InvalidDataException("원본 매니페스트 크기 또는 ID 불일치");
    }

    internal static void CheckPortraitKeys(IEnumerable<string> paths) =>
        _ = new AssetIndex(paths.Where(p => Suffix(p, ".png")).Select(p => (AssetKind.Portrait, p)));

    internal static bool Suffix(string name, string suffix) =>
        name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    private static string Unit(string path)
    {
        CheckPath(path);
        switch (path.Split('/'))
        {
            case ["story"]: return "story";
            case ["motions", var file] when Suffix(file, ".motion-authoring.json"): return "motions";
            case ["assets", "portraits", _]:
                AssetKey.FromProjectPath(AssetKind.Portrait, path + "/a/01.png");
                return "portraits";
            case ["assets", var directory, _, ..]:
                var kind = directory switch
                {
                    "backgrounds" => AssetKind.Background, "popups" => AssetKind.Popup,
                    "cutin-panels" => AssetKind.CutInPanel, "emojis" => AssetKind.EmojiImage,
                    "audio" => AssetKind.Audio,
                    _ => throw new InvalidDataException("지원하지 않는 자료 종류")
                };
                AssetKey.FromProjectPath(kind, path);
                return directory;
            default: throw new InvalidDataException("지원하지 않는 출처 대상");
        }
    }

    internal static OriginRole Role(string target, string path)
    {
        CheckPath(path);
        if (target == "story")
        {
            if (path == Manuscript || path.Split('/') is ["story", "chapters", var name] && Suffix(name, ".vnstory.json"))
                return OriginRole.Story;
        }
        else if (target.StartsWith("assets/portraits/", StringComparison.Ordinal))
        {
            if (path == target + "/character.json") return OriginRole.Settings;
            if (path.StartsWith(target + "/", StringComparison.Ordinal) &&
                path.Split('/') is [_, _, _, _, var face] && Suffix(face, ".png")) return OriginRole.Media;
        }
        else if (target == path) return OriginRole.Media;
        throw new InvalidDataException("대상에 속하지 않는 파일");
    }

    internal static void CheckPath(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 768) throw new InvalidDataException("경로 길이 오류");
        foreach (var part in path.Split('/'))
            if (part.Length is 0 or > 255 || part.StartsWith('.') || part.EndsWith('.') || part.Trim() != part ||
                part.Any(char.IsControl) || part.IndexOfAny(['\\', ':', '*', '?', '"', '<', '>', '|']) >= 0 ||
                part.Split('.')[0].TrimEnd().ToUpperInvariant() is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" or
                    ['C', 'O', 'M', >= '0' and <= '9' or '¹' or '²' or '³'] or ['L', 'P', 'T', >= '0' and <= '9' or '¹' or '²' or '³'])
                throw new InvalidDataException("사용할 수 없는 패키지 경로");
    }
}
