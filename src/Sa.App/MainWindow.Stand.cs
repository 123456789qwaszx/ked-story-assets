using Avalonia;
using Avalonia.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>「플레이어에 세워 보기」 칸의 모습 — 시험이 본다. 고른 것이 없는 칸(빈 배경 · 혼자)은 <c>null</c>이다.</summary>
internal sealed record StandView(
    IReadOnlyList<string> Outfits,
    IReadOnlyList<string> Expressions,
    IReadOnlyList<string> Backgrounds,
    IReadOnlyList<string> Besides,
    string? Outfit,
    string? Expression,
    string? Background,
    string? Beside);

// 인물 탭의 「플레이어에 세워 보기」(M2b — docs/PLAN.md §4.4 · §8.7) — 고른 인물 · 옷 · 표정을 켜 둔 플레이어의 배경 앞에 세운다.
// 무대는 플레이어가 보인다(§2의 2) — 이 칸은 무엇을 세울지 고르고 플레이어에 말할 뿐이다(PlayerLink).
// 세워 둔 뒤 위의 값을 고치면 곧 인물 파일에 쓰고, 플레이어가 그것을 다시 읽어 다시 세운다.
// 배경과 곁에 세울 인물(A9 — 키를 견준다)은 다른 인물을 골라도 지킨다. 옷 · 표정은 인물마다 첫 것에서 시작한다.
public sealed partial class AssetsView
{
    private Version? StandPlayerVersion()
    {
#if K05_MODULE
        if (_playerPort != null) return _playerPort.Inspect().BuiltInVersion;
#endif
        return PlayerLink.InstalledVersion(_outside);
    }

    private const string NoBackground = "(빈 배경)";
    private const string Alone = "(혼자)";

    private string? _standBackground;
    private string? _standBeside;

    private bool _changingOutfit;
    private ComboBox? _standOutfit;
    private ComboBox? _standExpression;
    private ComboBox? _standBackgroundBox;
    private ComboBox? _standBesideBox;
    private Button? _standButton;

    /// <summary>세워 보기 칸 — 시험이 본다. 고른 인물이 없으면 <c>null</c>.</summary>
    internal StandView? Stand => _standOutfit is null || _standExpression is null || _standBackgroundBox is null || _standBesideBox is null
        ? null
        : new StandView(
            Items(_standOutfit),
            Items(_standExpression),
            Items(_standBackgroundBox).Skip(1).ToList(),
            Items(_standBesideBox).Skip(1).ToList(),
            _standOutfit.SelectedItem as string,
            _standExpression.SelectedItem as string,
            _standBackground,
            _standBeside);

    /// <summary>세워 볼 것을 고른다 — 시험이 쓴다. <c>null</c>인 칸은 그대로 둔다. 빈 배경 · 혼자는 빈 글(<c>""</c>)로 고른다.</summary>
    internal void ChooseStand(string? outfit = null, string? expression = null, string? background = null, string? beside = null)
    {
        if (outfit is not null)
        {
            _standOutfit!.SelectedItem = outfit;
        }

        if (expression is not null)
        {
            _standExpression!.SelectedItem = expression;
        }

        if (background is not null)
        {
            _standBackgroundBox!.SelectedItem = background.Length == 0 ? NoBackground : background;
        }

        if (beside is not null)
        {
            _standBesideBox!.SelectedItem = beside.Length == 0 ? Alone : beside;
        }
    }

    /// <summary>「플레이어에 세워 보기」를 누른다 — 시험이 쓴다.</summary>
    internal void PressStand() => _standButton?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static List<string> Items(ComboBox box) => box.Items.OfType<string>().ToList();

    private Control BuildStand(Character character)
    {
        AssetLibrary library = _library!;

        ComboBox outfitBox = new() { Name = "StandOutfit", MinWidth = 70, ItemsSource = character.Outfits.Select(outfit => outfit.Key).ToList() };
        ComboBox expressionBox = new() { Name = "StandExpression", MinWidth = 70 };

        List<string> backgrounds = [NoBackground, .. library.Backgrounds.Select(picture => picture.Key)];
        ComboBox backgroundBox = new() { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = backgrounds };

        List<string> besides = [Alone, .. library.Characters.Select(other => other.Key).Where(key => key != character.Key)];
        ComboBox besideBox = new() { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = besides };

        // 다른 의상에 같은 번호가 있으면 고른 표정을 유지한다.
        void ShowExpressions()
        {
            Outfit? outfit = character.Outfits.FirstOrDefault(o => o.Key == outfitBox.SelectedItem as string);
            List<string> codes = outfit?.Expressions.Select(expression => expression.Code).ToList() ?? [];
            string? previous = expressionBox.SelectedItem as string;
            _changingOutfit = true;
            try
            {
                expressionBox.ItemsSource = codes;
                expressionBox.SelectedItem = previous != null && codes.Contains(previous) ? previous : codes.FirstOrDefault();
                if (previous != null && !codes.Contains(previous))
                    SetStatus($"의상 {outfit?.Key}에는 {previous}번이 없습니다. {expressionBox.SelectedItem}번을 표시합니다.");
            }
            finally { _changingOutfit = false; }
        }

        outfitBox.SelectionChanged += (_, _) => ShowExpressions();
        outfitBox.SelectedItem = character.Outfits.FirstOrDefault()?.Key;
        ShowExpressions();

        // 배경 · 곁에 세울 인물은 지킨다 — 없어졌으면 빈 배경 · 혼자.
        backgroundBox.SelectedItem = _standBackground is { } kept && backgrounds.Contains(kept) ? kept : NoBackground;
        besideBox.SelectedItem = _standBeside is { } friend && besides.Contains(friend) ? friend : Alone;
        backgroundBox.SelectionChanged += (_, _) => _standBackground = backgroundBox.SelectedItem as string is { } key && key != NoBackground ? key : null;
        besideBox.SelectionChanged += (_, _) => _standBeside = besideBox.SelectedItem as string is { } key && key != Alone ? key : null;
        _standBackground = backgroundBox.SelectedItem as string is { } b && b != NoBackground ? b : null;
        _standBeside = besideBox.SelectedItem as string is { } s && s != Alone ? s : null;

        Button button = new() { Name = "StandPlayer", Content = "Player에서 확인", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = character.Outfits.Count > 0 };
        ToolTip.SetTip(button,
            "켜 둔 플레이어의 무대에 이 인물을 세운다 — 꺼져 있으면 켠다(플레이어 0.4부터). 세워 둔 동안 위의 값을 고치면 플레이어가 다시 세운다. " +
            "세워 보기는 플레이어의 이어하기 저장을 덮지 않는다");
        button.Click += (_, _) => StandInPlayer(character.Key);

        _standOutfit = outfitBox;
        _standExpression = expressionBox;
        _standBackgroundBox = backgroundBox;
        _standBesideBox = besideBox;
        _standButton = button;
        var live = new CheckBox { Content = "실시간 연결", IsChecked = _live, IsEnabled = button.IsEnabled };
        _liveBox = live;
        live.IsCheckedChanged += (_, _) => SetLive(live.IsChecked == true);
        backgroundBox.SelectionChanged += (_, _) => { QueueStand(); _updatePlacement?.Invoke(); };
        besideBox.SelectionChanged += (_, _) => QueueStand();
        button.IsEnabled &= !_live;
#if K05_MODULE
        UpdateStandAccess();
#endif

        button.Classes.Add("primary");
        button.Height = 36;
        var scene = new Border { ClipToBounds = true, Height = 64 };
        void Scene()
        {
            var bg = library.Backgrounds.FirstOrDefault(b => b.Key == _standBackground);
            scene.IsVisible = bg != null;
            if (bg == null) { scene.Child = null; return; }
            var image = Thumbnails.Create(bg.File, 320, 64, 640);
            image.Stretch = Stretch.UniformToFill;
            scene.Child = image;
        }
        backgroundBox.SelectionChanged += (_, _) => Scene();
        Scene();
        return new StackPanel
        {
            Spacing = 7, Children =
            {
                Caption("무대 미리보기", 14), scene,
                Columns("76,*", FieldLabel("배경"), backgroundBox),
                Columns("76,*", FieldLabel("비교 인물"), besideBox),
                Columns("Auto,*", live, button)
            }
        };
    }

    private readonly DispatcherTimer _liveTimer = new() { Interval = TimeSpan.FromMilliseconds(150) };
    private CheckBox? _liveBox;
    private bool _live, _connected, _pendingStand;
    private long _deadline;
    private DateTime _requestTime, _sendAfter;

    internal void SetLive(bool enabled)
    {
        if (enabled == _live) return;
        _live = enabled;
        _pendingStand = false;
        _liveTimer.Stop();
        if (_liveBox != null) _liveBox.IsChecked = enabled;
        if (_standButton != null) _standButton.IsEnabled = !enabled && _liveBox?.IsEnabled == true;
        if (!enabled || _library == null || CharacterDetail == null) return;
        if (!ReadRequestTime(_library.Project, out _requestTime)) return;
        // Player는 읽은 파일을 보관한다. 연결 직전의 요청은 한 번의 감시 주기를 보장한다.
        _sendAfter = _requestTime > DateTime.UtcNow.AddMilliseconds(-600) ? DateTime.UtcNow.AddMilliseconds(600) : DateTime.MinValue;
        _connected = PlayerLink.IsRunning(_library.Project);
        _deadline = Environment.TickCount64 + 20000;
        if (_connected)
        {
            if (StandPlayerVersion() is { } version && version < PlayerLink.StandSince)
            {
                SetStatus("실시간 연결에는 Player 0.4 이상이 필요합니다.");
                SetLive(false);
                return;
            }
            QueueStand();
            PumpStand();
        }
        else if (!StandInPlayer(CharacterDetail.Key)) SetLive(false);
        if (_live) _liveTimer.Start();
    }

    private bool ReadRequestTime(string project, out DateTime time)
    {
        try
        {
            time = PlayerLink.RequestTime(project);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            time = default;
            SetLive(false);
            SetStatus(e.Message);
            return false;
        }
    }

    private void QueueStand()
    {
        if (!_live) return;
        _pendingStand = true;
        _liveTimer.Stop();
        _liveTimer.Start();
    }

    internal void PumpStand()
    {
        if (!_live || _library == null) return;
        var project = _library.Project;
        if (!PlayerLink.IsRunning(project))
        {
            if (!_connected && Environment.TickCount64 < _deadline) return;
            SetLive(false);
            SetStatus("Player 연결이 종료되었습니다.");
            return;
        }
        _connected = true;
        if (!ReadRequestTime(project, out DateTime time)) return;
        if (time != _requestTime)
        {
            SetLive(false);
            SetStatus("Player 요청이 변경되어 실시간 연결을 해제했습니다.");
            return;
        }
        if (!_pendingStand || CharacterDetail == null || DateTime.UtcNow < _sendAfter) return;
        if (!StandInPlayer(CharacterDetail.Key, live: true)) SetLive(false);
        _pendingStand = false;
    }

    private bool StandInPlayer(string character, bool live = false)
    {
        if (_library is not { } library)
        {
            return false;
        }

        // 기다리던 고침을 먼저 쓴다 — 플레이어가 읽을 값은 지금 칸의 값이어야 한다. 못 썼으면 그 까닭이 알림 줄에 남는다.
        if (FlushCharacterEdit() is CharacterWriteOutcome outcome and not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same))
        {
            return false;
        }

        StandRequest request = new(
            new StandFigure(character, _standOutfit?.SelectedItem as string, _standExpression?.SelectedItem as string),
            _standBackground,
            _standBeside is { } beside ? new StandFigure(beside) : null);

#if K05_MODULE
        if (_playerPort != null)
        {
            var reply = _playerPort.Send(new Ked.Studio.Contract.Stand(character, request.Figure.Outfit,
                request.Figure.Expression, request.Background, request.Beside?.Character, live ? _requestTime : null));
            if (live && reply.Ok && !ReadRequestTime(library.Project, out _requestTime)) return false;
            SetStatus(reply.Message);
            return reply.Ok;
        }
#endif
        if (live)
        {
            string? problem = PlayerLink.SendLive(library.Project, request, _requestTime);
            if (problem == null && !ReadRequestTime(library.Project, out _requestTime)) return false;
            SetStatus(problem ?? $"Player에 전송 · {request.Describe()}");
            return problem == null;
        }
        var result = PlayerLink.Stand(library.Project, request, _outside);
        SetStatus(result.Message);
        return result.Done;
    }
}
