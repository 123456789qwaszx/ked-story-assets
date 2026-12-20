using System.Text.Json;

namespace Sa.Core;

// Launcher의 작품별 패키지 기록을 읽기만 한다. 같은 키에 들어온 새 파일의 이용 허락을 뜻하지 않는다.
public static class AssetOrigin
{
    public static string Describe(string project,string file)
    {
        const string unknown = "패키지 출처 미확인";
        string path = Path.GetRelativePath(project,file).Replace('\\','/');
        string source = Path.Combine(project,"ked-sources.json");
        if (!File.Exists(source)) return "패키지 출처 미기록";
        try
        {
            if (File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint)) return unknown;
            using var input = File.OpenRead(source);
            if (input.Length > 8 * 1024 * 1024) return unknown;
            using var doc = JsonDocument.Parse(input);
            var root = doc.RootElement;
            if (root.GetProperty("format").GetString() != "ked-sources/1") return unknown;
            string? result = null;
            foreach (var entry in root.GetProperty("credits").EnumerateArray())
            {
                string? target = entry.GetProperty("target").GetString();
                if (string.IsNullOrEmpty(target) || path != target && !path.StartsWith(target + "/",StringComparison.Ordinal)) continue;
                if (result != null) return unknown;
                if (!entry.TryGetProperty("source",out var listing) || listing.ValueKind != JsonValueKind.Object)
                    return unknown;
                var creator = listing.GetProperty("creator").GetString();
                var title = listing.GetProperty("title").GetString();
                var terms = listing.GetProperty("terms").GetString();
                if (string.IsNullOrWhiteSpace(creator) || string.IsNullOrWhiteSpace(title) ||
                    string.IsNullOrWhiteSpace(terms)) return unknown;
                result = $"패키지 출처 · {creator} · {title} · {terms}";
            }
            return result ?? "패키지 출처 미기록";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or
            JsonException or KeyNotFoundException) { return unknown; }
    }
}
