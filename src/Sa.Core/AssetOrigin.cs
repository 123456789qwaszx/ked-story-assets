using System.Security.Cryptography;
using System.Text.Json;
using static Sa.Core.OriginLedger;

namespace Sa.Core;

public enum OriginRecord { Recorded, NoTerms, Absent, Invalid }
public enum OriginState { Same, Changed, Added, Missing, Unknown }
public enum OriginRole { Media, Settings, Story }

public sealed record OriginFile(string Path, OriginRole Role, OriginState State, string? Sha256, string? Problem);
public sealed record OriginResult(OriginRecord Record, string? Id, string? OriginId, OriginListing? Source,
    bool HasBaseline, OriginFile Selected, IReadOnlyList<OriginFile> Files, string? Problem);

// One index per open project. Recheck ledger bytes even when timestamps are unchanged.
public sealed class AssetOrigin(string project)
{
    public string Project { get; } = Path.GetFullPath(project);
    private readonly object _gate = new();
    private byte[]? _bytes;
    private OriginLedger? _index;

    private OriginLedger ReadLedger()
    {
        lock (_gate)
        {
            var path = Resolve("ked-sources.json");
            byte[] data;
            try
            {
                using var input = File.OpenRead(path);
                if (input.Length > 8 * 1024 * 1024) throw new InvalidDataException("출처 기록이 8 MiB를 넘습니다.");
                data = new byte[input.Length];
                input.ReadExactly(data);
            }
            catch (FileNotFoundException) { return new(); }
            if (_index != null && data.AsSpan().SequenceEqual(_bytes)) return _index;
            _index = Parse(data);
            _bytes = data;
            return _index;
        }
    }

    private string Resolve(string path)
    {
        CheckPath(path);
        string current = Project;
        ProjectAssets.CheckPath(Project);
        foreach (var part in path.Split('/'))
        {
            current = Path.Combine(current, part);
            if (new FileInfo(current).LinkTarget != null || Path.Exists(current) &&
                File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("링크 경로는 비교할 수 없습니다.");
        }
        return current;
    }

    private static bool Expected(Exception e) => e is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException or NotSupportedException;

    public OriginResult Inspect(string file, CancellationToken token = default)
    {
        var path = AssetProject.Relative(Project, Path.GetFullPath(file, Project));
        string target = path.Split('/') switch
        {
            ["assets", "portraits", var actor, ..] => "assets/portraits/" + actor,
            ["story", ..] => "story",
            _ => path
        };
        bool portrait = target.StartsWith("assets/portraits/", StringComparison.Ordinal);
        var role = target == "story" ? OriginRole.Story :
            portrait && path == target + "/character.json" ? OriginRole.Settings : OriginRole.Media;
        OriginFile Unknown(string why) => new(path, role, OriginState.Unknown, null, why);
        Credit? credit = null;
        string? error = null;
        try
        {
            CheckPath(path);
            credit = ReadLedger().Find(target);
            if (credit != null && credit.Target != target) throw new InvalidDataException("대상 경로 대소문자 불일치");
        }
        catch (Exception e) when (Expected(e)) { error = e.Message; credit = null; }
        var record = error != null ? OriginRecord.Invalid : credit == null ? OriginRecord.Absent :
            credit.Source == null ? OriginRecord.NoTerms : OriginRecord.Recorded;
        var baseline = credit?.Baseline;
        var expected = new Dictionary<string, Part>(StringComparer.Ordinal);
        if (baseline != null)
            foreach (var part in baseline.Files)
                expected.Add(target + part.Path[baseline.Target.Length..], part);

        var current = new HashSet<string>(StringComparer.Ordinal);
        string? incomplete = null;
        try
        {
            if (baseline == null && target != path) current.Add(path);
            else if (portrait)
            {
                var directory = Resolve(target);
                if (File.Exists(directory)) throw new IOException("인물 폴더 오류");
                if (Directory.Exists(directory))
                    foreach (var item in ProjectAssets.Files(directory))
                    {
                        token.ThrowIfCancellationRequested();
                        string name = AssetProject.Relative(Project, item);
                        if (name == target + "/character.json" || Suffix(name, ".png")) Add(name);
                    }
                CheckPortraitKeys(current);
            }
            else if (target == "story")
            {
                Add(Manuscript);
                using var input = File.OpenRead(Resolve(Manuscript));
                using var doc = JsonDocument.Parse(input, new() { AllowDuplicateProperties = false });
                foreach (var chapter in doc.RootElement.GetProperty("files").EnumerateArray())
                {
                    string relative = chapter.GetProperty("path").GetString() ?? throw new InvalidDataException("판 경로 누락");
                    Add("story/" + relative.Replace('\\', '/'));
                }
            }
            else current.Add(path);
        }
        catch (Exception e) when (Expected(e)) { incomplete = e.Message; }

        var files = new List<OriginFile>();
        var names = expected.Keys.Union(current, StringComparer.Ordinal).ToArray();
        var ambiguous = names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1).SelectMany(g => g).ToHashSet();
        foreach (var name in names)
        {
            token.ThrowIfCancellationRequested();
            var fileRole = name == path ? role : Role(target, name);
            if (ambiguous.Contains(name))
                files.Add(new(name, fileRole, OriginState.Unknown, null, "파일 경로 대소문자 충돌"));
            else if (target == "story" && !current.Contains(name))
                files.Add(new(name, fileRole, incomplete == null ? OriginState.Missing : OriginState.Unknown, null, incomplete));
            else files.Add(Compare(name, fileRole, expected.GetValueOrDefault(name), baseline != null, incomplete));
        }
        var selected = files.FirstOrDefault(f => f.Path == path) ?? Unknown(incomplete ?? "파일을 확인할 수 없습니다.");
        return new(record, credit?.Id, credit?.OriginId, credit?.Source, baseline != null, selected, files, error ?? incomplete);

        void Add(string name)
        {
            Role(target, name);
            if (!current.Add(name) || current.Count > MaxFiles) throw new InvalidDataException("파일 중복 또는 수량 초과");
        }
    }

    private OriginFile Compare(string name, OriginRole role, Part? original, bool known, string? incomplete)
    {
        try
        {
            using var stream = new FileStream(Resolve(name), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (stream.Length > MaxBytes) throw new InvalidDataException("파일이 1 GiB를 넘습니다.");
            string digest = Convert.ToHexStringLower(SHA256.HashData(stream));
            var state = !known ? OriginState.Unknown : original == null ? OriginState.Added :
                stream.Length == original.Size && string.Equals(original.Sha256, digest, StringComparison.OrdinalIgnoreCase) ? OriginState.Same : OriginState.Changed;
            return new(name, role, state, digest, known ? null : "기준 없음");
        }
        catch (Exception e) when ((e is FileNotFoundException or DirectoryNotFoundException) && original != null && incomplete == null)
        {
            return new(name, role, OriginState.Missing, null, null);
        }
        catch (Exception e) when (Expected(e)) { return new(name, role, OriginState.Unknown, null, e.Message); }
    }
}
