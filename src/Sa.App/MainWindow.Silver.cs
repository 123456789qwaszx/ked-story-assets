using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.App.Silver;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow
{
    private readonly ContentControl _catalog = new() { IsVisible = false };
    private readonly Border _finder = new() { IsVisible = false, Background = ScrimBrush };
    private readonly List<(Button Button, TextBlock Label, Control Mark)> _sections = [];
    private bool _voices;
    private string _castQuery = "", _voiceQuery = "";
    private Action? _refreshVoices, _refreshFinder;
    private readonly Button _findButton = new() { Content = "통합 검색" };

    private static void Symbol(Button b, string icon, double size = 17)
    {
        StudioStyle.Quiet(b);
        b.Margin = default;
        b.ContentTemplate = new FuncDataTemplate<string>((_, _) => SilverUi.Icon(icon, size));
    }

    private Control SilverHeader()
    {
        var logo = SilverUi.Line(SilverUi.Icon("Brand", 32), SilverUi.Label("Story Assets", 19));
        _projectName.Margin = new Thickness(10,0,0,0);
        _projectName.FontSize = 13;
        _projectName.Foreground = StudioStyle.Muted;
        _projectName.TextTrimming = TextTrimming.CharacterEllipsis;
        var nav = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        string[] icons = ["Player","Character","Adjust","Background","Music","Record","Audit"];
        string[] labels = ["Studio","인물","정밀 편집","그림","음악·효과음","보이스","통합 점검"];
        Action[] actions = [async () => await OpenStudio(), () => ShowCatalog(false), () => SelectTab(0),
            () => SelectTab(1), () => SelectTab(2), () => ShowCatalog(true), () => SelectTab(3)];
        for (int i = 0; i < actions.Length; i++)
        {
            var label = SilverUi.Label(labels[i], 14);
            var line = SilverUi.Line(SilverUi.Icon(icons[i], 17), label);
            var mark = SilverUi.Row("*,16", new Border { Background = StudioStyle.Text },
                new Border { Background = StudioStyle.Brush("#F4DC37") });
            mark.Height = 4;
            mark.VerticalAlignment = VerticalAlignment.Bottom;
            var button = SilverUi.Press(labels[i], new Grid { Children = { line, mark } }, actions[i]);
            button.VerticalContentAlignment = VerticalAlignment.Stretch;
            _sections.Add((button, label, mark));
            nav.Children.Add(button);
        }
        StudioStyle.Quiet(_findButton);
        var findLabel = SilverUi.Label("통합 검색   Ctrl K", 12, StudioStyle.Muted);
        _findButton.Content = SilverUi.Line(SilverUi.Icon("Search", 17), findLabel);
        _findButton.Click += (_, _) => ShowFinder();
        ToolTip.SetTip(_findButton, "통합 검색  Ctrl+K");
        Symbol(_explore, "Folder");
        Symbol(_reload, "Reset");
        Symbol(_open, "Import");
        var tools = SilverUi.Line(_findButton, _explore, _reload, _open);
        tools.Spacing = 0;
        var header = Columns("Auto,*,Auto,*,Auto", logo, _projectName, nav, new Border(), tools);
        header.Background = StudioStyle.Panel;
        header.SizeChanged += (_, e) =>
        {
            var w = e.NewSize.Width;
            findLabel.IsVisible = w >= 1350;
            logo.IsVisible = w >= 970;
            _projectName.IsVisible = w >= 1140 && _library != null;
            header.Height = w < 1000 ? 43 : w < 1350 ? 53 : 63;
            foreach (var (b, l, _) in _sections)
            {
                b.Padding = new Thickness(w < 970 ? 5 : w < 1350 ? 10 : 16, 0);
                l.FontSize = w < 970 ? 12 : 14;
                ((StackPanel)l.Parent!).Spacing = w < 970 ? 3 : 7;
            }
        };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (_sheet.IsVisible || _library == null) return;
            if (e.Key == Key.K && e.KeyModifiers == KeyModifiers.Control) { ShowFinder(); e.Handled = true; }
            else if (_finder.IsVisible && e.Key == Key.Escape) { HideFinder(); e.Handled = true; }
            else if (_catalog.IsVisible && !_finder.IsVisible && e.Key == Key.Escape) { CloseCatalog(); e.Handled = true; }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        return new Border { Background = StudioStyle.Panel, Padding = new Thickness(14,0), Child = header };
    }

    private void MarkSection()
    {
        int index = _catalog.IsVisible ? _voices ? 5 : 1 : _tabIndex switch { 0 => 2, 1 => 3, 2 => 4, _ => 6 };
        _findButton.IsEnabled = _library != null;
        _projectName.IsVisible = _library != null && Bounds.Width >= 1168;
        for (int i = 0; i < _sections.Count; i++)
        {
            var (button,label,mark) = _sections[i];
            button.IsEnabled = _library != null && (i != 0 || _library.Characters.Any(c => c.ExpressionCount > 0));
            mark.IsVisible = _library != null && index == i;
            label.Foreground = mark.IsVisible ? StudioStyle.Text : StudioStyle.Muted;
        }
    }

    private void CloseCatalog()
    {
        if (!_catalog.IsVisible) return;
        _catalog.Content = null;
        _catalog.IsVisible = false;
        _refreshVoices = null;
        _body.IsVisible = true;
        UpdateWorkspace();
    }

    internal void ShowCatalog(bool voices)
    {
        if (_library is not { } library) return;
        if (_audio?.Playing == true) Listen(p => p.Toggle());
        _voices = voices;
        _refreshVoices = null;
        _catalog.Content = new Border { Padding = new Thickness(24,18),
            Child = voices ? VoiceLibrary(library) : CastLibrary(library) };
        _body.IsVisible = false;
        _catalog.IsVisible = true;
        UpdateWorkspace();
    }

    private void EditCast(string key)
    {
        SelectTab(0);
        SelectCharacter(key);
        if (Stand?.Expression != null) SetScope(2);
    }

    private Control CastLibrary(AssetLibrary lib)
    {
        var query = new TextBox { Text = _castQuery, PlaceholderText = "이름 또는 의상 검색", Width = 230 };
        var tiles = new WrapPanel();
        var title = Caption("", 21);
        var add = ActionButton("＋ 새 인물", () => { SelectTab(0); StartNewCharacter(); });
        add.Classes.Add("primary");
        foreach (var c in lib.Characters)
        {
            var face = c.Outfits.SelectMany(o => o.Expressions).FirstOrDefault();
            Control preview = face == null ? SilverUi.Icon("Character", 48) : SilverUi.Crop(face, 158, 139);
            var card = SilverUi.Press(c.Key + " 정밀 편집", new StackPanel { Children =
            {
                new Border { Height = 139, Child = preview },
                new Border { Padding = new Thickness(9,8), Child = new StackPanel { Spacing = 4, Children =
                    { Caption(c.Key, 16), Hint($"의상 {c.Outfits.Count}  ·  표정 {c.ExpressionCount}") } } }
            }}, () => EditCast(c.Key));
            card.Width = 162;
            card.Tag = c;
            card.Margin = new Thickness(0,0,12,12);
            card.Background = StudioStyle.Panel;
            card.BorderBrush = _selectedCharacter == c.Key ? StudioStyle.Text : Brushes.Transparent;
            card.BorderThickness = new Thickness(2);
            tiles.Children.Add(card);
        }
        void Filter()
        {
            _castQuery = query.Text?.Trim() ?? "";
            int n = 0;
            foreach (var tile in tiles.Children)
            {
                var c = (Character)tile.Tag!;
                tile.IsVisible = c.Key.Contains(_castQuery,StringComparison.OrdinalIgnoreCase)
                    || c.Outfits.Any(o => o.Key.Contains(_castQuery,StringComparison.OrdinalIgnoreCase));
                if (tile.IsVisible) n++;
            }
            title.Text = $"인물 라이브러리    {n} / {lib.Characters.Count}";
        }
        query.TextChanging += (_, _) => Filter();
        Filter();
        var bar = Columns("*,Auto,Auto", title, query, add);
        bar.Margin = new Thickness(0,0,0,16);
        return Below(bar, Scroll(tiles));
    }

    private IEnumerable<ScriptUse> VoiceUses => _match is { Matched: true } m
        ? m.Uses.Where(u => u.Catalog == "voice") : [];

    private Control VoiceLibrary(AssetLibrary lib)
    {
        var files = lib.Sounds.DistinctBy(s => s.Key).ToDictionary(s => s.Key);
        var query = new TextBox { PlaceholderText = "이야기 · 줄 ID · 파일명 검색", Width = 270, Text = _voiceQuery };
        var missing = new CheckBox { Content = "누락만" };
        var title = Caption("보이스", 21);
        var state = Hint("");
        var list = new ListBox { Name = "VoiceList", Background = StudioStyle.Panel };
        Sound? SoundFor(ScriptUse use) => files.GetValueOrDefault(AssetUsage.KeyOf(UseKind.Sound, use.Name));
        list.ItemTemplate = new FuncDataTemplate<ScriptUse>((u, _) =>
        {
            if (u == null) return null;
            var sound = SoundFor(u);
            var play = ActionButton(sound == null ? "파일 누락" : "오디오 열기", () => OpenAsset(sound!.File));
            play.IsEnabled = sound != null;
            var script = ActionButton("대본 열기", () => OpenStory(u.Story!, u.Line));
            script.IsEnabled = !string.IsNullOrEmpty(u.Story);
            var line = Columns("*,*,2*,110,98", Caption(u.Story ?? AssetUsage.NoStory),
                Caption(u.Line ?? "줄 미지정"), Caption(u.Name), play, script);
            ToolTip.SetTip(line, u.Where);
            return line;
        });
        void Filter()
        {
            _voiceQuery = query.Text?.Trim() ?? "";
            var results = VoiceUses.Where(u => (missing.IsChecked != true || SoundFor(u) == null) &&
                $"{u.Story} {u.Where} {u.Name}".Contains(_voiceQuery,StringComparison.OrdinalIgnoreCase)).ToArray();
            list.ItemsSource = results;
            title.Text = $"보이스    {results.Length}";
            state.Text = _matching ? ScriptMatch.MatchingText : _match is not { Matched:true } ? _match?.Describe()
                : (_match.Problems.Count > 0 ? "일부 대본 미검사 · " : "") + (results.Length == 0
                    ? "조건에 맞는 보이스 참조가 없습니다." : "이야기  /  줄 ID  /  오디오 키     ·     대사 본문은 Story Tools에서 확인하세요.");
        }
        _refreshVoices = Filter;
        query.TextChanging += (_, _) => Filter();
        missing.IsCheckedChanged += (_, _) => Filter();
        Filter();
        return Below(new StackPanel { Margin = new Thickness(0,0,0,14), Spacing = 12,
            Children = { Columns("*,Auto,Auto", title, missing, query), state } }, list);
    }

    private sealed record Hit(string Kind, string Name, Action Open);
    private IEnumerable<Hit> Results(AssetLibrary lib)
    {
        foreach (var c in lib.Characters)
            yield return new("인물", c.Key, () => EditCast(c.Key));
        foreach (var (kind, images) in new[] { ("배경",lib.Backgrounds), ("팝업",lib.Popups),
            ("컷인",lib.CutInPanels), ("이모지",lib.Emojis) })
            foreach (var p in images) yield return new(kind,p.Key, () => OpenAsset(p.File));
        foreach (var c in lib.Characters)
        foreach (var o in c.Outfits)
        foreach (var e in o.Expressions)
        {
            string name = c.File.Values.ExpressionNames.GetValueOrDefault(e.Code,"");
            yield return new("표정",$"{c.Key}  /  {o.Key}  /  {e.Code}  {name}", () => OpenAsset(e.File));
        }
        foreach (var s in lib.Sounds) yield return new("오디오",s.Key, () => OpenAsset(s.File));
        foreach (var u in VoiceUses)
            yield return new("보이스",$"{u.Story}  /  {u.Line}  /  {u.Name}", () =>
            {
                _voiceQuery = u.Line ?? u.Name;
                ShowCatalog(true);
            });
    }

    private void HideFinder()
    {
        _finder.IsVisible = false;
        _finder.Child = null;
        _shell.IsEnabled = true;
        _refreshFinder = null;
    }

    internal void ShowFinder()
    {
        if (_library is not { } lib || _finder.IsVisible) return;
        var query = new TextBox { Name = "GlobalQuery", PlaceholderText = "인물 · 표정 · 그림 · 오디오 · 줄 ID 검색" };
        var results = new ListBox { Name = "Results", Background = StudioStyle.Panel,
            ItemTemplate = new FuncDataTemplate<Hit>((h, _) => h == null ? null : Columns("76,*", FieldLabel(h.Kind), Caption(h.Name, 14))) };
        var info = Hint("");
        void Refresh()
        {
            var q = query.Text?.Trim() ?? "";
            var hits = Results(lib).Where(h => (h.Kind+" "+h.Name).Contains(q,StringComparison.OrdinalIgnoreCase)).Take(101).ToArray();
            results.ItemsSource = hits.Take(100).ToArray();
            results.SelectedIndex = hits.Length > 0 ? 0 : -1;
            info.Text = hits.Length > 100 ? "100개까지 표시합니다. 검색어를 더 입력하세요." : $"결과 {hits.Length}개    ·    Enter 열기     Esc 닫기";
        }
        void Go()
        {
            if (results.SelectedItem is not Hit hit) return;
            HideFinder();
            hit.Open();
        }
        _refreshFinder = Refresh;
        query.TextChanging += (_, _) => Refresh();
        results.DoubleTapped += (_, _) => Go();
        var pane = new Border { MaxHeight = 520, Width = 620, Background = StudioStyle.Panel,
            Padding = new Thickness(16), Margin = new Thickness(20), Child = Below(new StackPanel { Spacing = 9,
            Margin = new Thickness(0,0,0,9), Children = { Columns("*,Auto", query, ActionButton("닫기", HideFinder)), info } }, results) };
        pane.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter) { Go(); e.Handled = true; }
            if (e.Key is Key.Up or Key.Down && results.ItemCount > 0)
            {
                results.SelectedIndex = Math.Clamp(results.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, results.ItemCount - 1);
                results.ScrollIntoView(results.SelectedIndex);
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _finder.Child = pane;
        _shell.IsEnabled = false;
        _finder.IsVisible = true;
        Refresh();
        query.Focus();
    }
}
