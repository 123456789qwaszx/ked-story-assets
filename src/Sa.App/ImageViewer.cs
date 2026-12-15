using Avalonia;
using Avalonia.Controls;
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
    private Image? _image;
    private int _width, _height;
    private double _scale;
    private Point _offset;
    private Point? _last;
    private bool _fit = true;
    private bool _crop;
    private static readonly IBrush Checker = new DrawingBrush
    {
        Drawing = new DrawingGroup { Children =
        {
            new GeometryDrawing { Brush = Brushes.DimGray, Geometry = new RectangleGeometry(new Rect(0,0,24,24)) },
            new GeometryDrawing { Brush = Brushes.Gray, Geometry = new RectangleGeometry(new Rect(0,0,12,12)) },
            new GeometryDrawing { Brush = Brushes.Gray, Geometry = new RectangleGeometry(new Rect(12,12,12,12)) }
        }},
        DestinationRect = new RelativeRect(0, 0, 24, 24, RelativeUnit.Absolute), TileMode = TileMode.Tile
    };

    public ImageViewer(bool portrait = false)
    {
        Button Tool(string label, Action run)
        {
            Button button = new() { Content = label, Padding = new Thickness(8, 4), FontSize = 12 };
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
        WrapPanel tools = new() { Margin = new Thickness(0, 0, 0, 6) };
        tools.Children.Add(Tool("맞춤", () => Fit(false)));
        tools.Children.Add(Tool("1:1", () => Zoom(1, new Rect(_view.Bounds.Size).Center)));
        if (portrait) tools.Children.Add(Tool("얼굴", () => Fit(true)));
        tools.Children.Add(backdrop);
        tools.Children.Add(_zoom);
        foreach (Control c in tools.Children) c.Margin = new Thickness(0, 0, 5, 2);
        SetDock(tools, Dock.Top);
        Children.Add(tools);
        Children.Add(new Panel { Children = { _view, _message } });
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

    public void ShowImage(string? file, int width, int height)
    {
        _view.Children.Clear();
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
        Fit(_crop);
    }

    private void Fit(bool crop)
    {
        _crop = crop;
        _fit = true;
        if (_image is null || _view.Bounds.Width <= 0 || _view.Bounds.Height <= 0) return;
        _scale = Math.Min(_view.Bounds.Width / _width, _view.Bounds.Height / _height) * (crop ? 2.8 : 1);
        _offset = new Point((_view.Bounds.Width - _width * _scale) / 2,
            crop ? 0 : (_view.Bounds.Height - _height * _scale) / 2);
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
        _zoom.Text = $"{_scale:P0}";
    }
}
