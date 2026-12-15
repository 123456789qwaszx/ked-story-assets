using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow
{
    private int _tileSize = 1;
    private bool _faceGrid, _cropThumbs = true;
    private Action? _refreshPalette;
    private Action? _renameFace;
    private Action<double>? _sizePalette;

    private static Canvas FaceImage(Expression face, double width, double height, bool crop)
    {
        var image = Thumbnails.Create(face.File, width, height, 360);
        if (crop)
        {
            double scale = Math.Min(width / face.Width, height / face.Height) * 2.8;
            image.Width = face.Width * scale;
            image.Height = face.Height * scale;
            Canvas.SetLeft(image, (width - image.Width) / 2);
        }
        return new Canvas { Width = width, Height = height, ClipToBounds = true, Children = { image } };
    }

    private Control FacePalette(Character character, ComboBox outfits, ComboBox faces)
    {
        var edit = _edit!;
        var search = new TextBox { PlaceholderText = "표정 번호 · 이름", FontSize = 12, MinWidth = 72 };
        var star = ActionButton("★");
        ToolTip.SetTip(star, "즐겨찾기만 보기");
        bool starred = false;
        var size = new ComboBox { ItemsSource = new[] { "작게", "보통", "크게" }, SelectedIndex = _tileSize,
            FontSize = 12, MinWidth = 70 };
        var grid = ActionButton("격자");
        var crop = ActionButton("얼굴");
        ToolTip.SetTip(crop, "썸네일 얼굴 확대");
        var add = PickButton("표정 PNG", false, files =>
        {
            if (outfits.SelectedItem is string key) OpenIntake(IntakeTarget.Outfit(character, key), files);
        });
        var tools = Columns("*,Auto,Auto,Auto,Auto,Auto", search, star, crop, size, grid, add);
        var content = new ContentControl();
        var palette = Below(tools, content);
        palette.Margin = new Thickness(0, 7, 0, 0);
        var pages = new Dictionary<string, (Control Page, Panel Tiles, TextBlock Empty, ScrollViewer Scroll)>();
        var all = new Dictionary<(string Outfit, string Code), (Button Button, TextBox Box, TextBlock Caption, Panel Tile, Expression Face)>();
        double maxHeight = 500;

        string Fav(string outfit, string code) => $"portrait/{character.Key}/{outfit}/{code}";
        string Name(string code) => edit.ExpressionNames.GetValueOrDefault(code, "");
        void Rename(Button button, TextBox box)
        {
            if (!edit.Editable) return;
            button.IsVisible = false;
            box.IsVisible = true;
            box.Focus();
            box.SelectAll();
        }
        foreach (var outfit in character.Outfits)
        {
            var scroll = new ScrollViewer { Margin = new Thickness(0, 3, 0, 0) };
            var empty = Hint("일치하는 표정이 없습니다.");
            void Take(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Outfit(character, outfit.Key), files);
            var zone = DropZone($"옷 {outfit.Key}", new Grid { Children = { scroll, empty } }, Take);
            zone.Padding = new Thickness(0);
            pages[outfit.Key] = (zone, new StackPanel(), empty, scroll);
            _removables[("옷", outfit.Key)] = AssetRemoval.ForOutfit(character, outfit);
            foreach (var face in outfit.Expressions)
            {
                string code = face.Code;
                var label = Caption(code, 11);
                var box = NameEditor(code);
                var button = ActionButton(code, () =>
                {
                    faces.SelectedItem = code;
                    SetScope(2);
                });
                button.Padding = new Thickness(3);
                button.VerticalAlignment = VerticalAlignment.Top;
                var tile = new Grid { Margin = new Thickness(0, 0, 5, 4), Children = { button, box } };
                box.VerticalAlignment = VerticalAlignment.Center;
                box.LostFocus += (_, _) => { box.IsVisible = false; button.IsVisible = true; Refresh(); };
                box.KeyDown += (_, e) =>
                {
                    if (e.Key is Key.Enter or Key.Escape) { search.Focus(); e.Handled = true; }
                };
                box.TextChanging += (_, _) => label.Text = Label(outfit.Key, code);
                button.DoubleTapped += (_, _) => Rename(button, box);
                Removable(button, "표정", $"{outfit.Key}/{code}", AssetRemoval.ForExpression(character, outfit, face));
                string id = Fav(outfit.Key, code);
                var pin = new MenuItem { Header = _favorites.Contains(id) ? "즐겨찾기 해제" : "즐겨찾기 추가" };
                pin.Click += (_, _) =>
                {
                    ToggleFavorite(id);
                    pin.Header = _favorites.Contains(id) ? "즐겨찾기 해제" : "즐겨찾기 추가";
                    Refresh();
                };
                button.ContextMenu!.Items.Insert(0, pin);
                button.ContextMenu.Items.Insert(1, new MenuItem { Header = "이름 편집", IsEnabled = edit.Editable });
                ((MenuItem)button.ContextMenu.Items[1]!).Click += (_, _) => Rename(button, box);
                all[(outfit.Key, code)] = (button, box, label, tile, face);
            }
        }

        string Label(string o, string c) => (_favorites.Contains(Fav(o, c)) ? "★ " : "") + $"{c}  {Name(c)}".TrimEnd();

        void Refresh()
        {
            if (outfits.SelectedItem is not string current || !pages.TryGetValue(current, out var page)) return;
            content.Content = page.Page;
            int count = 0;
            foreach (var (key, item) in all)
            {
                if (key.Outfit != current) continue;
                string code = key.Code;
                var label = item.Caption.Text = Label(current, code);
                ToolTip.SetTip(item.Button, label + " · 두 번 클릭해 이름 편집");
                bool selected = code == faces.SelectedItem as string;
                item.Button.Background = selected ? Active : CardBrush;
                bool visible = item.Box.IsVisible || ((!starred || _favorites.Contains(Fav(current, code)))
                    && label.Contains(search.Text?.Trim() ?? "", StringComparison.OrdinalIgnoreCase));
                item.Tile.IsVisible = visible;
                if (visible) count++;
                if (visible && selected) Dispatcher.UIThread.Post(() => item.Tile.BringIntoView(), DispatcherPriority.Loaded);
            }
            page.Empty.IsVisible = count == 0;
            star.Background = starred ? Active : CardBrush;
        }

        void Arrange()
        {
            grid.Content = _faceGrid ? "한 줄" : "격자";
            crop.Background = _cropThumbs ? Active : CardBrush;
            int width = new[] { 56, 78, 110 }[_tileSize];
            int height = (int)(width * 0.83);
            foreach (var (key, page) in pages)
            {
                page.Tiles.Children.Clear();
                Panel tiles = _faceGrid ? new WrapPanel() : new StackPanel { Orientation = Orientation.Horizontal };
                page.Scroll.HorizontalScrollBarVisibility = _faceGrid ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
                page.Scroll.VerticalScrollBarVisibility = _faceGrid ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
                page.Scroll.Content = tiles;
                foreach (var item in all.Where(p => p.Key.Outfit == key).Select(p => p.Value))
                {
                    if (item.Button.Content is Panel previous) previous.Children.Clear();
                    item.Tile.Width = width + 10;
                    item.Button.Content = new StackPanel { Children = { FaceImage(item.Face, width, height, _cropThumbs), item.Caption } };
                    tiles.Children.Add(item.Tile);
                }
                pages[key] = (page.Page, tiles, page.Empty, page.Scroll);
            }
            Fit();
            Refresh();
        }

        void Fit()
        {
            double limit = Math.Max(0, maxHeight - 178);
            palette.IsVisible = limit >= 90;
            palette.Height = Math.Min(limit, _faceGrid ? maxHeight * 0.49 : new[] { 123, 142, 168 }[_tileSize]);
        }
        _sizePalette = height => { maxHeight = height; Fit(); };
        _refreshPalette = Refresh;
        _renameFace = () =>
        {
            if (outfits.SelectedItem is string o && faces.SelectedItem is string c && all.TryGetValue((o, c), out var item))
            {
                search.Text = "";
                starred = false;
                Refresh();
                Rename(item.Button, item.Box);
            }
        };
        grid.Click += (_, _) => { _faceGrid = !_faceGrid; Arrange(); };
        crop.Click += (_, _) => { _cropThumbs = !_cropThumbs; Arrange(); };
        size.SelectionChanged += (_, _) => { _tileSize = Math.Max(0, size.SelectedIndex); Arrange(); };
        star.Click += (_, _) => { starred = !starred; Refresh(); };
        search.TextChanging += (_, _) => Refresh();
        Arrange();
        return palette;
    }
}
