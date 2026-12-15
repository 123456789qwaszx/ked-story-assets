using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sa.App;

/// <summary>PNG 원본 전용. 무대 배율이나 기준점은 Player만 적용한다.</summary>
internal sealed class ImageViewer : DockPanel
{
    private readonly Canvas _view = new() { ClipToBounds = true };
    private readonly TextBlock _zoom = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _message = new() { HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextWrapping = TextWrapping.Wrap };
    private readonly ImageGuides _guides = new() { IsHitTestVisible = false };
    private Image? _image, _reference;
    private int _refWidth, _refHeight;
    private string? _file;
    private string _label = "";
    private readonly StackPanel _comparison = new() { IsVisible = false, Orientation = Orientation.Horizontal };
    private readonly Slider _mix = new() { Classes = { "compact" }, Minimum = 0, Maximum = 100, Width = 88, Height = 32 };
    private readonly TextBlock _names = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
    private string _pinned = "";
    private int _width, _height;
    private double _scale;
    private Point _offset;
    private Point? _last;
    private bool _fit = true;
    private bool _crop;
    private readonly StackPanel _tools = new() { Orientation = Orientation.Horizontal };
    private readonly Button _pin = new() { Content = "기준 지정", FontSize = SilverStyle.Detail };
    private readonly Button _more = new() { Content = "보기 ▾", FontSize = SilverStyle.Detail };
    private static readonly IBrush Checker = new DrawingBrush
    {
        Drawing = new DrawingGroup { Children =
        {
            new GeometryDrawing { Brush = SilverStyle.Brush("#292D34"), Geometry = new RectangleGeometry(new Rect(0,0,24,24)) },
            new GeometryDrawing { Brush = SilverStyle.Brush("#333840"), Geometry = new RectangleGeometry(new Rect(0,0,12,12)) },
            new GeometryDrawing { Brush = SilverStyle.Brush("#333840"), Geometry = new RectangleGeometry(new Rect(12,12,12,12)) }
        }},
        DestinationRect = new RelativeRect(0, 0, 24, 24, RelativeUnit.Absolute), TileMode = TileMode.Tile
    };

    public ImageViewer(bool portrait = false)
    {
        Button Tool(string label, Action run)
        {
            Button button = new() { Content = label, Padding = new Thickness(7, 3), FontSize = SilverStyle.Detail };
            button.Click += (_, _) => run();
            return button;
        }

        ComboBox backdrop = new() { ItemsSource = new[] { "투명", "검정", "흰색" }, SelectedIndex = 0,
            FontSize = 12, MinWidth = 72 };
        _view.Background = Checker;
        backdrop.SelectionChanged += (_, _) => _view.Background = backdrop.SelectedIndex switch
        {
            1 => Brushes.Black, 2 => Brushes.White, _ => Checker
        };
        var tools = _tools;
        tools.Background = SilverStyle.Brush("#2C3137");
        _message.Foreground = Brushes.White;
        var minus = Tool("−", () => Zoom(_scale / 1.2, new Rect(_view.Bounds.Size).Center));
        var plus = Tool("＋", () => Zoom(_scale * 1.2, new Rect(_view.Bounds.Size).Center));
        tools.Children.Add(minus);
        tools.Children.Add(_zoom);
        tools.Children.Add(plus);
        SizeChanged += (_, _) => minus.IsVisible = plus.IsVisible = Bounds.Width >= 500;
        tools.Children.Add(Tool("맞춤", () => Fit(false)));
        tools.Children.Add(Tool("1:1", () => Zoom(1, new Rect(_view.Bounds.Size).Center)));
        if (portrait) tools.Children.Add(Tool("얼굴 확대", () => Fit(true)));
        tools.Children.Add(backdrop);
        _zoom.MaxWidth = 50;
        _zoom.Foreground = Brushes.White;
        if (portrait)
        {
            _pin.Click += (_, _) => Pin();
            tools.Children.Add(_pin);
            ToolTip.SetTip(_pin, "현재 표정을 A로 고정한 뒤 다른 표정과 비교합니다.");
            var background = new ComboBox { ItemsSource = backdrop.ItemsSource, SelectedIndex = 0 };
            background.SelectionChanged += (_, _) => backdrop.SelectedIndex = background.SelectedIndex;
            backdrop.SelectionChanged += (_, _) => background.SelectedIndex = backdrop.SelectedIndex;
            _more.Flyout = new Flyout { Content = new StackPanel { Spacing = 6, Children =
            {
                SilverStyle.Horizontal(4, Tool("맞춤", () => Fit(false)), Tool("1:1", () => Zoom(1, new Rect(_view.Bounds.Size).Center)),
                    Tool("얼굴 확대", () => Fit(true))), background, Tool("기준 교체", Pin)
            }} };
            SizeChanged += (_, _) => ArrangeComparison();
            _mix.ValueChanged += (_, _) => Blend();
            _names.MaxWidth = 112;
            _names.TextTrimming = TextTrimming.CharacterEllipsis;
            _comparison.Children.Add(_names);
            _comparison.Children.Add(Tool("A", () => _mix.Value = 0));
            _comparison.Children.Add(_mix);
            _comparison.Children.Add(Tool("B", () => _mix.Value = 100));
            _comparison.Children.Add(Tool("겹치기", () => _mix.Value = 50));
            _comparison.Children.Add(Tool("해제", ClearPin));
            _comparison.Children.Add(_more);
            foreach (Control c in _comparison.Children) c.Margin = new Thickness(0, 0, 5, 3);
            SetDock(_comparison, Dock.Top);
        }
        foreach (Control c in tools.Children)
        {
            c.Margin = new Thickness(5, 5, 0, 5);
            if (c is Button b)
            {
                b.Background = SilverStyle.Brush("#3B4249");
                b.Foreground = Brushes.White;
                b.Classes.Add("rail");
            }
        }
        SetDock(tools, Dock.Top);
        Children.Add(tools);
        if (portrait) Children.Add(_comparison);
        _guides.IsVisible = portrait;
        Children.Add(new Panel { ClipToBounds = true, Children = { _view, _guides, _message } });
        _view.SizeChanged += (_, _) => { if (_fit) Fit(_crop); };
        _view.PointerWheelChanged += (_, e) =>
        {
            Zoom(_scale * Math.Pow(1.16, e.Delta.Y), e.GetPosition(_view));
            e.Handled = true;
        };
        _view.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(_view).Properties.IsLeftButtonPressed) return;
            _last = e.GetPosition(_view);
            e.Pointer.Capture(_view);
        };
        _view.PointerMoved += (_, e) =>
        {
            if (_last is not { } last) return;
            Point next = e.GetPosition(_view);
            _offset += next - last;
            _last = next;
            _fit = false;
            Place();
        };
        _view.PointerReleased += (_, e) => { _last = null; e.Pointer.Capture(null); };
        _view.PointerCaptureLost += (_, _) => _last = null;
        _view.DoubleTapped += (_, _) => Fit(false);
    }

    private void ArrangeComparison()
    {
        bool compact = Bounds.Width < 650 || Bounds.Height < 320;
        _tools.IsVisible = !compact || !_comparison.IsVisible;
        _more.IsVisible = compact;
        _mix.Width = Bounds.Width < 460 ? 52 : 88;
        _names.MaxWidth = Bounds.Width < 460 ? 110 : 134;
        _pin.Content = _comparison.IsVisible ? "기준 교체" : "기준 지정";
    }

    private void ClearPin()
    {
        if (_reference != null) _view.Children.Remove(_reference);
        _reference = null;
        _refWidth = _refHeight = 0;
        _comparison.IsVisible = false;
        ArrangeComparison();
        if (_image != null) _image.Opacity = 1;
        if (_fit) Fit(_crop);
    }

    private void Pin()
    {
        if (_file == null) return;
        ClearPin();
        _pinned = _label;
        _refWidth = _width;
        _refHeight = _height;
        _reference = Thumbnails.Create(_file, _width, _height, Math.Min(8192, Math.Max(_width, _height)));
        _reference.Stretch = Stretch.Fill;
        _view.Children.Insert(0, _reference);
        _comparison.IsVisible = true;
        ArrangeComparison();
        _mix.Value = 50;
        Blend();
        Place();
    }

    private void Blend()
    {
        if (_reference == null || _image == null) return;
        double mix = _mix.Value / 100;
        _reference.Opacity = mix >= 1 ? 0 : 1;
        _image.Opacity = mix;
        _names.Text = $"A {_pinned}   B {_label}";
        ToolTip.SetTip(_names, $"{_names.Text} · {mix:P0}");
    }

    public void ShowImage(string? file, int width, int height, string label = "")
    {
        _guides.Show(default, 0);
        _file = file;
        _label = label;
        if (_image != null) _view.Children.Remove(_image);
        _image = null;
        _zoom.Text = "";
        _message.Text = file == null ? "이미지가 없습니다" : "";
        if (file == null) return;
        _width = width;
        _height = height;
        _image = Thumbnails.Create(file, width, height, Math.Min(8192, Math.Max(width, height)),
            ok => _message.Text = ok ? "" : "이미지를 읽을 수 없습니다");
        _image.Stretch = Stretch.Fill;
        _view.Children.Add(_image);
        Blend();
        if (_reference == null || _fit) Fit(_crop);
        else Place();
    }

    private void Fit(bool crop)
    {
        _crop = crop;
        _fit = true;
        if (_image is null || _view.Bounds.Width <= 0 || _view.Bounds.Height <= 0) return;
        int width = Math.Max(_width, _refWidth), height = Math.Max(_height, _refHeight);
        bool ruler = _guides.IsVisible && _view.Bounds.Height >= 220 && _view.Bounds.Width >= 475;
        double inset = ruler ? 18 : 0;
        _scale = Math.Min((_view.Bounds.Width - inset) / width, (_view.Bounds.Height - inset) / height)
            * (crop ? 2.8 : ruler ? 0.93 : 1);
        _offset = new Point((_view.Bounds.Width - width * _scale) / 2,
            crop ? inset : (_view.Bounds.Height + inset - height * _scale) / 2);
        Place();
    }

    private void Zoom(double scale, Point center)
    {
        if (_image is null || _scale <= 0) return;
        _fit = false;
        scale = Math.Clamp(scale, 0.01, 12);
        _offset = center - (center - _offset) * (scale / _scale);
        _scale = scale;
        Place();
    }

    private void Place()
    {
        if (_image is null) return;
        _image.Width = _width * _scale;
        _image.Height = _height * _scale;
        Canvas.SetLeft(_image, _offset.X);
        Canvas.SetTop(_image, _offset.Y);
        if (_reference != null)
        {
            _reference.Width = _refWidth * _scale;
            _reference.Height = _refHeight * _scale;
            Canvas.SetLeft(_reference, _offset.X);
            Canvas.SetTop(_reference, _offset.Y);
        }
        _guides.Show(new Rect(_offset, new Size(_image.Width, _image.Height)), _scale);
        _zoom.Text = $"{_scale * 100:0.#}%";
    }
}
