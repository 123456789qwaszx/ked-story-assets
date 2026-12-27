using Avalonia.Input.Platform;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>그림 화면의 종류 하나("배경 5")와 그 그림의 이름들 · 이름마다 사용 장면(맞대지 못했거나 이모지면 빈 글) — 시험이 본다.</summary>
internal sealed record PictureSectionView(string Title, IReadOnlyList<string> Keys, IReadOnlyList<string> Scenes);

public sealed partial class AssetsView
{
    private sealed record PictureItem(string Category, Picture Picture, IntakeKind Intake, long Bytes);
    private BrowserState _pictures = new();
    private Action? _refreshPictures;
    private Action<string, string>? _navigatePicture;
    internal IReadOnlyList<PictureSectionView> PictureSections { get; private set; } = [];
    internal string? CurrentPicture => _pictures.File;

    private Control BuildPicturesTab(AssetLibrary library, AssetUsage? usage)
    {
        var state = _pictures;
        (string Label, string Folder, IReadOnlyList<Picture> Pictures, UseKind? Kind, IntakeKind Intake)[] kinds =
        [
            ("배경", AssetProject.BackgroundsFolder, library.Backgrounds, UseKind.Background, IntakeKind.Background),
            ("컷인 판", AssetProject.CutInPanelsFolder, library.CutInPanels, UseKind.CutInPanel, IntakeKind.CutInPanel),
            ("팝업", AssetProject.PopupsFolder, library.Popups, UseKind.Popup, IntakeKind.Popup),
            ("이모지", AssetProject.EmojisFolder, library.Emojis, null, IntakeKind.Emoji),
        ];
        var entries = new List<PictureItem>();
        var navigation = new StackPanel { Spacing = 7 };
        var categories = new Dictionary<(string Category, string Folder), Button>();
        var branches = new Dictionary<(string Category, string Folder), (StackPanel Children, Button Toggle)>();
        var prev = ActionButton("←");
        var next = ActionButton("→");
        var up = ActionButton("↑");
        ToolTip.SetTip(prev, "뒤로 (Alt + ←)");
        ToolTip.SetTip(next, "앞으로 (Alt + →)");
        ToolTip.SetTip(up, "상위 폴더");
        var crumbs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var path = new ScrollViewer { Content = crumbs,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var filter = new ComboBox { ItemsSource = new[] { "모두", "즐겨찾기", "최근 선택", "사용 중", "미사용" },
            SelectedIndex = state.Filter, FontSize = 12, Name = "PictureFilter" };
        bool restoring = false;
        var places = new Dictionary<string, Control>();
        var visible = new Dictionary<Button, PictureItem>();
        var inspector = new ContentControl();
        var count = Hint("");
        var empty = Hint("");
        var actions = new ContentControl();
        var search = new TextBox { Text = state.Query, PlaceholderText = "이름 검색", FontSize = 12, MinWidth = 82 };
        var order = new ComboBox { ItemsSource = new[] { "이름순", "해상도순", "용량순" }, SelectedIndex = state.Sort, FontSize = 12 };
        var view = new ComboBox { ItemsSource = new[] { "작게", "보통", "크게", "목록" }, SelectedIndex = state.View, FontSize = 12 };
        var rows = new ListBox { Background = Brushes.Transparent, Padding = new Thickness(0), AutoScrollToSelectedItem = false };
        var preview = new ImageViewer();
        ReplacementDrop(preview);
        var browser = new DockPanel();
        var large = new ContentControl();
        var center = new Grid { Children = { browser, large } };
        var browse = new Grid { Children = { rows, empty } };
        List<PictureItem> filtered = [];
        int columns = 0;
        bool expanded = false;
        Finding? missing = null;
        var back = new Button { Content = "← 목록" };
        var zoomPane = Below(Tools(back, Caption("원본 보기")), preview);
        back.Click += (_, _) => Expand(false);

        void Category(string label, int total, Action<IReadOnlyList<string>>? take)
        {
            var button = ActionButton($"{label}   {total}", () => Navigate(label, null));
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            categories[(label, "")] = button;
            if (take == null) navigation.Children.Add(button);
            else
            {
                var zone = DropZone($"그림 {label}", button, take);
                zone.Padding = new Thickness(0);
                navigation.Children.Add(zone);
            }
        }
        Category("전체", library.PictureCount, null);
        foreach (var kind in kinds)
        {
            string zone = $"그림 {kind.Label}";
            places[kind.Label] = Tools(PlaceButton(zone, AssetsPath(kind.Folder)),
                PickButton($"{kind.Label} 가져오기", false, files => OpenIntake(IntakeTarget.Pictures(library, kind.Intake), files)));
            Category(kind.Label, kind.Pictures.Count, files => OpenIntake(IntakeTarget.Pictures(library, kind.Intake), files));
            var folders = PictureFolders(AssetsPath(kind.Folder)).ToLookup(FolderOf);
            AddFolders("", navigation);
            void AddFolders(string parent, StackPanel container)
            {
                foreach (var folder in folders[parent])
                {
                    var button = ActionButton(Path.GetFileName(folder), () => Go(new(kind.Label, folder, "", 0, null)));
                    button.HorizontalAlignment = HorizontalAlignment.Stretch;
                    button.HorizontalContentAlignment = HorizontalAlignment.Left;
                    ToolTip.SetTip(button, folder);
                    categories[(kind.Label, folder)] = button;
                    var zoneFolder = DropZone($"그림 {kind.Label}/{folder}", button, files =>
                        OpenIntake(IntakeTarget.Pictures(library, kind.Intake).InFolder(folder), files));
                    zoneFolder.Padding = new Thickness(0);
                    var child = new StackPanel { Spacing = 4, Margin = new Thickness(12, 0, 0, 0) };
                    container.Children.Add(child);
                    if (!folders.Contains(folder)) { child.Children.Add(zoneFolder); continue; }
                    var nested = new StackPanel { Spacing = 4, IsVisible = false };
                    var toggle = ActionButton("▸");
                    toggle.Padding = new Thickness(5, 4);
                    ToolTip.SetTip(toggle, "하위 폴더 펼치기 / 접기");
                    toggle.Click += (_, _) =>
                    {
                        nested.IsVisible = !nested.IsVisible;
                        toggle.Content = nested.IsVisible ? "▾" : "▸";
                    };
                    branches[(kind.Label, folder)] = (nested, toggle);
                    child.Children.Add(Columns("Auto,*", toggle, zoneFolder));
                    child.Children.Add(nested);
                    AddFolders(folder, nested);
                }
            }
            foreach (var picture in kind.Pictures)
            {
                entries.Add(new(kind.Label, picture, kind.Intake, SizeOf(picture.File)));
                _removables[(zone, picture.Key)] = AssetRemoval.ForPicture(library, kind.Label, kind.Kind, picture);
            }
        }
        navigation.Children.Add(Hint("폴더에 PNG를 끌어 놓으세요."));
        int TileWidth() => state.View switch { 0 => 106, 1 => 152, _ => 200 };

        void UpdateHighlights()
        {
            foreach (var (button, item) in visible)
                button.Background = state.Selected.Contains(item.Picture.File) ? Active : CardBrush;
            count.Text = $"{filtered.Count}개  ·  {state.Selected.Count}개 선택";
        }

        string Favorite(PictureItem item) => $"image/{item.Intake}/{item.Picture.Key}";
        bool Used(PictureItem item)
        {
            var target = _removables[($"그림 {item.Category}", item.Picture.Key)];
            return target.Use is { } kind ? usage!.UsesOf(kind, target.Key).Count > 0
                : usage!.UsesOf(UseKind.EmojiImage, target.Key).Count > 0 || target.EmojiNames!.Any(name => usage!.UsesOf(UseKind.Emoji, name).Count > 0);
        }
        void ShowDetails()
        {
            UpdateHighlights();
            if (missing != null)
            {
                inspector.Content = Hint("누락된 이미지입니다. 가져올 파일과 대본 위치를 확인하세요.");
                return;
            }
            var entry = filtered.FirstOrDefault(i => i.Picture.File == state.File);
            if (entry == null)
            {
                inspector.Content = Hint("이미지를 선택하세요.");
                expanded = false;
                large.Content = null;
                browser.IsVisible = true;
                return;
            }

            var p = entry.Picture;
            var target = _removables[($"그림 {entry.Category}", p.Key)];
            var info = new StackPanel { Spacing = 10, Margin = new Thickness(0,0,10,0) };
            var title = Caption(p.Key, 15);
            ToolTip.SetTip(title, p.Key);
            var favorite = ActionButton(_favorites.Contains(Favorite(entry)) ? "★ 해제" : "☆ 즐겨찾기", () =>
            {
                ToggleFavorite(Favorite(entry));
                Filter();
            });
            info.Children.Add(Columns("*,Auto", title, favorite));
            var thumb = ActionButton("", () => Expand(true));
            thumb.HorizontalAlignment = HorizontalAlignment.Stretch;
            thumb.Content = Thumbnails.Create(p.File, 235, 135, 560);
            ToolTip.SetTip(thumb, "확대 보기");
            thumb.Name = "PictureDrop";
            ReplacementDrop(thumb, p.File);
            info.Children.Add(thumb);
            info.Children.Add(Hint($"{entry.Category}   ·   {p.Width} × {p.Height}   ·   {FileSize(p.File)}"));
            info.Children.Add(OriginInfo(p.File));
            info.Children.Add(Caption("대본 키"));
            info.Children.Add(new SelectableTextBlock { Text = p.Key, TextWrapping = TextWrapping.Wrap });
            info.Children.Add(Caption("사용처"));
            info.Children.Add(ReferenceList(target));
            info.Children.Add(Hint(AssetProject.Relative(library.Project, p.File)));
            var copy = ActionButton("선택 키 복사", async () =>
            {
                if (_owner?.Clipboard is not { } clipboard) return;
                var keys = filtered.Where(i => state.Selected.Contains(i.Picture.File)).Select(i => i.Picture.Key).ToArray();
                try
                {
                    await clipboard.SetTextAsync(string.Join(Environment.NewLine, keys));
                    SetStatus($"키 {keys.Length}개를 복사했습니다.");
                }
                catch (Exception e) { SetStatus($"클립보드에 복사할 수 없습니다. {e.Message}"); }
            });
            info.Children.Add(Tools(ActionButton(expanded ? "목록 보기" : "확대 보기", () => Expand(!expanded)), copy,
                ActionButton("탐색기에서 보기", () => Reveal(new FolderSpot(p.File, true)))));
            if (entry.Intake == IntakeKind.Background && _standBackgroundBox != null)
                info.Children.Add(ActionButton("인물 미리보기 배경으로 선택", () => { ChooseStand(background: p.Key); _selectPlacement?.Invoke(); SelectTab(0); }));
            if (state.Selected.Count == 1)
            {
                var replace = ReplaceButton("교체…", "ReplacePicture");
                replace.IsEnabled = CanReplace(p.File);
                info.Children.Add(Tools(replace,
                    ActionButton("삭제…", () => StartRemoval(target))));
            }
            inspector.Content = Scroll(info);
            if (expanded) preview.ShowImage(p.File, p.Width, p.Height);
        }

        void Expand(bool show)
        {
            expanded = show;
            browser.IsVisible = !show;
            large.Content = show ? zoomPane : null;
            ShowDetails();
        }

        void Select(PictureItem item, KeyModifiers modifiers)
        {
            string file = item.Picture.File;
            if (modifiers.HasFlag(KeyModifiers.Shift) && state.File != null)
            {
                int a = filtered.FindIndex(i => i.Picture.File == state.File);
                int b = filtered.IndexOf(item);
                if (a >= 0 && b >= 0)
                    for (int i = Math.Min(a,b); i <= Math.Max(a,b); i++) state.Selected.Add(filtered[i].Picture.File);
            }
            else if (modifiers.HasFlag(KeyModifiers.Control))
            {
                if (!state.Selected.Add(file) && state.Selected.Count > 1) state.Selected.Remove(file);
            }
            else
            {
                state.Selected.Clear();
                state.Selected.Add(file);
            }
            state.File = state.Selected.Contains(file) ? file : state.Selected.First();
            state.Visit(state.File);
            ShowDetails();
        }

        Control Tile(PictureItem entry)
        {
            var p = entry.Picture;
            bool list = state.View == 3;
            int width = TileWidth();
            KeyModifiers keys = default;
            Button tile = ActionButton("", () => { Select(entry, keys); keys = default; });
            tile.Background = state.Selected.Contains(p.File) ? Active : CardBrush;
            tile.Padding = new Thickness(6);
            tile.Margin = new Thickness(0, 0, 6, 6);
            tile.HorizontalAlignment = HorizontalAlignment.Stretch;
            tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            var image = Thumbnails.Create(p.File, list ? 66 : width - 20, list ? 44 : (width - 20) * 0.61);
            var title = Caption((_favorites.Contains(Favorite(entry)) ? "★ " : "") + p.Key.Split('/')[^1], 12);
            var dimensions = Hint($"{p.Width} × {p.Height}");
            if (list) tile.Content = Columns("66,*", image, new StackPanel { Children = { title, dimensions } });
            else
            {
                tile.Width = width - 6;
                tile.Content = new StackPanel { Spacing = 4, Children = { image, title, dimensions } };
            }
            ToolTip.SetTip(tile, $"{entry.Category} · {p.Key}");
            tile.AttachedToVisualTree += (_, _) => { visible[tile] = entry; tile.Background = state.Selected.Contains(p.File) ? Active : CardBrush; };
            tile.DetachedFromVisualTree += (_, _) => visible.Remove(tile);
            tile.AddHandler(PointerPressedEvent, (_, e) => keys = e.KeyModifiers, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            tile.DoubleTapped += (_, _) => { Select(entry, default); Expand(true); };
            ReplacementDrop(tile, p.File);
            Removable(tile, $"그림 {entry.Category}", p.Key, _removables[($"그림 {entry.Category}", p.Key)]);
            return tile;
        }

        // 가상화된 행마다 현재 폭에 맞는 수의 그림만 만든다.
        rows.ItemTemplate = new FuncDataTemplate<PictureItem[]>((items, _) =>
        {
            if (items is null) return new Border();
            if (items.Length == 1 && state.View == 3) return Tile(items[0]);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var item in items) row.Children.Add(Tile(item));
            return row;
        });
        void Arrange(bool force)
        {
            int n = state.View == 3 ? 1 : Math.Max(1, (int)((rows.Bounds.Width - 42) / TileWidth()));
            if (!force && n == columns) return;
            columns = n;
            rows.ItemsSource = null;
            rows.ItemsSource = filtered.Chunk(n).ToList();
            int i = filtered.FindIndex(e => e.Picture.File == state.File);
            if (i >= 0) rows.ScrollIntoView(i / n);
        }

        void Filter()
        {
            var matches = entries.Where(e => (state.Category == "전체" || e.Category == state.Category) &&
                (state.Folder == "" || e.Picture.Key.StartsWith(state.Folder.Normalize() + "/", StringComparison.OrdinalIgnoreCase)) &&
                e.Picture.Key.Contains(state.Query.Trim(), StringComparison.OrdinalIgnoreCase));
            bool unknown = state.Filter >= 3 && (_matching || usage == null || _match!.Problems.Count > 0);
            matches = state.Filter switch
            {
                1 => matches.Where(e => _favorites.Contains(Favorite(e))),
                2 => matches.Where(e => state.Recent.Contains(e.Picture.File)),
                3 or 4 => unknown ? [] : matches.Where(e => Used(e) == (state.Filter == 3)),
                _ => matches
            };
            filtered = matches.OrderByDescending(e => state.Filter == 2 ? -state.Recent.IndexOf(e.Picture.File) : state.Sort switch
            {
                1 => (long)e.Picture.Width * e.Picture.Height, 2 => e.Bytes, _ => 0L
            }).ThenBy(e => e.Picture.Key, StringComparer.Ordinal).ToList();
            if (unknown && _matching)
            {
                empty.Text = "대본 검사 중…";
                empty.IsVisible = true;
                Arrange(true);
                ShowDetails();
                return;
            }
            var available = filtered.Select(e => e.Picture.File).ToHashSet();
            state.Selected.IntersectWith(available);
            if (state.File == null || !available.Contains(state.File))
                state.File = state.Selected.FirstOrDefault() ?? filtered.FirstOrDefault()?.Picture.File;
            if (state.File != null) state.Selected.Add(state.File);
            empty.Text = unknown ? "대본 검사 완료 후 사용할 수 있습니다." :
                state.Query.Trim().Length > 0 || state.Filter > 0 ? "조건에 맞는 이미지가 없습니다." : "이 폴더에 등록된 이미지가 없습니다.";
            empty.IsVisible = filtered.Count == 0;
            Arrange(true);
            ShowDetails();
        }

        IntakeTarget CurrentTarget() => IntakeTarget.Pictures(library,
            kinds.First(k => k.Label == state.Category).Intake).InFolder(state.Folder);

        void Go(Location location, bool remember = true)
        {
            if (remember && state.Current != location)
            {
                state.Back.Push(state.Current);
                state.Forward.Clear();
            }
            if (!categories.ContainsKey((location.Category, location.Folder))) location = location with { Folder = "" };
            missing = null;
            expanded = false;
            large.Content = null;
            browser.IsVisible = true;
            restoring = true;
            state.Category = location.Category;
            state.Folder = location.Folder;
            state.File = location.File;
            state.Query = location.Query;
            state.Filter = location.Filter;
            search.Text = state.Query;
            filter.SelectedIndex = state.Filter;
            restoring = false;
            state.Selected.Clear();
            foreach (var pair in categories)
                pair.Value.Background = pair.Key == (state.Category, state.Folder) ? Active : CardBrush;
            foreach (var (key, branch) in branches)
            {
                if (key.Category != state.Category ||
                    !(state.Folder == key.Folder || state.Folder.StartsWith(key.Folder + "/", StringComparison.Ordinal))) continue;
                branch.Children.IsVisible = true;
                branch.Toggle.Content = "▾";
            }
            prev.IsEnabled = state.Back.Count > 0;
            next.IsEnabled = state.Forward.Count > 0;
            up.IsEnabled = state.Category != "전체";
            crumbs.Children.Clear();
            crumbs.Children.Add(ActionButton("전체", () => Navigate("전체", null)));
            if (state.Category != "전체")
            {
                crumbs.Children.Add(ActionButton(state.Category, () => Navigate(state.Category, null)));
                string parent = "";
                foreach (var part in state.Folder.Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    string folder = parent + part;
                    crumbs.Children.Add(ActionButton(part, () => Go(new(state.Category, folder, "", 0, null))));
                    parent = folder + "/";
                }
            }
            Avalonia.Threading.Dispatcher.UIThread.Post(() => path.Offset = new Vector(path.Extent.Width, 0), Avalonia.Threading.DispatcherPriority.Loaded);
            actions.Content = state.Category == "전체" ? Hint("폴더를 선택해 PNG를 가져올 수 있습니다.")
                : state.Folder == "" ? places[state.Category]
                : Tools(ActionButton("탐색기에서 보기", () => Reveal(new FolderSpot(CurrentTarget().Folder, false))),
                    PickButton("PNG", false, files => OpenIntake(CurrentTarget(), files)));
            Filter();
        }

        void History(Stack<Location> from, Stack<Location> to)
        {
            if (!from.TryPop(out var location)) return;
            to.Push(state.Current);
            Go(location, false);
        }
        prev.Click += (_, _) => History(state.Back, state.Forward);
        next.Click += (_, _) => History(state.Forward, state.Back);
        up.Click += (_, _) => Go(new(state.Folder == "" ? "전체" : state.Category, FolderOf(state.Folder), "", 0, null));
        void Navigate(string label, string? key)
        {
            string? file = entries.FirstOrDefault(e => e.Category == label && e.Picture.Key == key)?.Picture.File;
            string folder = key == null ? "" : categories.Keys.FirstOrDefault(k => k.Category == label &&
                string.Equals(k.Folder, FolderOf(key), StringComparison.OrdinalIgnoreCase)).Folder ?? "";
            if (file != null) state.Visit(file);
            Go(new(label, folder, "", 0, file));
        }
        _pictureKeys = e =>
        {
            if (e.KeyModifiers == KeyModifiers.Alt && e.Key is Key.Left or Key.Right)
            {
                if (e.Key == Key.Left) History(state.Back, state.Forward);
                else History(state.Forward, state.Back);
            }
            else if (e.Key == Key.Escape && expanded)
            {
                if (missing != null) Navigate(state.Category, null);
                else Expand(false);
            }
            else if (e.Key == Key.Space && e.KeyModifiers == KeyModifiers.None && state.File != null &&
                e.Source is not (TextBox or ComboBox or Slider)) Expand(!expanded);
            else return;
            e.Handled = true;
        };
        _missingImage = f =>
        {
            Navigate(f.What == "이모지 그림" ? "이모지" : f.What, null);
            missing = f;
            state.File = null;
            state.Selected.Clear();
            browser.IsVisible = false;
            expanded = true;
            large.Content = Pane(Scroll(Below(Tools(ActionButton("← 목록", () => Navigate(state.Category, null))), MissingDetails(f))));
            ShowDetails();
        };
        _navigatePicture = Navigate;
        _refreshPictures = () =>
        {
            usage = AssetUsage.Of(_match);
            PictureSections = kinds.Select(k => new PictureSectionView($"{k.Label} {k.Pictures.Count}",
                k.Pictures.Select(p => p.Key).ToList(),
                k.Pictures.Select(p => k.Kind is { } kind ? usage?.ScenesText(kind, p.Key) ?? "" : "").ToList())).ToList();
            if (state.Filter >= 3 && missing == null) Filter();
            else if (!expanded) ShowDetails();
        };
        rows.SizeChanged += (_, _) =>
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Arrange(false), Avalonia.Threading.DispatcherPriority.Loaded);
        filter.SelectionChanged += (_, _) => { if (restoring) return; state.Filter = filter.SelectedIndex; Filter(); };
        search.TextChanging += (_, _) => { if (restoring) return; state.Query = search.Text ?? ""; Filter(); };
        order.SelectionChanged += (_, _) => { state.Sort = order.SelectedIndex; Filter(); };
        view.SelectionChanged += (_, _) => { state.View = view.SelectedIndex; Arrange(true); };
        var bar = new StackPanel { Spacing = 7, Margin = new Thickness(0, 0, 0, 8),
            Children = { Columns("Auto,Auto,Auto,*", prev, next, up, path),
                Columns("*,Auto,Auto,Auto", search, filter, order, view), Columns("*,Auto", actions, count) } };
        DockPanel.SetDock(bar, Dock.Top);
        browser.Children.Add(bar);
        var drop = DropZone(null, browse, files =>
        {
            if (state.Category == "전체") SetStatus("왼쪽의 배경, 컷인 판, 팝업 또는 이모지에 PNG를 놓으세요.");
            else OpenIntake(CurrentTarget(), files);
        });
        drop.Padding = new Thickness(0);
        browser.Children.Add(drop);
        Go(state.Current, false);
        _refreshPictures();
        return Workspace(Pane(Scroll(navigation)), center, Pane(inspector), 1);
    }

    private static long SizeOf(string file)
    {
        try { return new FileInfo(file).Length; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
    }
}
