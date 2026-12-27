using System.Text.Json;

namespace Sa.Core;

internal static class CharacterFile
{
    public const string Format = "ked-character/1";

    public static IReadOnlyDictionary<string, string> ReadNames(string file)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            if (!File.Exists(file)) return names;
            ProjectAssets.CheckPath(file);
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("format", out var format) || !format.ValueEquals(Format) ||
                !root.TryGetProperty("expressions", out var expressions) || expressions.ValueKind != JsonValueKind.Object)
                return names;
            foreach (var entry in expressions.EnumerateObject())
            {
                string code = AssetLibrary.NormalizeExpressionCode(entry.Name);
                if (code.Length > 0 && entry.Value.ValueKind == JsonValueKind.String &&
                    entry.Value.GetString()?.Trim() is { Length: > 0 } value)
                    names[code] = value;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // 이름을 읽지 못해도 그림은 번호로 찾을 수 있다.
        }
        return names;
    }
}