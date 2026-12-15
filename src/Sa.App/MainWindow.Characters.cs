using Avalonia.Input;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;
using Sa.App.Silver;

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
    private int _scope;
    private bool _placementMode;
    private Action<int>? _showScope;
    private Action? _updatePlacement, _selectPlacement, _refreshSummary;
    private void SetScope(int index) => _showScope?.Invoke(index);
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

    internal Silver.StudioWindow? CreateStudio()
    {
        if (FlushCharacterEdit() is not (null or CharacterWriteOutcome.Written or CharacterWriteOutcome.Same)) return null;
        if (_library is not { } library || !library.Characters.Any(c => c.ExpressionCount > 0)) return null;
        if (_audio?.Playing == true) Listen(p => p.Toggle());
        var usage = AssetUsage.Of(_match);
        var tracks = library.Sounds.OrderByDescending(s => usage?.SoundCatalogsOf(s.Key).Contains("bgm") == true).ToArray();

        string? Apply(Character character, CharacterValues values)
        {
            if (_library?.Project != library.Project || !_library.Characters.Contains(character))
                return "프로젝트가 변경되었습니다. 창을 다시 여세요.";
            if (WriteCharacter(character.Key, values) is not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same))
                return StatusText;
            if (_selectedCharacter == character.Key) ShowCharacter();
            else SelectCharacter(character.Key);
            return null;
        }

        return new Silver.StudioWindow(library, _selectedCharacter, Stand, tracks, Apply);
    }

    internal async Task OpenStudio()
    {
        if (CreateStudio() is not { } window) return;
        if (Screens.ScreenFromWindow(this) is { } screen)
        {
            window.Width = Math.Clamp(screen.WorkingArea.Width / screen.Scaling - 48, window.MinWidth, 1600);
            window.Height = Math.Clamp(screen.WorkingArea.Height / screen.Scaling - 76, window.MinHeight, 900);
        }
        await window.ShowDialog(this);
    }

    private Control BuildCharactersTab(AssetLibrary library)
    {
        CharacterDetail = null;
        _characterDetail = new ContentControl();
        _inspector = new ContentControl();
        _refreshReference = null;
        ListBox list = new() { Background = Brushes.Transparent, Padding = new Thickness(0) };
        _characterList = list;
        TextBox search = new() { Text = _characterQuery, PlaceholderText = "인물 검색", FontSize = StudioStyle.Body };
        _characterSearch = search;
        foreach (Character character in library.Characters)
        {
            list.Items.Add(new ListBoxItem { Tag = character.Key, Classes = { "portrait" }, Padding = new Thickness(10, 9),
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
            string? selected = (list.SelectedItem as ListBoxItem)?.Tag as string;
            if (selected != _selectedCharacter) _scope = 0;
            _selectedCharacter = selected;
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
        var add = ActionButton("＋ 추가", () => StartNewCharacter());
        ToolTip.SetTip(add, "새 인물 추가");
        add.Padding = new Thickness(6, 3);
        add.FontSize = StudioStyle.Detail;
        var title = SilverUi.Label($"등장인물  {library.Characters.Count}", 17, Brushes.White);
        var dark = StudioStyle.Brush("#202429");
        search.Background = StudioStyle.Brush("#32383E");
        search.BorderBrush = StudioStyle.Brush("#535D65");
        search.Foreground = Brushes.White;
        search.PlaceholderForeground = StudioStyle.Brush("#BBC6CE");
        add.Content = "＋";
        var top = new StackPanel { Spacing = 14, Margin = new Thickness(13,15,13,13),
            Children = { Columns("*,Auto", title, add), new ThemeVariantScope { RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark, Child = search } } };
        var folder = PlaceButton("인물", AssetsPath(AssetProject.PortraitsFolder));
        Symbol(folder, "Folder");
        folder.ContentTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>((_, _) => SilverUi.Icon("Folder", 16, true));
        folder.Classes.Add("rail");
        var libraryButton = ActionButton("인물 라이브러리", () => ShowCatalog(false));
        libraryButton.Content = SilverUi.Line(SilverUi.Icon("Grid", 15, true), SilverUi.Label("인물 라이브러리", 13, Brushes.White));
        libraryButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        libraryButton.Background = Brushes.Transparent;
        libraryButton.Classes.Add("rail");
        libraryButton.Padding = new Thickness(0);
        var foot = Columns("*,Auto", libraryButton, folder);
        foot.Height = 44;
        foot.Background = StudioStyle.Brush("#333B41");
        DockPanel.SetDock(foot, Dock.Bottom);
        var left = new DockPanel { Background = dark, Children = { foot, Below(top, list) } };
        return Workspace(left, _characterDetail, Pane(_inspector));
    }

    private static Control BuildCharacterRow(AssetLibrary library, Character character)
    {
        CharacterSheet sheet = CharacterSheet.Of(library, character);
        TextBlock name = SilverUi.Label(character.Key, 15, Brushes.White);
        ToolTip.SetTip(name, character.Key);
        if (sheet.FileSeverity is { } severity)
            name.Foreground = StudioStyle.Brush(severity == Severity.Wrong ? "#FF9E91" : "#FFD773");
        var row = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
            Children = { name, SilverUi.Label($"의상 {character.Outfits.Count} · 표정 {character.ExpressionCount}", 12,
                StudioStyle.Brush("#C3CCD1"), false) } };
        if (character.Outfits.SelectMany(o => o.Expressions).FirstOrDefault() is not { } first) return row;
        return Columns("46,*", SilverUi.Crop(first,46,46), row);
    }

    private void ShowCharacter()
    {
        _refreshSummary = _selectPlacement = _updatePlacement = _refreshPalette = _refreshReference = _renameFace = null;
        _showScope = null;
        _sizePalette = null;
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
        if (_portraits.TryGetValue(character.Key, out var saved) && Items(outfits).Contains(saved.Outfit))
        {
            outfits.SelectedItem = saved.Outfit;
            if (Items(faces).Contains(saved.Expression)) faces.SelectedItem = saved.Expression;
        }
        var viewer = new ImageViewer(true);
        var placement = BuildPlacement(character);
        var canvas = new ContentControl();
        var mode = new ComboBox { Name = "ViewMode", ItemsSource = new[] { "원본 보기", "배치 보기" }, SelectedIndex = _placementMode ? 1 : 0, FontSize = 12 };
        void ViewMode()
        {
            _placementMode = mode.SelectedIndex == 1;
            canvas.Content = _placementMode ? placement : viewer;
            _updatePlacement?.Invoke();
        }
        _selectPlacement = () => mode.SelectedIndex = 1;
        mode.SelectionChanged += (_, _) => ViewMode();
        var metadata = Hint("");
        var usage = new ContentControl();
        var name = Caption("", 15);
        var replace = ActionButton("표정 교체…", async () =>
        {
            if (outfits.SelectedItem is string o && faces.SelectedItem is string code)
                await ReplaceImage(IntakeTarget.Outfit(character, o), code);
        });
        var next = AssetIntake.NextOutfit(character);
        var add = PickButton("새 의상의 표정", false, TakeNew);
        void TakeNew(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Outfit(character, next), files, character);
        add.Content = "＋ 의상";
        add.ClearValue(BackgroundProperty);
        ToolTip.SetTip(add, "새 의상 추가 · PNG 끌어 놓기");
        var addZone = DropZone("새 옷", add, TakeNew);
        addZone.Padding = new Thickness(0);
        var subject = Caption(character.Key, 19);
        ToolTip.SetTip(subject, character.Key);
        var currentName = Caption("", 15);
        var crumbs = Columns("Auto,Auto,Auto,Auto,Auto,*", subject, SilverUi.Icon("Next", 12), outfits,
            SilverUi.Icon("Next", 12), faces, currentName);
        var header = Columns("*,Auto,Auto", crumbs, mode, addZone);
        header.SizeChanged += (_, e) =>
        {
            bool compact = e.NewSize.Width < 510;
            subject.IsVisible = !compact;
            subject.MaxWidth = Math.Clamp(e.NewSize.Width - 510, 78, 220);
            currentName.IsVisible = e.NewSize.Width > 580;
            crumbs.ColumnSpacing = compact ? 2 : 10;
            crumbs.Children[1].IsVisible = !compact;
            header.ColumnSpacing = compact ? StudioStyle.Unit : StudioStyle.Gap;
            outfits.MaxWidth = compact ? 72 : 100;
            faces.MaxWidth = compact ? 72 : 90;
        };
        header.Margin = new Thickness(10, 8);
        var head = new Border { Child = header, Background = StudioStyle.Panel };
        var palette = FacePalette(character, outfits, faces);
        foreach (var (code, boxes) in _nameBoxes)
        {
            foreach (var box in boxes) box.TextChanging += (_, _) =>
            {
                if (faces.SelectedItem as string == code)
                    currentName.Text = name.Text = string.IsNullOrWhiteSpace(box.Text) ? $"표정 {code}" : box.Text;
            };
        }
        var rename = ActionButton("이름 편집", () => _renameFace?.Invoke());
        rename.IsEnabled = _edit!.Editable;
        var photo = new ContentControl();
        var path = FieldLabel("");
        var transform = Caption("", 14);
        var adjust = ActionButton("조정", () => { SetScope(character.Outfits.Count > 1 ? 1 : 0); _selectPlacement?.Invoke(); });
        foreach (var b in new[] { rename, replace }) b.HorizontalAlignment = HorizontalAlignment.Stretch;
        ToolTip.SetTip(rename, "같은 번호의 모든 의상에 적용됩니다.");
        var expression = new StackPanel { Spacing = 10, Children =
        {
            Columns("Auto,*", photo, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 5, Children = { name, metadata } }),
            path, Columns("*,*", rename, replace),
            Columns("*,Auto", Caption("무대 배치", 14), adjust),
            new Border { Background = StudioStyle.Shell, Padding = new Thickness(10), Child = transform }
        }};
        var outfitPanel = new StackPanel { Spacing = 5 };
        if (outfitRows != null) outfitPanel.Children.Add(outfitRows);
        else outfitPanel.Children.Add(Hint("의상이 하나입니다. 인물 기본값을 사용합니다."));
        var removeOutfit = new ContentControl();


        var caption = Caption(character.Key, StudioStyle.Heading);
        var basic = ActionButton("인물", () => SetScope(0));
        var costume = ActionButton("의상", () => SetScope(1));
        var portrait = ActionButton("표정", () => SetScope(2));
        Button[] switches = [basic, costume, portrait];
        foreach (var item in switches) item.HorizontalAlignment = HorizontalAlignment.Stretch;
        var inspectorHead = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 8),
            Children = { Columns("Auto,*", Caption("속성", 18), HistoryBar()), Columns("*,*,*", switches), caption } };
        var controls = new StackPanel { Spacing = StudioStyle.Inset, Margin = new Thickness(0, 0, 6, 0),
            Children = { editor, outfitPanel, expression, Caption("대본 사용처"), usage, new Border { BorderBrush = LineBrush, BorderThickness = new Thickness(0,1,0,0), Padding = new Thickness(0,12,0,0), Child = stand } } };
        if (character.Outfits.Count > 1) controls.Children.Add(Coverage(character));
        var removeCharacter = RemoveButton("인물 삭제…", "인물", character.Key, AssetRemoval.ForCharacter(character));

        controls.Children.Add(Tools(StudioStyle.Quiet(PlaceButton("고른 인물", character.Folder)), removeCharacter, removeOutfit));
        var scroll = Scroll(controls);
        _inspector.Content = Below(inspectorHead, scroll);

        _refreshSummary = () =>
        {
            if (outfits.SelectedItem is not string outfit) return;
            var offset = _edit.OffsetFor(outfit);
            transform.Text = $"배율   {_edit.ScaleFor(outfit) * 100:0.##}%       X   {offset.X:0.##}       Y   {offset.Y:0.##}";
        };
        _showScope = index =>
        {
            _scope = index;
            for (int i = 0; i < switches.Length; i++)
                StudioStyle.Select(switches[i], i == index, tab: true);
            string? outfit = outfits.SelectedItem as string;
            string? code = faces.SelectedItem as string;
            caption.Text = index switch
            {
                1 => $"{character.Key}   /   의상 {outfit}",
                2 => $"{character.Key}   /   {outfit}   /   표정 {code}",
                _ => $"{character.Key}   /   인물 기본값"
            };
            ToolTip.SetTip(caption, caption.Text);
            caption.IsVisible = index != 2;
            _refreshSummary();
            editor.IsVisible = removeCharacter.IsVisible = index == 0;
            removeOutfit.IsVisible = outfitPanel.IsVisible = index == 1;
            expression.IsVisible = index == 2;
            foreach (var pair in _outfitPanels) pair.Value.IsVisible = pair.Key == outfit;
            scroll.Offset = default;
            _refreshReference?.Invoke();
            _updatePlacement?.Invoke();
        };

        void SelectFace(int index)
        {
            if (_standOutfit != outfits || _changingOutfit) return;
            Outfit? outfit = character.Outfits.FirstOrDefault(o => o.Key == outfits.SelectedItem as string);
            Expression? face = outfit?.Expressions.FirstOrDefault(e => e.Code == faces.SelectedItem as string);
            _edit!.FaceHeight = face?.Height ?? 0;
            SyncEmojiFields();
            _refreshPalette?.Invoke();
            viewer.ShowImage(face?.File, face?.Width ?? 0, face?.Height ?? 0, $"{outfit?.Key}/{face?.Code}");
            costume.IsEnabled = outfit != null;
            portrait.IsEnabled = face != null;
            _refreshReference = () =>
            {
                usage.Content = ReferenceList(_scope switch
                {
                    1 when outfit != null => AssetRemoval.ForOutfit(character, outfit),
                    2 when outfit != null && face != null => AssetRemoval.ForExpression(character, outfit, face),
                    _ => AssetRemoval.ForCharacter(character)
                });
            };
            if (outfit == null || face == null) { SetScope(0); return; }
            QueueStand();
            _portraits[character.Key] = (outfit.Key, face.Code);
            removeOutfit.Content = RemoveButton($"의상 {outfit.Key} 삭제…", "옷", outfit.Key, AssetRemoval.ForOutfit(character, outfit));
            currentName.Text = name.Text = _edit.ExpressionNames.GetValueOrDefault(face.Code, $"표정 {face.Code}");
            photo.Content = SilverUi.Crop(face, 62, 62);
            path.Text = AssetProject.Relative(_library.Project, face.File);
            metadata.Text = $"{face.Width} × {face.Height} px   ·   PNG   ·   {FileSize(face.File)}";
            SetScope(index);
        }
        outfits.SelectionChanged += (_, _) => SelectFace(1);
        faces.SelectionChanged += (_, _) => SelectFace(2);
        ViewMode();
        SelectFace(_scope);
        var body = new DockPanel { Focusable = true };
        DockPanel.SetDock(palette, Dock.Bottom);
        body.SizeChanged += (_, e) => _sizePalette?.Invoke(e.NewSize.Height);
        body.Children.Add(palette);
        body.Children.Add(Below(head, canvas));
        body.PointerPressed += (_, e) => { if (e.Source is Image or Canvas) body.Focus(); };
        body.KeyDown += (_, e) =>
        {
            if (e.Source is TextBox or ComboBox or Slider) return;
            if (e.Key == Key.F2) { _renameFace?.Invoke(); e.Handled = true; return; }
            if (e.Key is not (Key.Left or Key.Right) || faces.ItemCount == 0) return;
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
