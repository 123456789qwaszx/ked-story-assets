using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>점검 화면의 한 줄 — 시험이 본다.</summary>
internal sealed record FindingView(string Severity, string Title, string Why, string Where);

// 점검 탭 — 걸린 것을 무게(잘못 · 살펴볼 것)와 함께 줄마다 적는다: 무엇이 · 왜 · 어디서.
// 무엇이 걸리는지와 그 글은 Sa.Core의 AssetChecks가 정한다 — 화면은 그대로 그린다.
// 점검은 읽기만 한다. 여기서 아무것도 고치지 않는다.
public sealed partial class MainWindow
{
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
            .Select(finding => new FindingView(AssetChecks.Label(finding.Severity), $"{finding.What} {finding.Name}", finding.Why, finding.Where))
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

        foreach (Finding finding in findings)
        {
            rows.Children.Add(BuildFindingRow(finding));
        }

        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = rows };
    }

    private static Control BuildFindingRow(Finding finding)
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

        DockPanel row = new();
        DockPanel.SetDock(pill, Dock.Left);
        row.Children.Add(pill);
        row.Children.Add(text);
        return Card(row);
    }
}
