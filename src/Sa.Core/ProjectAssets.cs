using Ked.AssetKeys;

namespace Sa.Core;

// Index only the six resource roots. UI files and portrait metadata have separate owners.
internal sealed class ProjectAssets
{
    private readonly AssetIndex _index;
    private readonly Dictionary<string, AssetKey> _keys = new(StringComparer.Ordinal);
    internal string? Conflict { get; }
    internal List<string> Problems { get; } = [];

    internal ProjectAssets(string project)
    {
        List<(AssetKind Kind, string ProjectPath)> entries = [];
        foreach (var (kind, root) in new[]
        {
            (AssetKind.Background, AssetProject.BackgroundsFolder),
            (AssetKind.Popup, AssetProject.PopupsFolder),
            (AssetKind.EmojiImage, AssetProject.EmojisFolder),
            (AssetKind.CutInPanel, AssetProject.CutInPanelsFolder),
            (AssetKind.Portrait, AssetProject.PortraitsFolder),
            (AssetKind.Audio, AssetProject.AudioFolder)
        })
        {
            string extension = kind == AssetKind.Audio ? AssetProject.SoundExtension : AssetProject.PictureExtension;
            string folder = Path.Combine(project, AssetProject.AssetsFolder, root);
            try
            {
                if (!Directory.Exists(folder)) continue;
                CheckPath(folder);
                foreach (string file in Files(folder))
                {
                    if (!Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase)) continue;
                    string relative = AssetProject.Relative(project, file);
                    try
                    {
                        _keys.Add(relative, AssetKey.FromProjectPath(kind, relative));
                        entries.Add((kind, relative));
                    }
                    catch (FormatException e) { Problems.Add($"{relative} — {e.Message}"); }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Conflict = e.Message;
                Problems.Add(e.Message);
            }
        }
        try { _index = new AssetIndex(entries); }
        catch (FormatException e)
        {
            Conflict = e.Message;
            Problems.Add(e.Message);
            _index = new AssetIndex([]);
        }
    }

    internal string? Resolve(AssetKey key) => _index.Resolve(key);
    internal AssetKey? Key(string project, string file)
    {
        var path = AssetProject.Relative(project, file);
        return _keys.TryGetValue(path, out var key) && Resolve(key) == path ? key : null;
    }

    internal static void CheckPath(string path)
    {
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
            if ((File.Exists(p) || Directory.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"링크 경로는 사용할 수 없습니다 — {p}");
    }

    internal static IEnumerable<string> Files(string folder)
    {
        foreach (string path in Directory.EnumerateFileSystemEntries(folder))
        {
            var attributes = File.GetAttributes(path);
            if (attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException($"링크 경로 — {path}");
            if (!attributes.HasFlag(FileAttributes.Directory)) yield return path;
            else foreach (var child in Files(path)) yield return child;
        }
    }
}
