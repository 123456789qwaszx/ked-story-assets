using Avalonia.Controls;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private AssetOrigin? _origins;
    private Action? _refreshFaceOrigin;
    private readonly HashSet<Task> _originTasks = [];
    private readonly SemaphoreSlim _originWorkers = new(2);
    internal Task ReadingOrigins => Task.WhenAll(_originTasks);

    private TextBlock OriginInfo(string file, bool compact = false, bool replacing = false)
    {
        string project = _library!.Project;
        if (_origins?.Project != project) _origins = new AssetOrigin(project);
        var index = _origins;
        var label = new TextBlock
        {
            Name = "OriginInfo", FontSize = replacing ? 11 : 12, TextWrapping = TextWrapping.Wrap,
            MaxLines = compact ? 3 : 0, TextTrimming = TextTrimming.CharacterEllipsis
        };
        CancellationTokenSource? reading = null;
        label.AttachedToVisualTree += async (_, _) =>
        {
            reading = new CancellationTokenSource();
            using var request = reading;
            label.Text = "출처 확인 중…";
            ToolTip.SetTip(label, null);
            var task = Inspect(request.Token);
            _originTasks.Add(task);
            try { await task; }
            finally
            {
                _originTasks.Remove(task);
                if (reading == request) reading = null;
            }
        };
        label.DetachedFromVisualTree += (_, _) => reading?.Cancel();
        return label;

        async Task Inspect(CancellationToken token)
        {
            OriginResult result;
            try
            {
                await _originWorkers.WaitAsync(token);
                try { result = await Task.Run(() => index.Inspect(file, token), token); }
                finally { _originWorkers.Release(); }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            if (token.IsCancellationRequested || _origins != index) return;
            if (!replacing && compact == IsCompact && file.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                Thumbnails.Verify(file, result.Selected.Sha256);
            label.Text = OriginText(result, compact);
            ToolTip.SetTip(label, OriginText(result, false) + ((result.Problem ?? result.Selected.Problem) is { } why
                ? "\n" + why : ""));
        }
    }

    internal static string OriginText(OriginResult result, bool compact = false)
    {
        string history = result.Record switch
        {
            OriginRecord.Invalid => "기록 오류",
            OriginRecord.Absent => "출처 미기록",
            OriginRecord.NoTerms => "조건 미기록",
            _ when compact => result.Source!.Creator + " · " + result.Source.Title,
            _ => $"{result.Source!.Creator} · {result.Source.Title} · {result.Source.Terms}"
        };
        if (compact && history.Length > 16)
            history = char.IsHighSurrogate(history[15])
                ? history[..15] + "…" : history[..16] + "…";
        string state = result.Selected.State switch
        {
            OriginState.Same => "원본 일치",
            OriginState.Changed => "변경됨 · 이용 조건 재확인",
            OriginState.Added => "추가됨 · 이용 조건 별도 확인",
            OriginState.Missing => "누락",
            _ => result.HasBaseline || result.Record == OriginRecord.Invalid ? "비교 불가" : "기준 없음"
        };
        var summary = new List<string>();
        if (result.HasBaseline && result.Selected.Path.StartsWith("assets/portraits/", StringComparison.Ordinal))
        {
            foreach (var (status, word) in new[] { (OriginState.Changed, "변경"), (OriginState.Added, "추가"),
                (OriginState.Missing, "누락"), (OriginState.Unknown, "미확인") })
            {
                int count = result.Files.Count(f => f.Role == OriginRole.Media && f.State == status);
                if (count > 0) summary.Add((summary.Count == 0 ? "이미지 " : "") + $"{count}개 {word}");
            }
            var settings = result.Files.FirstOrDefault(f => f.Role == OriginRole.Settings);
            if (settings != null && settings.State != OriginState.Same)
                summary.Add("설정 " + (settings.State switch
                {
                    OriginState.Changed => "변경", OriginState.Added => "추가", OriginState.Missing => "누락", _ => "미확인"
                }));
            if (result.Problem != null) summary.Add("일부 미확인");
        }
        return $"가져올 때 기록 · {history}\n현재 파일 · {state}" +
            (summary.Count == 0 ? "" : "\n" + string.Join(" · ", summary));
    }
}
