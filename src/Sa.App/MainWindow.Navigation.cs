using Avalonia.Controls;
using Avalonia.Input;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow
{
    private sealed record Location(string Category, string Folder, string Query, int Filter, string? File);

    private sealed class BrowserState
    {
        public string Category = "전체", Folder = "", Query = "";
        public string? File;
        public int Sort, Filter;
        public int View = 1;
        public readonly HashSet<string> Selected = [];
        public readonly Stack<Location> Back = [], Forward = [];
        public readonly List<string> Recent = [];

        public Location Current => new(Category, Folder, Query, Filter, File);

        public void Visit(string path)
        {
            Recent.Remove(path);
            Recent.Insert(0, path);
            if (Recent.Count > 40) Recent.RemoveAt(40);
        }
    }

    private Action<KeyEventArgs>? _pictureKeys;
    private static string FolderOf(string path)
    {
        int i = path.LastIndexOf('/');
        return i < 0 ? "" : path[..i];
    }

    // 실제 경로의 대소문자를 유지한다. 프로젝트 밖으로 이어질 수 있는 링크를 순회하지 않는다.
    private static IEnumerable<string> PictureFolders(string root)
    {
        if (!Directory.Exists(root)) return [];
        try
        {
            return Directory.EnumerateDirectories(root, "*", new EnumerationOptions
                { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true })
                .Select(dir => Path.GetRelativePath(root, dir).Replace('\\', '/'))
                .Order(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static IntakeTarget InFolder(IntakeTarget root, string folder)
    {
        if (folder.Length == 0) return root;
        var existing = root.Existing.Where(e => e.Key.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(e => e.Key[(folder.Length + 1)..], e => e.Value, StringComparer.OrdinalIgnoreCase);
        return root with { Folder = Path.Combine(root.Folder, folder), Existing = existing };
    }
}
