namespace Sa.Core;

public interface IOutside
{
    string? Trash(string path);
}

public sealed class DesktopOutside : IOutside
{
    public string? Trash(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return "휴지통은 Windows에서만 쓴다 — 지우지 않았다";
        }

        try
        {
            if (File.Exists(path))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            else
            {
                return $"없는 파일이다 — {path}";
            }

            return File.Exists(path) || Directory.Exists(path) ? $"휴지통으로 보내지 못했다 — 그대로 있다({path})" : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException or System.Security.SecurityException or NotSupportedException or PlatformNotSupportedException)
        {
            return $"휴지통으로 보내지 못했다 — {exception.Message}";
        }
    }
}
