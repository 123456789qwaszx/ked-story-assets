using System.Diagnostics;

namespace Sa.Core;

public interface IOutside
{
    string? OpenStoryTools(string path, string? line = null);
    string? Trash(string path);
}

public sealed class DesktopOutside(StScriptQuery st) : IOutside
{
    // Story Tools의 화면 실행 파일 — Windows의 것이 먼저다(st와 한 폴더).
    private static readonly string[] StoryToolsNames = ["St.App.exe", "St.App"];

    public string? OpenStoryTools(string path, string? line = null)
    {
        if (st.FindSt(out string why) is not { } executable)
        {
            return $"Story Tools를 찾지 못했다 — {why}";
        }

        string folder = Path.GetDirectoryName(executable) ?? string.Empty;

        if (StoryToolsNames.Select(name => Path.Combine(folder, name)).FirstOrDefault(File.Exists) is not { } app)
        {
            return $"Story Tools를 찾지 못했다 — st 곁에 {StoryToolsNames[0]}이 없다({folder})";
        }

        try
        {
            ProcessStartInfo info = new(app) { UseShellExecute = false, WorkingDirectory = folder };
            info.ArgumentList.Add(path);
            if (!string.IsNullOrEmpty(line))
            {
                info.ArgumentList.Add("--line");
                info.ArgumentList.Add(line);
            }
            using Process? process = Process.Start(info);
            return process is null ? "Story Tools를 켜지 못했다" : null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            return $"Story Tools를 켜지 못했다 — {exception.Message}";
        }
    }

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
