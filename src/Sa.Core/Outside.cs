using System.Diagnostics;

namespace Sa.Core;

/// <summary>
/// 툴 밖으로 가는 길 — 점검 줄의 「폴더에서 보기」와 「Story Tools에서 열기」(docs/PLAN.md §4.2). 진짜는 <see cref="DesktopOutside"/>,
/// 시험은 가짜를 준다(프로세스를 켜지 않는다). 던지지 않는다 — 못 했으면 까닭을 돌려주고, 화면은 알림 줄에 적는다.
/// </summary>
public interface IOutside
{
    /// <summary>탐색기에서 연다. 했으면 <c>null</c>, 못 했으면 까닭.</summary>
    string? Reveal(FolderSpot spot);

    /// <summary>Story Tools를 켜고 경로 하나(이야기 폴더)를 넘긴다. 했으면 <c>null</c>, 못 했으면 까닭.</summary>
    string? OpenStoryTools(string path);
}

/// <summary>
/// 진짜 바깥 — 탐색기(Windows는 <c>explorer.exe /select,</c>)와 Story Tools(<c>st</c> 곁의 <c>St.App.exe</c> — 릴리스의 묶음이 한 폴더에 둔다).
/// Story Tools의 자리는 <c>st</c>와 같이 자리 파일(<c>st.txt</c>)로 찾는다(<see cref="StScriptQuery.FindSt"/>).
/// </summary>
public sealed class DesktopOutside(StScriptQuery st) : IOutside
{
    // Story Tools의 화면 실행 파일 — Windows의 것이 먼저다(st와 한 폴더).
    private static readonly string[] StoryToolsNames = ["St.App.exe", "St.App"];

    public string? Reveal(FolderSpot spot)
    {
        string path = spot.Path;

        // 열 폴더가 아직 없으면(재료를 넣을 자리) 있는 위 폴더를 연다.
        if (!spot.Select)
        {
            while (!Directory.Exists(path) && Path.GetDirectoryName(path) is { } parent)
            {
                path = parent;
            }
        }
        else if (!File.Exists(path) && !Directory.Exists(path))
        {
            return $"없는 파일이다 — {path}";
        }

        try
        {
            ProcessStartInfo info = OperatingSystem.IsWindows()
                ? new("explorer.exe", spot.Select ? $"/select,\"{path}\"" : $"\"{path}\"")
                : OperatingSystem.IsMacOS()
                    ? new("open", spot.Select ? $"-R \"{path}\"" : $"\"{path}\"")
                    : new("xdg-open", $"\"{(spot.Select ? Path.GetDirectoryName(path) ?? path : path)}\"");

            info.UseShellExecute = false;
            using Process? process = Process.Start(info);
            return process is null ? "탐색기를 열지 못했다" : null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            return $"탐색기를 열지 못했다 — {exception.Message}";
        }
    }

    public string? OpenStoryTools(string path)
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
            using Process? process = Process.Start(info);
            return process is null ? "Story Tools를 켜지 못했다" : null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            return $"Story Tools를 켜지 못했다 — {exception.Message}";
        }
    }
}
