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
public sealed partial class AssetsView
{
    /// <summary>「폴더에서 보기」 — 탐색기에서 그 파일을 고른 채(빠진 재료면 넣을 폴더를) 연다.</summary>
    internal const string RevealAction = "폴더에서 보기";

    /// <summary>「인물 화면에서 보기」 — 인물 탭에서 그 인물을 고른다.</summary>
    internal const string CharacterAction = "인물 화면에서 보기";

    /// <summary>「Story Tools에서 열기」 — story/staging 폴더를 넘긴다. 줄 ID가 있으면 함께 넘긴다.</summary>
    internal const string StoryToolsAction = "Story Tools에서 열기";

    /// <summary>점검의 요약 한 줄("잘못 2 · 살펴볼 것 1") — 시험이 본다.</summary>
    internal string CheckSummary { get; private set; } = string.Empty;

    /// <summary>점검의 줄들 — 시험이 본다.</summary>
    internal IReadOnlyList<FindingView> FindingViews { get; private set; } = [];

    /// <summary>대본과 맞댄 한 줄("대본과 맞대는 중…" · "대본과 맞대지 못했다 — …") — 시험이 본다.</summary>
    internal string MatchText { get; private set; } = string.Empty;

    // 이전 코어의 두 단계 진단은 유지하고, 재생을 방해하지 않는 미사용 항목만 정보로 분리한다.
    private static bool IsInfo(Finding f) => f.Rule is CheckRule.NotCalled or CheckRule.UnusedEmojiPicture;
    private static string Level(Finding f) => IsInfo(f) ? "정보" : f.Severity == Severity.Wrong ? "오류" : "경고";
    private int IssueCount => _findings.Count(f => !IsInfo(f));
    private const string ImportAction = "누락 파일 가져오기…";
    private const string PictureAction = "이미지 보기";
    private const string SoundAction = "오디오 보기";
    internal const string MissingAction = "누락 정보";
    private Action<Finding>? _missingImage;
    private const string AddCharacterAction = "새 인물…";
    private bool _showUnused;
    private string _checkQuery = "";
    private int _checkFilter;

    private void RefreshCheckTab()
    {
        if (_tabs?.Items[3] is not TabItem check) return;
        check.Header = IssueCount > 0 ? $"점검 {IssueCount}" : "점검";
        check.Content = BuildCheckTab(_findings, MatchLine());
    }

    private Control BuildCheckTab(IReadOnlyList<Finding> findings, string matchLine)
    {
        MatchText = matchLine;
        int wrong = findings.Count(f => f.Severity == Severity.Wrong);
        int info = findings.Count(IsInfo);
        int look = findings.Count - wrong - info;
        CheckSummary = $"오류 {wrong} · 경고 {look} · 정보 {info}";
        FindingViews = findings.Select(f => new FindingView(Level(f), $"{DisplayKind(f)} {f.Name}", Reason(f), f.Where, ActionsOf(f))).ToList();
        var views = FindingViews;
        bool partial = _match is not { Matched: true, Problems.Count: 0 } || _library?.Problems.Count > 0;
        string scope = _matching ? "대본 검사 중" : partial ? "일부만 검사함" : "검사 완료";
        TextBlock badge = Caption(scope, 13);
        badge.Foreground = _matching ? AccentText : partial ? LookBrush : OkBrush;
        var header = new StackPanel { Spacing = 8, Margin = new Thickness(12, 14, 12, 12),
            Children = { Columns("*,Auto", Caption(CheckSummary, 17), badge), Hint(matchLine) } };
        var query = new TextBox { PlaceholderText = "리소스 · 경로 · 사유 검색", Text = _checkQuery, Name = "CheckQuery" };
        var filter = new ComboBox { ItemsSource = new[] { "전체", "오류", "경고", "정보" },
            SelectedIndex = _checkFilter, MinWidth = 110 };
        var count = Caption("");
        header.Children.Add(Columns("Auto,*,Auto", filter, query, count));
        var rows = new StackPanel { Spacing = 7, Margin = new Thickness(12, 0, 12, 16) };
        // 점검 결과가 많아도 묶음별로 최대 40행만 만든다. 원본 인덱스로 이동과 가져오기를 연결한다.
        Control Page(int[] indices)
        {
            int page = 0;
            var pageRows = new StackPanel { Spacing = 6 };
            var status = Caption("");
            var prev = ActionButton("이전");
            var next = ActionButton("다음");
            prev.Click += (_, _) => { page--; Fill(); };
            next.Click += (_, _) => { page++; Fill(); };
            var bar = Columns("*,Auto,Auto", status, prev, next);
            bar.IsVisible = indices.Length > 40;
            void Fill()
            {
                pageRows.Children.Clear();
                foreach (int index in indices.Skip(page * 40).Take(40))
                    pageRows.Children.Add(BuildFindingRow(findings[index], index));
                prev.IsEnabled = page > 0;
                next.IsEnabled = (page+1) * 40 < indices.Length;
                status.Text = $"{page+1} / {(indices.Length+39)/40} 페이지";
            }
            Fill();
            return Below(bar, pageRows);
        }
        var scroll = Scroll(rows);
        void Filter()
        {
            rows.Children.Clear();
            _checkFilter = filter.SelectedIndex;
            _checkQuery = query.Text?.Trim() ?? "";
            int[] matches = Enumerable.Range(0, findings.Count).Where(i =>
            {
                var view = views[i];
                return (_checkFilter <= 0 || view.Severity == filter.SelectedItem as string)
                    && $"{view.Title} {view.Why} {view.Where}".Contains(_checkQuery, StringComparison.OrdinalIgnoreCase);
            }).ToArray();
            count.Text = $"{matches.Length:N0}건";
            var issues = matches.Where(i => !IsInfo(findings[i])).ToArray();
            var unused = matches.Where(i => IsInfo(findings[i])).ToArray();
            if (issues.Length > 0) rows.Children.Add(Page(issues));
            else if (_checkFilter == 0 && _checkQuery.Length == 0)
                rows.Children.Add(Card(Caption(partial || _matching ? "검사한 범위에서 오류와 경고가 없습니다." : "오류와 경고가 없습니다.")));
            else if (unused.Length == 0) rows.Children.Add(Hint("조건에 맞는 항목이 없습니다."));
            if (unused.Length > 0)
            {
                var group = new Expander { Header = $"미사용 리소스  {unused.Length}",
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                group.Expanding += (_, _) => { _showUnused = true; group.Content ??= Page(unused); };
                group.Collapsing += (_, _) => _showUnused = false;
                if (_showUnused || _checkFilter == 3 || _checkQuery.Length > 0)
                {
                    group.Content = Page(unused);
                    group.IsExpanded = true;
                }
                rows.Children.Add(group);
            }
            scroll.Offset = default;
        }
        query.TextChanging += (_, _) => Filter();
        filter.SelectionChanged += (_, _) => Filter();
        Filter();
        return Below(header, scroll);
    }

    internal void Act(int index, string action)
    {
        if (index < 0 || index >= _findings.Count)
        {
            return;
        }

        Finding finding = _findings[index];

        if (!ActionsOf(finding).Contains(action)) return;
        switch (action)
        {
            case RevealAction when finding.Folder is { } folder:
                Reveal(folder);
                break;

            case CharacterAction when finding.Character is { } character:
                SelectTab(0);
                SelectCharacter(character);
                if (finding.Rule == CheckRule.CalledButMissing && finding.Folder != null && _standOutfit != null)
                {
                    string outfit = Path.GetFileName(finding.Folder.Path);
                    if (Items(_standOutfit).Contains(outfit)) ChooseStand(outfit);
                }
                if (finding.Rule == CheckRule.ExpressionSizeMismatch && finding.Folder is { } odd)
                {
                    string? folder = Path.GetFileName(Path.GetDirectoryName(odd.Path));
                    ChooseStand(folder?.ToLowerInvariant(), AssetLibrary.NormalizeExpressionCode(Path.GetFileNameWithoutExtension(odd.Path)));
                }
                break;

            case ImportAction:
                _ = ImportMissing(finding);
                break;

            case MissingAction:
                if (finding.MissingUse is { } use && AssetUsage.KindOf(use.Catalog) == UseKind.Sound)
                {
                    SelectTab(2);
                    ReleaseSound();
                    SoundKey = null;
                    HighlightSound();
                    _soundDetail.Content = MissingDetails(finding);
                }
                else
                {
                    SelectTab(1);
                    _missingImage?.Invoke(finding);
                }
                break;

            case PictureAction:
                SelectTab(1);
                _navigatePicture?.Invoke(finding.What == "이모지 그림" ? "이모지" : finding.What, finding.Name);
                break;

            case SoundAction:
                SelectTab(2);
                SelectSound(finding.Name);
                break;

            case AddCharacterAction:
                SelectTab(0);
                StartNewCharacter();
                SetNewCharacter(finding.Name, "a");
                break;

            case StoryToolsAction when finding.Scene is { } scene:
                OpenScene(scene, finding.Line);
                break;
        }
    }

    private void OpenScene(string scene, string? line)
    {
        if (_disposed || _library is null) return;
        if (_matching || !CurrentSnapshot())
        {
            SetStatus("사용처 미확인 · 새로 고침 후 다시 확인하세요.");
            return;
        }
        string story = Path.Combine(_library.Project, AssetProject.StoryFolder);
        string folder = Path.Combine(story, AssetProject.StagingFolder);
        if (!Directory.Exists(folder) || new DirectoryInfo(story).Attributes.HasFlag(FileAttributes.ReparsePoint)
            || new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            SetStatus("story/staging/ 연출 폴더가 없습니다.");
            return;
        }

#if K05_MODULE
        if (_openUsage != null)
        {
            if (_openUsage(scene, line) is { } reason) SetStatus(reason);
            return;
        }
#endif
        string lineNote = line is null ? string.Empty : $" — 줄 {line}";
        SetStatus(_outside.OpenStoryTools(folder, line) is { } problem ? problem : $"Story Tools로 전송 · {scene}{lineNote}");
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

        if (finding.Scene is not null)
        {
            actions.Add(StoryToolsAction);
        }

        if (finding.What is "배경" or "컷인 판" or "팝업" or "이모지 그림" or "효과음" or "배경 음악" or "목소리"
            && finding.Rule is CheckRule.CalledButMissing or CheckRule.MissingEmojiPicture) actions.Add(MissingAction);
        else if (finding.Rule is CheckRule.NotCalled or CheckRule.UnusedEmojiPicture)
        {
            if (finding.What is "배경" or "컷인 판" or "팝업" or "이모지 그림") actions.Add(PictureAction);
            if (finding.What == "소리") actions.Add(SoundAction);
        }
        if (finding is { Rule: CheckRule.CalledButMissing, What: "인물" }) actions.Add(AddCharacterAction);
        if (MissingKey(finding) != null) actions.Add(ImportAction);
        return actions;
    }

    private static string DisplayKind(Finding f) => f.What switch
    {
        "소리" => "오디오", "이모지 그림" => "이모지 이미지", _ => f.What
    };

    private static string Reason(Finding f) => f.Rule switch
    {
        CheckRule.NotCalled => "대본 사용처 없음",
        CheckRule.CalledButMissing when MissingKey(f) != null && f.What is "배경" or "컷인 판" or "팝업"
            => "이미지 파일 누락 · 재생 시 이미지가 표시되지 않습니다.",
        CheckRule.CalledButMissing when MissingKey(f) != null && f.What is "배경 음악" or "효과음" or "목소리"
            => "오디오 파일 누락 · 해당 구간이 무음으로 재생됩니다.",
        _ => f.Why
    };

    private Control MissingDetails(Finding f)
    {
        var warning = Caption("파일을 찾을 수 없음", 14);
        warning.Foreground = LookBrush;
        var panel = new StackPanel { Spacing = 12, Children = { warning, Caption(f.Name, 17) } };
        if (MissingKey(f) is { } key)
        {
            string path = f.What switch
            {
                "배경" => $"backgrounds/{key}.png",
                "컷인 판" => $"cutin-panels/{key}.png",
                "팝업" => $"popups/{key}.png",
                "이모지 그림" => $"emojis/{key}.png",
                _ => $"audio/{key}.wav"
            };
            panel.Children.Add(Caption("필요한 파일"));
            panel.Children.Add(new SelectableTextBlock { Text = $"assets/{path}", TextWrapping = TextWrapping.Wrap });
            var import = ActionButton(ImportAction, async () => await ImportMissing(f));
            import.Background = Active;
            panel.Children.Add(import);
        }
        if (f.MissingUse is { } use)
        {
            panel.Children.Add(Caption($"{use.Scene ?? AssetUsage.NoScene}  ·  {use.Command}"));
            panel.Children.Add(Hint(f.Where));
        }
        panel.Children.Add(Hint(Reason(f)));
        if (f.Scene is { } scene) panel.Children.Add(ActionButton(StoryToolsAction, () => OpenScene(scene, f.Line)));
        if (f.Folder is { } spot) panel.Children.Add(ActionButton("탐색기에서 보기", () => Reveal(spot)));
        panel.Children.Add(ActionButton("점검으로 돌아가기", () => SelectTab(3)));
        return panel;
    }

    private static string? MissingKey(Finding finding)
    {
        if (finding.Rule == CheckRule.MissingEmojiPicture) return finding.Name;
        if (finding.MissingUse is not { } use) return null;
        string key = finding.Name;
        return AssetUsage.KindOf(use.Catalog) switch
        {
            UseKind.Background or UseKind.CutInPanel or UseKind.Popup => key,
            UseKind.Sound when key.StartsWith("audio/", StringComparison.Ordinal) => key[6..],
            UseKind.Face when AssetLibrary.NormalizeExpressionCode(use.Name) is { Length: > 0 } code &&
                SafeOutfit(use.Pose ?? "a") => code,
            _ => null
        };

        static bool SafeOutfit(string value) => !value.Contains('/') && AssetIntake.NameProblem(value) == null;
    }

    private async Task ImportMissing(Finding finding)
    {
        if (_library is not { } library || MissingKey(finding) is not { } name) return;
        IntakeTarget? target = finding.What switch
        {
            "배경" => IntakeTarget.Pictures(library, IntakeKind.Background),
            "컷인 판" => IntakeTarget.Pictures(library, IntakeKind.CutInPanel),
            "팝업" => IntakeTarget.Pictures(library, IntakeKind.Popup),
            "이모지 그림" => IntakeTarget.Pictures(library, IntakeKind.Emoji),
            "표정" when library.Characters.FirstOrDefault(c => c.Key == finding.Character) is { } character
                => IntakeTarget.Outfit(character, finding.MissingUse?.Pose ?? "a"),
            "배경 음악" or "목소리" or "효과음" => IntakeTarget.Sounds(library),
            _ => null
        };
        if (target == null) return;
        var files = await PickFilesAsync($"{finding.What} · {name}", target.Kind == IntakeKind.Sound, multiple: false);
        if (files.Count == 0 || _library?.Project != library.Project) return;
        if (target.Kind == IntakeKind.Expression && finding.Character != null)
        {
            SelectTab(0);
            SelectCharacter(finding.Character);
        }
        CloseSheet();
        _intake = AssetIntake.Plan(target, files).WithName(0, name);
        ShowIntake();
    }

    private Control BuildFindingRow(Finding finding, int index)
    {
        IBrush brush = IsInfo(finding) ? AccentText : finding.Severity == Severity.Wrong ? WrongBrush : LookBrush;

        Border pill = new()
        {
            Width = 76,
            Padding = new Thickness(0, 3),
            CornerRadius = new CornerRadius(4),
            BorderBrush = brush,
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 1, 12, 0),
            Child = new TextBlock { Text = Level(finding), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = brush, HorizontalAlignment = HorizontalAlignment.Center },
        };

        StackPanel text = new()
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = $"{DisplayKind(finding)} {finding.Name}", FontSize = 13, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = Reason(finding), FontSize = 12, Opacity = 0.85, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = finding.Where, FontSize = 11, Opacity = 0.74, TextWrapping = TextWrapping.Wrap },
            },
        };

        if (ActionsOf(finding) is { Count: > 0 } actions)
        {
            WrapPanel buttons = new() { Margin = new Thickness(0, 4, 0, 0) };

            foreach (string action in actions)
            {
                Button button = ActionButton(action);
                button.Margin = new Thickness(0, 0, 6, 3);
                if (action == ImportAction) button.Background = Active;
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
