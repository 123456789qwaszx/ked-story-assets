using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>인물 화면의 옷 하나 — 시험이 본다.</summary>
internal sealed record OutfitView(string Title, IReadOnlyList<string> Codes);

/// <summary>인물 화면에서 고른 인물 — 시험이 본다. 글은 <see cref="CharacterSheet"/>가 정한 그대로다.</summary>
internal sealed record CharacterDetailView(string Key, CharacterSheet Sheet, IReadOnlyList<OutfitView> Outfits);

// 인물 탭 — 왼쪽은 인물의 목록, 오른쪽은 고른 인물(값 · 플레이어에 세워 보기 · 옷마다의 표정).
// 인물이 가운데다(docs/PLAN.md §2) — 초상 · 값이 인물에 매달려 보인다.
// 표정은 옷의 칸에 끌어 놓거나 「넣기…」로 넣고, 새 옷은 「새 옷」 칸에, 새 인물은 목록 위의 「새 인물…」로(N2 — MainWindow.Intake.cs).
// 표정은 오른쪽 클릭 · 옷과 인물은 머리의 단추로 휴지통에 뺀다. 값은 오른쪽 칸에서 고친다(MainWindow.CharacterEdit.cs — M2a).
public sealed partial class MainWindow
{
    private const double ExpressionTileWidth = 76;
    private ContentControl _characterDetail = new();
    private ContentControl _inspector = new();
    private ListBox? _characterList;
    private string? _selectedCharacter;
    private TextBox? _characterSearch;
    private string _characterQuery = "";
    private readonly Dictionary<string, (string Outfit, string Expression)> _portraits = [];
    private Action? _refreshReference;
    internal IReadOnlyList<string> CharacterKeys => _library?.Characters.Select(c => c.Key).ToList() ?? [];
    internal CharacterDetailView? CharacterDetail { get; private set; }

    internal void SelectCharacter(string key)
    {
        if (_characterList?.Items.OfType<ListBoxItem>().FirstOrDefault(item => item.Tag as string == key) is { } item)
        {
            if (!item.IsVisible && _characterSearch != null) _characterSearch.Text = "";
            _characterList.SelectedItem = item;
            _characterList.ScrollIntoView(item);
        }
    }

    private Control BuildCharactersTab(AssetLibrary library)
    {
        CharacterDetail = null;
        _characterDetail = new ContentControl();
        _inspector = new ContentControl();
        _refreshReference = null;
        ListBox list = new() { Background = Brushes.Transparent, Padding = new Thickness(0) };
        _characterList = list;
        TextBox search = new() { Text = _characterQuery, PlaceholderText = "인물 검색", FontSize = 12 };
        _characterSearch = search;
        foreach (Character character in library.Characters)
        {
            list.Items.Add(new ListBoxItem { Tag = character.Key, Padding = new Thickness(3, 6),
                Content = BuildCharacterRow(library, character) });
        }

        void Filter()
        {
            _characterQuery = search.Text ?? "";
            foreach (var item in list.Items.OfType<ListBoxItem>())
                item.IsVisible = ((string)item.Tag!).Contains(_characterQuery.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        search.TextChanging += (_, _) => Filter();
        list.SelectionChanged += (_, _) =>
        {
            if (list != _characterList) return;
            FlushCharacterEdit();
            if (list != _characterList) return;
            _selectedCharacter = (list.SelectedItem as ListBoxItem)?.Tag as string;
            ShowCharacter();
        };
        if (library.Characters.Count > 0)
            SelectCharacter(library.Characters.Any(c => c.Key == _selectedCharacter) ? _selectedCharacter! : library.Characters[0].Key);
        else
        {
            ShowCharacter();
            _characterDetail.Content = Hint("새 인물을 추가해 의상과 표정을 등록하세요.");
        }
        Filter();
        var add = ActionButton("＋ 새 인물", () => StartNewCharacter());
        add.HorizontalAlignment = HorizontalAlignment.Stretch;
        add.Background = Active;
        StackPanel top = new() { Spacing = 7, Children = { add, search } };
        var folder = PlaceButton("인물", AssetsPath(AssetProject.PortraitsFolder));
        DockPanel.SetDock(folder, Dock.Bottom);
        var left = new DockPanel { Children = { folder, Below(top, list) } };
        return Workspace(Pane(left), _characterDetail, Pane(_inspector));
    }

    private static Control BuildCharacterRow(AssetLibrary library, Character character)
    {
        CharacterSheet sheet = CharacterSheet.Of(library, character);
        TextBlock name = Caption(character.Key);
        ToolTip.SetTip(name, character.Key);
        if (sheet.FileSeverity is { } severity)
            name.Foreground = severity == Severity.Wrong ? WrongBrush : LookBrush;
        var row = new StackPanel { VerticalAlignment = VerticalAlignment.Center,
            Children = { name, Hint($"의상 {character.Outfits.Count} · 표정 {character.ExpressionCount}") } };
        if (character.Outfits.SelectMany(o => o.Expressions).FirstOrDefault() is not { } first) return row;
        Image image = Thumbnails.Create(first.File, 32, 44);
        image.Stretch = Stretch.UniformToFill;
        image.VerticalAlignment = VerticalAlignment.Top;
        return Columns("32,*", image, row);
    }

    private void ShowCharacter()
    {
        foreach (var key in _removables.Keys.Where(k => k.Zone is "인물" or "옷" or "표정").ToList()) _removables.Remove(key);
        foreach (string key in _dropZones.Keys.Where(k => k.StartsWith("옷 ") || k == "새 옷").ToList()) _dropZones.Remove(key);
        if (_library?.Characters.FirstOrDefault(c => c.Key == _selectedCharacter) is not { } character)
        {
            SetLive(false);
            CharacterDetail = null;
            _characterDetail.Content = _inspector.Content = null;
            _edit = null;
            _fitButton = _standButton = null;
            _standOutfit = _standExpression = _standBackgroundBox = _standBesideBox = null;
            return;
        }

        CharacterSheet sheet = CharacterSheet.Of(_library, character);
        CharacterDetail = new(character.Key, sheet, character.Outfits.Select(o => new OutfitView(
            $"옷 {o.Key} · 표정 {o.Expressions.Count}", o.Expressions.Select(e => e.Code).ToList())).ToList());
        Control editor = BuildEditor(character, sheet, out Control? outfitRows);
        Control stand = BuildStand(character);
        ComboBox outfits = _standOutfit!, faces = _standExpression!;
        outfits.MaxWidth = 130;
        faces.MaxWidth = 90;
        if (_portraits.TryGetValue(character.Key, out var saved) && Items(outfits).Contains(saved.Outfit))
        {
            outfits.SelectedItem = saved.Outfit;
            if (Items(faces).Contains(saved.Expression)) faces.SelectedItem = saved.Expression;
        }
        ImageViewer viewer = new(true);
        ContentControl strip = new();
        TextBlock metadata = Hint("");
        var usage = new ContentControl();
        var scope = new ComboBox { ItemsSource = new[] { "표정", "의상", "인물 전체" }, SelectedIndex = 0 };
        scope.SelectionChanged += (_, _) => _refreshReference?.Invoke();
        Button replace = ActionButton("표정 교체…", async () =>
        {
            if (outfits.SelectedItem is string o && faces.SelectedItem is string code)
                await ReplaceImage(IntakeTarget.Outfit(character, o), code);
        });
        string next = AssetIntake.NextOutfit(character);
        var add = PickButton("새 의상의 표정", false, TakeNew);
        void TakeNew(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Outfit(character, next), files, character);
        add.Content = "＋ 의상";
        var characterTitle = Caption(character.Key, 17);
        characterTitle.MaxWidth = 140;
        ToolTip.SetTip(characterTitle, character.Key);
        var header = Tools(characterTitle, Columns("Auto,Auto", Caption("의상"), outfits),
            Columns("Auto,Auto", Caption("표정"), faces), DropZone("새 옷", add, TakeNew));
        var controls = new StackPanel { Spacing = 9, Children =
        {
            HistoryBar(), editor, Card(stand), Caption("선택한 표정"), metadata, Tools(replace),
            Columns("*,130", Caption("대본 사용처"), scope), usage,
            Tools(PlaceButton("고른 인물", character.Folder), RemoveButton("인물 삭제…", "인물", character.Key, AssetRemoval.ForCharacter(character)))
        }};
        if (character.Outfits.Count > 1) controls.Children.Insert(3, Coverage(character));
        if (outfitRows != null) controls.Children.Insert(3, new Expander
        {
            Header = "의상별 설정", Content = outfitRows, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0)
        });
        controls.Margin = new Thickness(0, 0, 10, 0);
        _inspector.Content = Scroll(controls);

        var faceCrop = new CheckBox { Content = "얼굴 확대", FontSize = 12 };
        var thumbs = new List<Action<bool>>();
        faceCrop.IsCheckedChanged += (_, _) =>
        {
            foreach (var update in thumbs) update(faceCrop.IsChecked == true);
        };
        header.Children.Add(faceCrop);
        Dictionary<string, Control> strips = [];
        Dictionary<(string, string), Button> buttons = [];
        foreach (Outfit outfit in character.Outfits)
        {
            var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (Expression expression in outfit.Expressions)
            {
                var button = ActionButton(expression.Code, () => faces.SelectedItem = expression.Code);
                button.Padding = new Thickness(4);
                var thumb = Thumbnails.Create(expression.File, ExpressionTileWidth, 68, 320);
                var frame = new Canvas { Width = ExpressionTileWidth, Height = 68, ClipToBounds = true, Children = { thumb } };
                thumbs.Add(crop =>
                {
                    double scale = Math.Min(ExpressionTileWidth / expression.Width, 68.0 / expression.Height);
                    thumb.Width = crop ? expression.Width * scale * 2.8 : ExpressionTileWidth;
                    thumb.Height = crop ? expression.Height * scale * 2.8 : 68;
                    Canvas.SetLeft(thumb, (ExpressionTileWidth - thumb.Width) / 2);
                });
                button.Content = new StackPanel { Children = { frame, Caption(expression.Code, 11) } };
                button.Width = ExpressionTileWidth + 12;
                buttons[(outfit.Key, expression.Code)] = button;
                Removable(button, "표정", $"{outfit.Key}/{expression.Code}", AssetRemoval.ForExpression(character, outfit, expression));
                tiles.Children.Add(NamedTile(button, expression.Code));
            }

            void Take(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Outfit(character, outfit.Key), files);
            var tools = Tools(Caption($"표정 {outfit.Expressions.Count}"), PickButton("표정 PNG", false, Take),
                RemoveButton("의상 삭제…", "옷", outfit.Key, AssetRemoval.ForOutfit(character, outfit)));
            var scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = tiles, MaxHeight = 141 };
            strips[outfit.Key] = DropZone($"옷 {outfit.Key}", Below(tools, scroll), Take);
        }
        Button? previous = null;
        void SelectFace()
        {
            if (_standOutfit != outfits) return;
            Outfit? outfit = character.Outfits.FirstOrDefault(o => o.Key == outfits.SelectedItem as string);
            Expression? face = outfit?.Expressions.FirstOrDefault(e => e.Code == faces.SelectedItem as string);
            strip.Content = outfit == null ? null : strips[outfit.Key];
            if (previous != null) previous.ClearValue(BackgroundProperty);
            replace.IsEnabled = face != null;
            viewer.ShowImage(face?.File, face?.Width ?? 0, face?.Height ?? 0, $"{outfit?.Key}/{face?.Code}");
            _refreshReference = null;
            metadata.Text = "";
            usage.Content = null;
            if (outfit == null || face == null) return;
            QueueStand();
            _portraits[character.Key] = (outfit.Key, face.Code);
            var current = buttons[(outfit.Key, face.Code)];
            previous = current;
            current.Background = Active;
            Dispatcher.UIThread.Post(() => current.BringIntoView(), DispatcherPriority.Loaded);
            metadata.Text = $"{outfit.Key}/{Path.GetFileName(face.File)}   ·   {face.Width} × {face.Height}   ·   {FileSize(face.File)}";
            var target = AssetRemoval.ForExpression(character, outfit, face);
            _refreshReference = () => usage.Content = ReferenceList(scope.SelectedIndex switch
            {
                1 => AssetRemoval.ForOutfit(character, outfit),
                2 => AssetRemoval.ForCharacter(character),
                _ => target
            });
            _refreshReference();
        }
        outfits.SelectionChanged += (_, _) => SelectFace();
        faces.SelectionChanged += (_, _) => SelectFace();
        SelectFace();
        var body = new DockPanel { Focusable = true };
        DockPanel.SetDock(strip, Dock.Bottom);
        body.SizeChanged += (_, e) => strip.MaxHeight = Math.Clamp(e.NewSize.Height * 0.44, 100, 200);
        body.Children.Add(strip);
        body.Children.Add(Below(header, viewer));
        body.PointerPressed += (_, e) => { if (e.Source is Image or Canvas) body.Focus(); };
        body.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Left or Key.Right) || e.Source is TextBox or ComboBox or Slider || faces.ItemCount == 0) return;
            faces.SelectedIndex = Math.Clamp(faces.SelectedIndex + (e.Key == Key.Right ? 1 : -1), 0, faces.ItemCount - 1);
            e.Handled = true;
        };
        _characterDetail.Content = body;
    }

    private async Task ReplaceImage(IntakeTarget target, string name)
    {
        var files = await PickFilesAsync("교체할 PNG 선택", false, multiple: false);
        if (files.Count == 0) return;
        CloseSheet();
        if (target.Existing.TryGetValue(name, out var existing) && string.Equals(Path.GetFullPath(existing),
            Path.GetFullPath(files[0]), StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("같은 파일을 선택했습니다. 교체할 다른 PNG를 선택하세요.");
            return;
        }
        _intake = AssetIntake.Plan(target, files).WithName(0, name).WithReplace(0, true);
        ShowIntake();
    }

    private static string FileSize(string file)
    {
        try { return $"{new FileInfo(file).Length / 1024d:N1} KB"; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "크기 미확인"; }
    }
}
