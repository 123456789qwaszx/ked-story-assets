using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Sa.Core;

namespace Sa.App;

/// <summary>
/// 독립 창과 Studio의 공통 본문(docs/PLAN.md §4) — 제목 표시줄(프로젝트 이름) · 머리(탐색기에서 보기 · 새로 고침 · 다른 프로젝트 열기) · 탭(인물 · 그림 · 소리 · 점검) · 알림 줄.
/// 단추의 이름은 하는 일이다(§8.4 F1) — 프로젝트를 고르는 것과 탐색기로 여는 것을 가른다. 재료는 탭의 칸에 끌어 놓거나 「넣기…」로 넣고,
/// 오른쪽 클릭 메뉴로 휴지통에 뺀다(N2 — <c>MainWindow.Intake.cs</c>). 탭마다 그 폴더로 가는 길도 둔다(F3).
///
/// 화면은 <see cref="AssetLibrary"/>가 훑은 재료와 <see cref="AssetChecks"/>가 낸 점검을 그린다. 쓰는 것은 인물 파일 · 요청 파일 · 넣은 재료 · 휴지통으로 보내기다(docs/PLAN.md §9.2).
/// 폴더가 진실이다 — 창이 쥔 것은 마지막으로 훑은 모습뿐이고, 폴더가 바뀌면 통째로 다시 훑고 다시 짓는다.
/// 대본과 맞대는 일(<see cref="IScriptQuery"/> — <c>st</c>를 부른다)은 뒤에서 돈다 — 창을 막지 않고, 답이 오면 점검을 다시 짓는다.
/// 탭마다의 모양은 맡은 일별 partial에 둔다 — <c>MainWindow.Characters.cs</c> · <c>MainWindow.Pictures.cs</c> · <c>MainWindow.Sounds.cs</c> · <c>MainWindow.Check.cs</c>.
/// </summary>
public sealed partial class AssetsView : UserControl, IDisposable
{
    private static readonly IBrush WrongBrush = new SolidColorBrush(Color.Parse("#FFB83B2C"));
    private static readonly IBrush LookBrush = new SolidColorBrush(Color.Parse("#FF925800"));
    private static readonly IBrush CardBrush = new SolidColorBrush(Color.Parse("#DFFFFFFF"));
    private static readonly IBrush LineBrush = SilverStyle.Line;

    private readonly TextBlock _status = new() { FontSize = SilverStyle.Detail, Foreground = SilverStyle.Muted, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _open = new() { Content = "프로젝트 열기…" };
    private readonly Button _reload = new() { Content = "새로 고침", Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _explore = new() { Content = "탐색기에서 보기", Margin = new Thickness(0, 0, 8, 0) };
    private readonly DockPanel _shell = new();
    private readonly ContentControl _body = new();

    private readonly IScriptQuery _scripts;
    private readonly IOutside _outside;

    private AssetLibrary? _library;
    private IReadOnlyList<Finding> _findings = [];
    private readonly Dictionary<string, (FolderSpot Spot, Button Button)> _places = [];
    private string _stamp = string.Empty;
    private ScriptMatch? _match;
    private bool _matching;
    private int _matchGeneration;
    private TabControl? _tabs;
    private int _tabIndex;

    /// <param name="startPath">열 것 — 프로젝트 폴더나 그 안의 아무 자리. 없으면 빈 창이다.</param>
    /// <param name="scripts">대본에 묻는 쪽 — 시험은 가짜를 준다(진짜 <c>st</c>를 부르지 않는다).</param>
    /// <param name="outside">탐색기 · Story Tools를 여는 쪽 — 시험은 가짜를 준다(프로세스를 켜지 않는다). 없으면 진짜.</param>
    internal AssetsView(string? startPath, IScriptQuery scripts, IOutside? outside = null)
    {
        _scripts = scripts;
        _outside = outside ?? new DesktopOutside(scripts as StScriptQuery ?? new StScriptQuery());
        var styles = new Uri("avares://KedStoryAssets/AssetsStyles.axaml");
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(styles) { Source = styles });
        FontFamily = new FontFamily("avares://KedStoryAssets/Fonts#Pretendard");
        FontSize = 13;
        Background = SilverStyle.Shell;
        Focusable = true;
        var shell = BuildShell();
        shell.SetValue(Avalonia.Controls.Documents.TextElement.ForegroundProperty, new SolidColorBrush(Color.Parse("#202429")));
        Content = new ThemeVariantScope { RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light, Child = shell };

        _open.Click += async (_, _) => await PickFolderAsync();
        _reload.Click += (_, _) => Reload();
        _explore.Click += (_, _) => ExploreProject();

        ToolTip.SetTip(_open, $"프로젝트 폴더({AssetProject.FileName}이 든 폴더)를 골라 연다 — 탐색기가 아니다");
        ToolTip.SetTip(_reload, "파일과 대본을 다시 검사합니다. 창으로 돌아오면 변경 사항을 자동으로 확인합니다.");
        ToolTip.SetTip(_explore, $"이 프로젝트 폴더를 탐색기로 연다 — 재료는 그 안의 {AssetProject.AssetsFolder} 폴더에 넣는다");

        InitCharacterEditing();
        InitWorkspace();
        _liveTimer.Tick += (_, _) => PumpStand();
        _soundTimer.Tick += (_, _) => Listen(p => p.Tick());

        Rebuild();

        if (startPath is not null)
        {
            OpenProject(startPath);
        }
    }

    protected override Type StyleKeyOverride => typeof(UserControl);
    internal string Title { get; private set; } = "Story Assets";
    internal event Action<string>? TitleChanged;

    /// <summary>알림 줄의 글 — 시험이 본다.</summary>
    internal string StatusText => _status.Text ?? string.Empty;

    /// <summary>머리의 단추들(오른쪽부터 — 열기 · 새로 고침 · 탐색기에서 보기)의 글과 누를 수 있는가 — 시험이 본다.</summary>
    internal IReadOnlyList<(string Text, bool Enabled)> HeaderButtons
        => [(_open.Content as string ?? string.Empty, _open.IsEnabled), (_reload.Content as string ?? string.Empty, _reload.IsEnabled), (_explore.Content as string ?? string.Empty, _explore.IsEnabled)];

    /// <summary>탭의 이름들("인물 2" · "그림 5" · "소리 4" · "점검 3") — 시험이 본다. 연 프로젝트가 없으면 빈다.</summary>
    internal IReadOnlyList<string> TabTitles
        => _tabs?.Items.OfType<TabItem>().Select(tab => tab.Header as string ?? string.Empty).ToList() ?? [];

    /// <summary>뒤에서 도는 맞대기 — 시험이 끝나기를 기다린다. 돌지 않으면 끝난 일이다.</summary>
    internal Task Matching { get; private set; } = Task.CompletedTask;

    /// <summary>고른 탭의 차례 — 시험이 본다.</summary>
    internal int SelectedTab => _tabs?.SelectedIndex ?? -1;

    // 상단 메뉴는 각 탭에서 마지막으로 사용한 보기를 유지한다.
    // 파일과 점검 결과로 이동할 때는 해당 편집 화면을 명시적으로 연다.
    internal void SelectTab(int index, bool secondary = false)
    {
        if (_tabs == null) return;
        if (index == 0 && _castOpen != secondary)
        {
            _castOpen = secondary;
            _showCharacterPage?.Invoke();
        }
        if (index == 2 && _voiceOpen != secondary)
        {
            _voiceOpen = secondary;
            _showAudioPage?.Invoke();
        }
        if (_tabs.SelectedIndex != index) _tabs.SelectedIndex = index;
        else UpdateWorkspace();
    }

    /// <summary>
    /// 그 자리가 든 프로젝트를 연다 — 폴더든 파일이든. 프로젝트 밖이면 까닭을 알림 줄에 적고 지금 것을 그대로 둔다.
    /// </summary>
    internal void OpenProject(string path)
    {
        if (AssetProject.Find(path) is not { } project)
        {
            SetStatus($"프로젝트가 아니다 — {AssetProject.FileName}이 든 폴더를 골라야 한다: {path}");
            return;
        }

        FlushCharacterEdit();
        _actionStatus = null;
        Load(project);
    }

    /// <summary>지금 프로젝트의 폴더를 다시 훑는다. <paramref name="action"/>은 방금 한 일(넣기 · 빼기) — 알림 줄에 남는다.</summary>
    internal void Reload(string? action = null)
    {
        _actionStatus = action;

        // 기다리던 고침을 먼저 쓴다 — 바깥에서 바뀌었으면 쓰지 않고 다시 읽는다.
        FlushCharacterEdit();

        if (_library is not null)
        {
            Load(_library.Project);
        }
    }

    /// <summary>폴더(재료 · 대본)가 바뀌었으면 다시 훑고 다시 맞댄다 — 창으로 돌아올 때 부른다. 시험도 부른다.</summary>
    internal void ReloadIfChanged()
    {
        if (_library is not null && AssetLibrary.StampOf(_library.Project) != _stamp)
        {
            Reload();
        }
    }

    // 폴더를 훑고 화면을 짓고, 뒤에서 대본과 맞대기를 건다. 같은 프로젝트를 다시 읽을 때는 앞서 맞댄 결과를 답이 올 때까지 쓴다
    // (방금 바꾼 재료가 대본과 어긋나는지가 곧바로 보인다) — 다른 프로젝트면 버린다.
    private void Load(string project)
    {
        if (_library?.Project != project)
        {
            SetLive(false);
            _castOpen = _voiceOpen = _missingVoices = false;
            _castQuery = _voiceQuery = _checkQuery = "";
            _checkFilter = 0;
            _showUnused = false;
            _match = null;
            _browser = null;
            _histories.Clear();
            LoadFavorites(project);
            _portraits.Clear();
            _selectedCharacter = _standBackground = _standBeside = null;
            _characterQuery = "";
            _pictures = new();
            SoundKey = null;
            _tabIndex = 0;
        }

        _library = AssetLibrary.Read(project);
        foreach (string key in _histories.Keys.ToList())
        {
            var c = _library.Characters.FirstOrDefault(c => c.Key == key);
            if (c == null || c.File.Text != _histories[key].Expected) _histories.Remove(key);
        }
        _stamp = AssetLibrary.StampOf(project);
        _matching = true;
        Check();
        StartMatching(project);
    }

    // 점검을 지금의 재료와 맞댄 결과로 다시 짓고 화면을 다시 그린다.
    private void Check()
    {
        if (_library is null)
        {
            return;
        }

        _findings = AssetChecks.Run(_library, _match);
        Rebuild();

        SetStatus(
            _actionStatus is { } action ? action
            : _library.Problems.Count > 0 ? string.Join(" · ", _library.Problems)
            : !_library.HasAssetsFolder ? $"이 프로젝트에는 {AssetProject.AssetsFolder}/ 폴더가 없다 — 재료를 넣으면 여기에 보인다"
            : $"인물 {_library.Characters.Count} · 그림 {_library.PictureCount} · 오디오 {_library.Sounds.Count} · 오류 및 경고 {IssueCount} · 정보 {_findings.Count - IssueCount}",
            showCompact: _actionStatus != null || _library.Problems.Count > 0 || !_library.HasAssetsFolder);
    }

    // 뒤에서 st에게 묻는다. 그 사이에 다시 걸면 앞의 답은 버린다(차례 번호).
    private void StartMatching(string project)
    {
        int generation = ++_matchGeneration;
        _matching = true;
        Matching = MatchAsync(project, generation);
    }

    private async Task MatchAsync(string project, int generation)
    {
        ScriptMatch match;

        try
        {
            match = await Task.Run(() => _scripts.Ask(project));
        }
        catch (Exception exception)
        {
            // 묻는 쪽은 던지지 않기로 했다 — 그래도 던지면 까닭으로 받는다. 폴더만 보는 점검은 그대로 선다.
            match = ScriptMatch.Failed($"st에게 묻다가 막혔다 — {exception.Message}");
        }

        if (generation != _matchGeneration || _library?.Project != project)
        {
            return;
        }

        FlushCharacterEdit();
        if (generation != _matchGeneration) return;
        _matching = false;
        if (match.Matched && !CurrentSnapshot())
            match = ScriptMatch.Failed("조회 중 파일이 변경되었습니다. 새로 고침을 눌러 주세요.");
        _match = match;
        _findings = AssetChecks.Run(_library, _match);
        RefreshCheckTab();
        _refreshReference?.Invoke();
        _refreshPictures?.Invoke();
        _refreshSounds?.Invoke();
        if (IsCompact) _browser?.MatchFinished();
        _refreshVoices?.Invoke();
        _refreshFinder?.Invoke();
        if (_actionStatus == null && _status.Text?.StartsWith("인물 ") == true)
            SetStatus($"인물 {_library.Characters.Count} · 그림 {_library.PictureCount} · 오디오 {_library.Sounds.Count} · 오류 및 경고 {IssueCount} · 정보 {_findings.Count - IssueCount}", showCompact: false);
    }

    // 머리와 몸을 지금의 모습으로 다시 짓는다 — 고른 탭과 고른 인물은 지킨다.
    private void Rebuild()
    {
        HideFinder();
        _compactButton.IsEnabled = _library != null;
        _reload.IsEnabled = _library is not null;
        _explore.IsEnabled = _library is not null;

        // 연 프로젝트가 있으면 「다른」 프로젝트다 — 없으면 그냥 연다.
        _open.Content = _library is null ? "프로젝트 열기…" : "다른 프로젝트 열기…";
        _places.Clear();
        _dropZones.Clear();
        _removables.Clear();

        if (_library is null)
        {
            Title = "Story Assets";
            TitleChanged?.Invoke(Title);
            _tabs = null;
            _body.Content = BuildWelcome();
            UpdateWorkspace();
            return;
        }

        Title = $"Story Assets — {_library.Name}";
        TitleChanged?.Invoke(Title);
        ToolTip.SetTip(_explore, $"탐색기에서 프로젝트 열기\n{_library.Project}");
        _refreshVoices = null;

        TabControl tabs = new() { Classes = { "workspace" } };
        tabs.Items.Add(new TabItem { Header = $"인물 {_library.Characters.Count}", Content = BuildCharactersTab(_library) });
        AssetUsage? usage = AssetUsage.Of(_match);
        tabs.Items.Add(new TabItem { Header = $"그림 {_library.PictureCount}", Content = BuildPicturesTab(_library, usage) });
        tabs.Items.Add(new TabItem { Header = $"오디오 {_library.Sounds.Count}", Content = BuildSoundsTab(_library, usage) });
        tabs.Items.Add(new TabItem { Header = IssueCount > 0 ? $"점검 {IssueCount}" : "점검", Content = BuildCheckTab(_findings, MatchLine()) });
        tabs.SelectedIndex = Math.Clamp(_tabIndex, 0, tabs.Items.Count - 1);

        // 탭 안의 목록에서 고르는 것도 이 이벤트로 올라온다 — 어느 쪽이든 지금 고른 탭을 적어 두면 된다.
        tabs.SelectionChanged += (_, _) =>
        {
            if (_tabIndex == tabs.SelectedIndex) return;
            _tabIndex = tabs.SelectedIndex;
            UpdateWorkspace();
            if (_tabIndex == 2 && !_voiceOpen) SelectSound(SoundKey, reveal: false);
            else ReleaseSound();
        };

        _tabs = tabs;
        _body.Content = tabs;
        UpdateWorkspace();
        if (IsCompact)
        {
            _browser ??= new CompactBrowser(this);
            _compactHost.Content = _browser.Root;
            _browser.Enter(_library);
        }
    }

    private Control BuildShell()
    {
        var header = SilverHeader();
        Border statusBar = new()
        {
            Padding = new Thickness(14, 2),
            BorderThickness = new Thickness(0, 1, 0, 0),
            BorderBrush = LineBrush,
            Child = Columns("*,Auto,Auto", _status, _paneTools, _compactButton),
        };

        var shell = _shell;
        var title = new Border { Child = header, BorderBrush = LineBrush, BorderThickness = new Thickness(0, 0, 0, 1) };
        DockPanel.SetDock(title, Dock.Top);
        DockPanel.SetDock(statusBar, Dock.Bottom);
        shell.Children.Add(title);
        shell.Children.Add(statusBar);
        shell.Children.Add(_body);

        // 넣기 · 새 인물 · 빼기의 확인은 창 위에 덮는 한 장이다(MainWindow.Intake.cs).
        return new Panel { Children = { shell, _compactHost, _finder, _sheet } };
    }

    private Button WelcomeButton()
    {
        var open = ActionButton("프로젝트 열기…", async () => await PickFolderAsync());
        open.Classes.Add("primary");
        open.Padding = new Thickness(28, 10);
        open.HorizontalAlignment = HorizontalAlignment.Center;
        open.Margin = new Thickness(0, 16, 0, 12);
        return open;
    }

    private Control BuildWelcome() => new StackPanel
    {
        Spacing = 6,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            Silver.SilverUi.Icon("Brand", 58),
            WelcomeButton(),
            Hint($"「프로젝트 열기…」에서 {AssetProject.FileName}이 있는 폴더를 선택하세요. 런처에서 열면 해당 프로젝트의 인물, 이미지, 오디오가 표시됩니다."),
        },
    };

    /// <summary>
    /// 「다른 프로젝트 열기…」의 창이 처음 보일 자리 — 지금 프로젝트의 위 폴더(곁의 프로젝트를 고르기 쉽게). 연 프로젝트가 없으면 <c>null</c>(운영체제가 정한다).
    /// 처음 자리를 주지 않으면 운영체제가 마지막에 본 아무 자리를 연다(§8.4 F2).
    /// </summary>
    internal string? PickerStart => _library is null ? null : Path.GetDirectoryName(_library.Project);

    /// <summary>탐색기로 연다 — 점검 줄 · 탭의 단추 · 작은 그림이 함께 쓴다. 한 일이나 못 한 까닭을 알림 줄에 적는다.</summary>
    internal void Reveal(FolderSpot spot)
    {
        string where = _library is null ? spot.Path : AssetProject.Relative(_library.Project, spot.Path);
        SetStatus(_outside.Reveal(spot) is { } problem ? problem : $"탐색기에서 열었다 — {(where == "." ? _library?.Name : where)}");
    }

    /// <summary>「탐색기에서 보기」 — 지금 프로젝트 폴더.</summary>
    internal void ExploreProject()
    {
        if (_library is not null)
        {
            Reveal(new FolderSpot(_library.Project, Select: false));
        }
    }

    /// <summary>탭 안의 「탐색기에서 보기」가 여는 자리 — 단추의 이름(「인물」 · 「그림 배경」 · 「소리」 · 「고른 인물」)마다. 시험이 본다.</summary>
    internal IReadOnlyDictionary<string, FolderSpot> Places => _places.ToDictionary(place => place.Key, place => place.Value.Spot);

    /// <summary>그 이름의 「탐색기에서 보기」를 누른다 — 시험이 쓴다.</summary>
    internal void PressPlace(string name) => _places[name].Button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    // 「탐색기에서 보기」 단추 하나 — 그 폴더(재료를 넣을 자리 — 아직 없으면 있는 위 폴더가 열린다). 탭을 다시 지으면 새로 붙는다.
    private Button PlaceButton(string name, string folder)
    {
        FolderSpot spot = new(folder, Select: false);
        Button button = ActionButton("탐색기에서 보기");
        button.Click += (_, _) => Reveal(spot);
        _places[name] = (spot, button);
        return button;
    }

    // 프로젝트의 assets/ 아래 그 폴더.
    private string AssetsPath(params string[] parts) => Path.Combine([_library!.Project, AssetProject.AssetsFolder, .. parts]);

    // 탭 머리의 안내 — 넣고 바꾸는 법(이 판은 보기만 한다 — 탐색기로 한다)과 그 폴더로 가는 단추.
    private static Control Guide(string text, Button? place = null)
    {
        DockPanel panel = new() { Margin = new Thickness(16, 10, 12, 0) };

        if (place is not null)
        {
            DockPanel.SetDock(place, Dock.Right);
            place.Margin = new Thickness(12, 0, 0, 0);
            panel.Children.Add(place);
        }

        panel.Children.Add(Hint(text));
        return panel;
    }

    private async Task PickFolderAsync()
    {
        if (!_open.IsVisible || _owner is not { } owner) return;
        IStorageFolder? start = PickerStart is { } folder ? await owner.StorageProvider.TryGetFolderFromPathAsync(folder) : null;

        IReadOnlyList<IStorageFolder> folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "다른 프로젝트 폴더",
            AllowMultiple = false,
            SuggestedStartLocation = start,
        });

        if (_owner == owner && folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
        {
            OpenProject(path);
        }
    }

    // 점검 탭의 맞대기 한 줄 — 맞대는 중이면 그렇다고, 아니면 맞댄 결과(st가 읽지 못한 대본도 함께).
    private string MatchLine()
    {
        if (_matching)
        {
            return ScriptMatch.MatchingText;
        }

        if (_match is null)
        {
            return string.Empty;
        }

        string problems = string.Concat(_match.Problems.Select(problem => $"\n대본 읽기 실패 · {problem.File} · {problem.Why}"));
        return _match.Describe() + problems;
    }

    private void SetStatus(string text, bool showCompact = true)
    {
        if (IsCompact && showCompact) _browser?.Message(text);
        _status.Text = text;
        ToolTip.SetTip(_status, text);
    }

    // 흐린 글 한 줄 — 빈 자리의 안내와 덧붙이는 말에 쓴다.
    private static TextBlock Hint(string text) => new() { Text = text, FontSize = SilverStyle.Detail, Foreground = SilverStyle.Muted, TextWrapping = TextWrapping.Wrap };

    private static Border Card(Control child) => new()
    {
        Background = CardBrush,
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(12, 10),
        Child = child,
    };
}
