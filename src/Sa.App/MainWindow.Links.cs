using Avalonia.Controls;
using Avalonia.Layout;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow
{
    internal static void RegisterLocation()
    {
        if (Environment.ProcessPath is not { } exe ||
            Path.GetFileName(exe) is not ("KedStoryAssets.exe" or "KedStoryAssets")) return;
        try
        {
            var dir = Directory.CreateDirectory(StScriptQuery.DefaultProgramsFolder());
            string file = Path.Combine(dir.FullName, "assets.txt");
            if (File.Exists(file) && File.ReadAllText(file).Trim() == exe) return;
            string temp = file + $".{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temp, exe + "\n");
            File.Move(temp, file, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // 도감이 넘긴 파일을 직접 열지 않고 현재 프로젝트에서 읽은 목록 안에서만 찾는다.
    internal bool OpenAsset(string file)
    {
        if (_library is not { } library) return false;
        try { file = Path.GetFullPath(file, library.Project); }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException)
        {
            SetStatus("에셋 경로를 확인하세요.");
            return false;
        }
        bool Same(string path) => string.Equals(file, path, OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

        foreach (var c in library.Characters)
        foreach (var o in c.Outfits)
        foreach (var e in o.Expressions)
        {
            if (!Same(e.File)) continue;
            SelectTab(0);
            SelectCharacter(c.Key);
            ChooseStand(o.Key, e.Code);
            SetScope(2);
            return true;
        }
        foreach (var (label, images) in new[] { ("배경", library.Backgrounds), ("컷인 판", library.CutInPanels),
            ("팝업", library.Popups), ("이모지", library.Emojis) })
        {
            if (images.FirstOrDefault(p => Same(p.File)) is not { } picture) continue;
            SelectTab(1);
            _navigatePicture?.Invoke(label, picture.Key);
            return true;
        }
        if (library.Sounds.FirstOrDefault(s => Same(s.File)) is { } sound)
        {
            SelectTab(2);
            SelectSound(sound.Key);
            return true;
        }
        SetStatus("이 프로젝트에서 요청한 에셋을 찾지 못했습니다.");
        return false;
    }

    private Control ReferenceList(RemovalTarget target)
    {
        if (_matching) return Hint("대본 검사 중…");
        if (_match is not { Matched: true } match) return Hint("대본 미검사");
        var uses = AssetRemoval.UsesOf(target, match);
        string note = match.Problems.Count > 0 ? "일부 대본 미검사 · " : "";
        if (uses.Count == 0) return Hint(note + "사용처 없음");
        var rows = new StackPanel { Spacing = 4 };
        var next = new Button { Content = "더 보기" };
        int shown = 0;
        next.Click += (_, _) => Append();
        void Append()
        {
            rows.Children.Remove(next);
            foreach (var use in uses.Skip(shown).Take(30))
            {
                var link = ActionButton($"{use.Story ?? AssetUsage.NoStory} · {use.Line ?? "줄 미지정"} · {use.Command}",
                    () => { if (use.Story != null) OpenStory(use.Story, use.Line); });
                link.IsEnabled = !string.IsNullOrEmpty(use.Story);
                link.HorizontalAlignment = HorizontalAlignment.Stretch;
                link.HorizontalContentAlignment = HorizontalAlignment.Left;
                ToolTip.SetTip(link, use.Where);
                rows.Children.Add(link);
                shown++;
            }
            if (shown < uses.Count) rows.Children.Add(next);
        }
        Append();
        var scroll = Scroll(rows);
        scroll.MaxHeight = 155;
        return Below(Hint($"{note}{uses.Count}곳 · Story Tools에서 열기"), scroll);
    }
}
