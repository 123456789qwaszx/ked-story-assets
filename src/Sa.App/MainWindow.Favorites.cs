using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Sa.App;

public sealed partial class AssetsView
{
    private HashSet<string> _favorites = [];
    private string? _favoriteFile;

    private void LoadFavorites(string project)
    {
        _favorites = [];
        if (_outside is not Sa.Core.DesktopOutside) return;
        string id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(project)));
        _favoriteFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Ked", "StoryAssets", id + ".json");
        try
        {
            if (File.Exists(_favoriteFile))
                _favorites = JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(_favoriteFile)) ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void ToggleFavorite(string key)
    {
        if (!_favorites.Add(key)) _favorites.Remove(key);
        if (_favoriteFile == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_favoriteFile)!);
            string temp = _favoriteFile + $".{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(_favorites));
            File.Move(temp, _favoriteFile, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            SetStatus("즐겨찾기를 저장할 수 없습니다. " + e.Message);
        }
    }
}
