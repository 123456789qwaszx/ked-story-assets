using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ked.AssetKeys;

namespace Sa.Core;

internal sealed record UsageSnapshot(string ProjectId, string TemplateId, string Fingerprint, HashSet<string> Scripts)
{
    internal static JsonObject Document(string file)
    {
        ProjectAssets.CheckPath(file);
        return JsonNode.Parse(File.ReadAllBytes(file), documentOptions: new() { AllowDuplicateProperties = false })
            as JsonObject ?? throw new JsonException(file);
    }

    internal static UsageSnapshot Read(string project)
    {
        if (AssetProject.Find(project) == null) throw new InvalidDataException("제작 명세가 유효하지 않습니다.");
        var manifest = Document(Path.Combine(project, AssetProject.FileName));
        var folder = Path.Combine(project, "game", "script");
        var chapters = Document(Path.Combine(folder, "index.json"))["chapters"] as JsonArray;
        if (chapters is not { Count: > 0 }) throw new InvalidDataException("game/script/index.json 목차가 없습니다.");
        var files = new HashSet<string>(StringComparer.Ordinal) { "index.json" };
        foreach (var item in chapters)
        {
            if (item?.GetValue<string>() is not { } name || !name.EndsWith(".progression.json", StringComparison.Ordinal)
                || name.IndexOfAny(['/', '\\', ':']) >= 0 || !files.Add(name))
                throw new InvalidDataException("진행 파일 목록 오류");
        }
        var scripts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(folder))
        {
            var name = Path.GetFileName(path);
            if (name.EndsWith(".progression.json", StringComparison.OrdinalIgnoreCase) && !files.Contains(name))
                throw new InvalidDataException($"목차 외 진행 파일 — {name}");
            if (name.EndsWith(".yarn", StringComparison.Ordinal)) scripts.Add(name);
        }
        files.UnionWith(scripts);
        var rows = new StringBuilder();
        foreach (var name in files.Order(StringComparer.Ordinal))
        {
            string path = Path.Combine(folder, name);
            ProjectAssets.CheckPath(path);
            using var stream = File.OpenRead(path);
            rows.Append("game/script/").Append(name).Append('\t')
                .Append(Convert.ToHexStringLower(SHA256.HashData(stream))).Append('\n');
        }
        return new(manifest["projectId"]!.GetValue<string>(), manifest["template"]!["id"]!.GetValue<string>(),
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rows.ToString()))), scripts);
    }

    internal static AssetKey Key(JsonNode? node)
    {
        if (node is not JsonObject { Count: 2 } obj || obj["kind"]?.GetValue<string>() is not { } kind
            || !Enum.TryParse<AssetKind>(kind, out var parsed) || !Enum.IsDefined(parsed) || parsed.ToString() != kind
            || obj["key"]?.GetValue<string>() is not { } value)
            throw new FormatException("자료 종류와 키가 필요합니다.");
        var key = AssetKey.Parse(parsed, value);
        return key.Value == value ? key : throw new FormatException($"정규 키가 아닙니다 — {value}");
    }

    internal static AssetKey? Expected(ScriptUse use)
    {
        return use.Catalog switch
        {
            "background" => AssetKey.Parse(AssetKind.Background, use.Name),
            "cutin_panel" => AssetKey.Parse(AssetKind.CutInPanel, use.Name),
            "popup" => AssetKey.Parse(AssetKind.Popup, use.Name),
            "bgm" or "sfx" or "voice" => AssetKey.Parse(AssetKind.Audio, use.Name),
            "face" when use.Character != null && use.Pose != null =>
                AssetKey.Parse(AssetKind.Portrait, $"{use.Character}/{use.Pose}/{use.Name}"),
            _ => null
        };
    }
}
