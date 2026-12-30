using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    // The host owns the only material list. This mode creates just the transient sheets.
    public static AssetsView ForShelf(string project, IScriptQuery scripts, IOutside? outside = null)
    {
        if (!File.Exists(Path.Combine(project, AssetProject.FileName)))
            throw new DirectoryNotFoundException("작품 폴더를 다시 확인하세요.");
        return new AssetsView(project, scripts, outside, shelf: true);
    }

    public event Action<string>? ShelfMessage;
    public event Action<string>? ShelfSelected;
    public event Action<string>? ShelfChanged;
    private bool _pickingShelf;
    private AssetTarget? _shelfTarget;

    private void OverlayChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsVisibleProperty) IsVisible = _sheet.IsVisible || _finder.IsVisible;
    }

    private bool Ready(bool writing = false)
    {
        if (_browser != null || _disposed || HasPendingAction || _owner == null) return false;
        if (writing && IntakeLocked)
        {
            SetStatus("완본 편집을 종료한 뒤 소재를 추가하거나 교체하세요.");
            return false;
        }
        ReloadIfChanged();
        return _library != null;
    }

    private AssetTarget? Resolve(string file)
    {
        _shelfTarget = AssetBrowser.FindTarget(_library!, file);
        if (_shelfTarget == null) SetStatus("목록에서 파일을 찾지 못했습니다. 다시 읽기를 눌러 주세요.");
        return _shelfTarget;
    }

    public void SearchShelf()
    {
        if (Ready()) ShowFinder();
    }

    public async Task AddFromShelf(IntakeKind kind, IReadOnlyList<string>? files = null)
    {
        if (!Ready(writing: true) || kind == IntakeKind.Expression) return;
        _pickingShelf = true;
        try
        {
            bool sound = kind == IntakeKind.Sound;
            files ??= await PickFilesAsync(sound ? "추가할 WAV 선택" : "추가할 PNG 선택", sound);
        }
        finally { _pickingShelf = false; }
        if (files.Count == 0 || !Ready(writing: true)) return;
        var target = kind == IntakeKind.Sound ? IntakeTarget.Sounds(_library!) : IntakeTarget.Pictures(_library!, kind);
        ShowIntake(AssetIntake.Plan(target, files));
    }

    public async Task ReplaceFromShelf(string file, IReadOnlyList<string>? files = null)
    {
        if (!Ready(writing: true) || Resolve(file) is not { } selected) return;
        if (files == null) await ReplaceAsset();
        else PrepareReplacement(selected, files);
    }

    private void FinishShelfIntake(IntakePlan plan, IntakeResult result, bool replacing)
    {
        if (result.Placed.FirstOrDefault()?.Destination is { } destination)
        {
            Reload();
            ShelfChanged?.Invoke(destination);
        }
        SetStatus(replacing && result.Placed.Count == 1 ? "교체 완료 · 게임에서 장면을 다시 재생해 확인하세요."
            : result.Describe(plan.Target.Label));
        if (!replacing && result.Failed.Count > 0)
            RetryIntake(plan.Target.Kind, result);
    }

    private void RetryIntake(IntakeKind kind, IntakeResult result)
    {
        if (_library == null || _disposed || IntakeLocked || HasPendingAction) return;
        var current = AssetLibrary.Read(_library.Project);
        var target = kind == IntakeKind.Sound ? IntakeTarget.Sounds(current) : IntakeTarget.Pictures(current, kind);
        var plan = AssetIntake.Plan(target, result.Failed.Select(f => f.Item.Source));
        var errors = result.Failed.ToDictionary(f => f.Item.Source);
        for (int i = 0; i < plan.Sources.Count; i++)
            plan = plan.WithName(i, errors[plan.Sources[i]].Item.Name);
        ShowIntake(plan, errors.ToDictionary(e => e.Key, e => e.Value.Why));
    }

    public void InspectShelf(string? file = null)
    {
        if (!Ready()) return;
        if (file == null) Reload();
        var target = file == null ? null : Resolve(file);
        if (file != null && target == null) return;
        var close = ActionButton("닫기", CloseSheet);
        close.Name = "CloseInspection";
        var head = Columns("*,Auto", SheetTitle(target == null ? "프로젝트 소재 점검" : "출처와 저장본 사용처"), close);
        head.Margin = new Thickness(0, 0, 0, 10);
        var body = new StackPanel { Spacing = 10 };
        if (target != null)
        {
            body.Children.Add(Hint(AssetProject.Relative(_library!.Project, target.Path)));
            var origin = OriginInfo(target.Path);
            origin.MaxLines = 0;
            body.Children.Add(origin);
            body.Children.Add(Caption("저장된 대본 · 템플릿 · 이모지", 13));
        }
        var report = new ContentControl();
        body.Children.Add(report);
        void Render() => report.Content = target != null ? ReferenceList(target) : ShelfReport();
        Render();
        _sheet.Child = new Border
        {
            Name = "ShelfInspection", Background = SheetBrush, Padding = new Thickness(16),
            CornerRadius = new CornerRadius(8), MaxWidth = 550, MaxHeight = 530,
            VerticalAlignment = VerticalAlignment.Center, Child = Below(head, Scroll(body))
        };
        _sheet.IsVisible = true;
        close.Focus();
        if (_matching) _ = FinishReport(_sheet.Child);

        async Task FinishReport(Control panel)
        {
            await Matching;
            if (!_disposed && _sheet.Child == panel) Render();
        }
    }

    private Control ShelfReport()
    {
        var library = _library!;
        var rows = new StackPanel { Spacing = 6 };
        rows.Children.Add(Hint($"소재 {Results(library).Count()}개 · 저장된 대본과 템플릿, 이모지를 확인합니다."));
        if (_matching) { rows.Children.Add(Hint("사용처 검사 중…")); return rows; }
        var problems = new HashSet<string>(library.Problems);
        if (_match is { Matched: true } match)
        {
            rows.Children.Add(Hint($"저장본 참조 {match.Uses.Count}곳"));
            foreach (var problem in match.Problems)
                problems.Add(problem.File == "assets" ? problem.Why : $"{problem.File} · {problem.Why}");
        }
        else problems.Add(_match?.Why ?? "저장본 사용처 미확인");
        foreach (var stray in library.Strays)
        {
            string why = stray.Reason ?? (stray.Kind switch
            {
                StrayKind.NotPng => "PNG 형식이 아닙니다.",
                StrayKind.NotWav => "WAV 형식이 아닙니다.",
                StrayKind.OutsidePortraitLayout => "인물과 의상 폴더를 확인하세요.",
                StrayKind.BadExpressionName => "표정 번호를 확인하세요.",
                _ => "자료를 읽을 수 없습니다."
            });
            problems.Add($"{AssetProject.Relative(library.Project, stray.File)} · {why}");
        }
        rows.Children.Add(Caption(problems.Count == 0 ? "발견한 문제 없음" : $"확인 필요 {problems.Count}건"));
        foreach (var problem in problems) rows.Children.Add(Hint(problem));
        return rows;
    }
}
