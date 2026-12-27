using Avalonia.Controls;
using Avalonia.Layout;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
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
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) && File.Exists(path);

        foreach (var c in library.Characters)
        foreach (var o in c.Outfits)
        foreach (var e in o.Expressions)
        {
            if (!Same(e.File)) continue;
            SelectTab(0);
            SelectCharacter(c.Key);
            bool sameFace = Stand is { } selected && selected.Outfit == o.Key && selected.Expression == e.Code;
            ChooseStand(o.Key, e.Code);
            if (sameFace) _refreshFaceOrigin?.Invoke();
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

    private bool CurrentSnapshot() => _library is { } library && !_stamp.Contains("|?\n", StringComparison.Ordinal)
        && _stamp == AssetLibrary.StampOf(library.Project);

    private Control ReferenceList(RemovalTarget target, bool compact = false)
    {
        if (_matching) return Hint("사용처 미확인 · 대본 검사 중…");
        if (_match is not { Matched: true } match)
        {
            var info = Hint("사용처 미확인 · 점검에서 사유 확인");
            ToolTip.SetTip(info, _match?.Why);
            if (!compact) return info;
            var retry = ActionButton("새로 고침", () => Reload());
            retry.Name = "RetryUsage";
            return Columns("*,Auto", info, retry);
        }
        int generation = _matchGeneration;
        var uses = AssetRemoval.UsesOf(target, match);
        string note = match.Problems.Count > 0 ? "일부 대본 미검사 · " : "";
        if (uses.Count == 0) return Hint(match.Problems.Count > 0 ? "사용처 미확인 · 일부 대본 미검사" : "사용처 없음");
        var rows = new StackPanel { Spacing = 4 };
        var next = new Button { Content = "더 보기" };
        int shown = 0;
        next.Click += (_, _) => Append();
        void Append()
        {
            rows.Children.Remove(next);
            foreach (var use in uses.Skip(shown).Take(30))
            {
                bool located = !string.IsNullOrWhiteSpace(use.Scene) && !string.IsNullOrWhiteSpace(use.Line);
                string label = use.Scene == null && use.Resolved != null ? AssetRemoval.Where(use)
                    : $"{use.Scene ?? AssetUsage.NoScene} · {use.File} · {use.Line ?? "줄 미지정"} · {use.Command}";
                var link = ActionButton(label, () =>
                {
                    if (!located || _disposed) return;
                    if (generation != _matchGeneration || _matching || _match != match || !CurrentSnapshot())
                    {
                        SetStatus("사용처 미확인 · 파일이 변경되었습니다. 새로 고침 후 다시 확인하세요.");
                        return;
                    }
                    OpenScene(use.Scene!, use.Line);
                });
                bool literal = compact || _replacement == target;
#if K05_MODULE
                literal |= _openUsage != null;
#endif
                if (literal)
                {
                    link.Content = new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
                    Avalonia.Automation.AutomationProperties.SetName(link, label);
                }
                link.IsEnabled = located;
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
        scroll.MaxHeight = compact ? 96 : 155;
        string action = "Story Tools에서 열기";
#if K05_MODULE
        if (_openUsage != null) action = "연출에서 사용처 열기";
#endif
        return Below(Hint($"{note}{uses.Count}곳 · {action}"), scroll);
    }
}
