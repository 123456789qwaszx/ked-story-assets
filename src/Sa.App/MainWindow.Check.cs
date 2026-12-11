using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>점검 화면의 한 줄 — 시험이 본다. <paramref name="Actions"/>는 그 줄의 다음에 갈 곳(단추의 글).</summary>
internal sealed record FindingView(string Severity, string Title, string Why, string Where, IReadOnlyList<string> Actions);

// 점검 탭 — 걸린 것을 무게(잘못 · 살펴볼 것)와 함께 줄마다 적는다: 무엇이 · 왜 · 어디서 · 다음에 갈 곳.
// 무엇이 걸리는지와 그 글, 어디로 갈 수 있는지는 Sa.Core의 AssetChecks가 정한다 — 화면은 있는 것만 단추로 세운다.
// 점검은 읽기만 한다. 여기서 아무것도 고치지 않는다 — 단추는 탐색기 · 인물 화면 · Story Tools로 데려다줄 뿐이다.
public sealed partial class MainWindow
{
    /// <summary>「폴더에서 보기」 — 탐색기에서 그 파일을 고른 채(빠진 재료면 넣을 폴더를) 연다.</summary>
    internal const string RevealAction = "폴더에서 보기";

    /// <summary>「인물 화면에서 보기」 — 인물 탭에서 그 인물을 고른다.</summary>
    internal const string CharacterAction = "인물 화면에서 보기";

    /// <summary>「Story Tools에서 열기」 — 그 이야기 폴더를 넘긴다. 줄은 넘기지 못한다(Story Tools에 그 길이 없다).</summary>
    internal const string StoryToolsAction = "Story Tools에서 열기";

    /// <summary>점검의 요약 한 줄("잘못 2 · 살펴볼 것 1") — 시험이 본다.</summary>
    internal string CheckSummary { get; private set; } = string.Empty;

    /// <summary>점검의 줄들 — 시험이 본다.</summary>
    internal IReadOnlyList<FindingView> FindingViews { get; private set; } = [];

    /// <summary>대본과 맞댄 한 줄("대본과 맞대는 중…" · "대본과 맞대지 못했다 — …") — 시험이 본다.</summary>
    internal string MatchText { get; private set; } = string.Empty;

    private Control BuildCheckTab(IReadOnlyList<Finding> findings, string matchLine)
    {
        MatchText = matchLine;

        int wrong = findings.Count(finding => finding.Severity == Severity.Wrong);
        int look = findings.Count - wrong;

        CheckSummary = findings.Count == 0
            ? "걸린 것이 없다"
            : $"{AssetChecks.Label(Severity.Wrong)} {wrong} · {AssetChecks.Label(Severity.Look)} {look}";

        FindingViews = findings
            .Select(finding => new FindingView(AssetChecks.Label(finding.Severity), $"{finding.What} {finding.Name}", finding.Why, finding.Where, ActionsOf(finding)))
            .ToList();

        StackPanel rows = new() { Spacing = 8, Margin = new Thickness(16, 12, 12, 16) };

        rows.Children.Add(new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(0, 0, 0, 4),
            Children =
            {
                new TextBlock { Text = CheckSummary, FontSize = 16, FontWeight = FontWeight.SemiBold },
                Hint("잘못은 틀면 빠져 보이는 것, 살펴볼 것은 틀어지지는 않는 것이다. 대본이 무엇을 부르는지는 Story Tools에게 묻는다 — 점검은 읽기만 하고 아무것도 고치지 않는다."),
            },
        });

        if (matchLine.Length > 0)
        {
            rows.Children.Add(new TextBlock { Text = matchLine, FontSize = 12, Opacity = 0.85, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
        }

        for (int i = 0; i < findings.Count; i++)
        {
            rows.Children.Add(BuildFindingRow(findings[i], i));
        }

        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = rows };
    }

    /// <summary>점검의 그 줄에서 다음에 갈 곳으로 간다 — 시험이 쓴다(단추와 같은 길이다).</summary>
    internal void Act(int index, string action)
    {
        if (index < 0 || index >= _findings.Count)
        {
            return;
        }

        Finding finding = _findings[index];

        switch (action)
        {
            case RevealAction when finding.Folder is { } folder:
                SetStatus(_outside.Reveal(folder) is { } problem
                    ? problem
                    : $"탐색기에서 열었다 — {AssetProject.Relative(_library!.Project, folder.Path)}");
                break;

            case CharacterAction when finding.Character is { } character:
                SelectTab(0);
                SelectCharacter(character);
                break;

            case StoryToolsAction when finding.Story is { } story:
                OpenStory(story, finding.Line);
                break;
        }
    }

    // 이야기 폴더(stories/<이야기>)를 Story Tools에 넘긴다 — 그 연출 층이 열린다. 줄은 넘기지 못해 알림 줄에 적는다.
    private void OpenStory(string story, string? line)
    {
        string folder = Path.Combine(_library!.Project, AssetProject.StoriesFolder, story);

        if (!Directory.Exists(folder))
        {
            SetStatus($"이야기 폴더가 없다 — {AssetProject.StoriesFolder}/{story}/. Story Tools에서 열 것이 없다");
            return;
        }

        string lineNote = line is null ? string.Empty : $" — 줄 {line}은 거기서 찾는다(줄은 넘기지 못한다)";
        SetStatus(_outside.OpenStoryTools(folder) is { } problem ? problem : $"Story Tools에 이야기 {story}를 넘겼다{lineNote}");
    }

    private static List<string> ActionsOf(Finding finding)
    {
        List<string> actions = [];

        if (finding.Folder is not null)
        {
            actions.Add(RevealAction);
        }

        if (finding.Character is not null)
        {
            actions.Add(CharacterAction);
        }

        if (finding.Story is not null)
        {
            actions.Add(StoryToolsAction);
        }

        return actions;
    }

    private Control BuildFindingRow(Finding finding, int index)
    {
        IBrush brush = finding.Severity == Severity.Wrong ? WrongBrush : LookBrush;

        Border pill = new()
        {
            Width = 76,
            Padding = new Thickness(0, 3),
            CornerRadius = new CornerRadius(4),
            BorderBrush = brush,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 1, 12, 0),
            Child = new TextBlock { Text = AssetChecks.Label(finding.Severity), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = brush, HorizontalAlignment = HorizontalAlignment.Center },
        };

        StackPanel text = new()
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = $"{finding.What} {finding.Name}", FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = finding.Why, FontSize = 12, Opacity = 0.85, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = finding.Where, FontSize = 11, Opacity = 0.55, TextWrapping = TextWrapping.Wrap },
            },
        };

        if (ActionsOf(finding) is { Count: > 0 } actions)
        {
            StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 4, 0, 0) };

            foreach (string action in actions)
            {
                Button button = new() { Content = action, FontSize = 11, Padding = new Thickness(8, 2) };
                button.Click += (_, _) => Act(index, action);
                buttons.Children.Add(button);
            }

            text.Children.Add(buttons);
        }

        DockPanel row = new();
        DockPanel.SetDock(pill, Dock.Left);
        row.Children.Add(pill);
        row.Children.Add(text);
        return Card(row);
    }
}
