using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Sa.Core;
using static Sa.App.Silver.SilverUi;

namespace Sa.App.Silver;

internal enum Framing { Portrait, Full, Placement }
internal readonly record struct Placement(double Scale, Point2 Offset);

// 확대와 전신은 원화 감상용이다. 배치 보기만 플레이어의 기본 1920 × 1080 좌표를 사용한다.
internal sealed class CharacterStage : Grid
{
    private readonly Grid _scene = new() { ClipToBounds = true, Background = Paint("Silver") };
    private readonly Canvas _layer = new() { ClipToBounds = true, Background = Brushes.Transparent };
    private readonly Border _veil = new() { Background = Fade("#FAF8FAF9", "#00F8FAF9"), IsHitTestVisible = false };
    private readonly Image _safe = Layer("SafeArea");
    private readonly Border _axis = new() { Width = 1, Background = Paper, Opacity = .8 };
    private readonly TextBlock _error = Label("", 16, Paper);
    private readonly Border _alert;
    private Image? _figure, _background;
    private Expression? _face;
    private double _center = .5;
    private Placement _value;
    private PlacementFrame _frame;
    private (Point Start, Point2 Offset)? _drag;
    public Framing Mode { get; private set; }
    public event Action<Point2>? Moved;

    public CharacterStage()
    {
        ClipToBounds = true;
        Background = Paint("Graphite");
        _alert = new Border { Child = _error, Background = Ink, Padding = new Thickness(12), IsVisible = false,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center };
        _scene.Children.AddRange([_veil, _layer, _safe, _axis, _alert]);
        _safe.IsHitTestVisible = _axis.IsHitTestVisible = false;
        _safe.IsVisible = _axis.IsVisible = false;
        Children.Add(_scene);
        SizeChanged += (_, _) => ArrangeScene();
        _layer.PointerPressed += (_, e) =>
        {
            if (Mode != Framing.Placement || _frame.Pixel <= 0 || !e.GetCurrentPoint(_layer).Properties.IsLeftButtonPressed) return;
            _drag = (e.GetPosition(_layer), _value.Offset);
            e.Pointer.Capture(_layer);
        };
        _layer.PointerMoved += (_, e) =>
        {
            if (_drag is not { } drag || _frame.Pixel <= 0) return;
            var diff = e.GetPosition(_layer) - drag.Start;
            Moved?.Invoke(_frame.Move(drag.Offset, diff.X, diff.Y));
        };
        _layer.PointerReleased += (_, e) => { _drag = null; e.Pointer.Capture(null); };
        _layer.PointerCaptureLost += (_, _) => _drag = null;
    }

    public void Scene(Picture? picture)
    {
        if (_background != null) _scene.Children.Remove(_background);
        _background = null;
        if (picture == null) return;
        var image = Thumbnails.Create(picture.File, 1, 1, 2048, ok =>
        {
            if (!ok) { _error.Text = "배경을 읽을 수 없습니다"; _alert.IsVisible = true; }
        });
        image.ClearValue(WidthProperty);
        image.ClearValue(HeightProperty);
        image.Stretch = Stretch.UniformToFill;
        _scene.Children.Insert(0, image);
        _background = image;
        ArrangeScene();
    }

    public void ShowFace(Expression face)
    {
        _layer.Children.Clear();
        _face = face;
        _center = .5;
        _alert.IsVisible = false;
        _figure = Thumbnails.Create(face.File, 1, 1, 2560, ok =>
        {
            if (ok && _figure != null) { _center = Center(_figure); ArrangeScene(); }
            if (!ok) { _error.Text = "원화를 읽을 수 없습니다"; _alert.IsVisible = true; }
        });
        _figure.Stretch = Stretch.Fill;
        _layer.Children.Add(_figure);
        ArrangeScene();
    }

    public void View(Framing mode, bool guides = false, bool focus = false)
    {
        Mode = mode;
        _veil.IsVisible = mode != Framing.Placement && !focus;
        _safe.IsVisible = _axis.IsVisible = guides && mode == Framing.Placement;
        _layer.Cursor = mode == Framing.Placement ? new Cursor(StandardCursorType.SizeAll) : Cursor.Default;
        ArrangeScene();
    }

    public void Position(Placement value)
    {
        _value = value;
        ArrangeScene();
    }

    private void ArrangeScene()
    {
        double w = Bounds.Width, h = Bounds.Height;
        if (w <= 0 || h <= 0) return;
        bool placement = Mode == Framing.Placement;
        _frame = PlacementFrame.Fit(w, h);
        if (placement) { w = _frame.Pixel * PlacementFrame.Width; h = _frame.Pixel * PlacementFrame.Height; }
        _scene.Width = w;
        _scene.Height = h;
        _scene.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center;
        _scene.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
        _veil.Width = w * .40;
        _veil.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        if (_background != null && _background.Opacity != (placement ? 1 : .61))
        {
            _background.Opacity = placement ? 1 : .61;
            _background.Effect = placement ? null : new BlurEffect { Radius = 8 };
        }
        if (_figure == null || _face == null) return;
        double scale = placement ? _value.Scale * _frame.Pixel :
            Math.Min(h * (Mode == Framing.Full ? .94 : 1.64) / _face.Height, w * .55 / _face.Width);
        _figure.Width = _face.Width * scale;
        _figure.Height = _face.Height * scale;
        var center = _frame.ImageCenter(_value.Offset, _value.Scale);
        double origin = Mode == Framing.Portrait ? Math.Clamp(w * .51 - _center * _figure.Width,
            w * .205, Math.Max(w * .205, w * .765 - _figure.Width)) : (w - _figure.Width) / 2;
        Canvas.SetLeft(_figure, placement ? center.X - _figure.Width / 2 : origin);
        Canvas.SetTop(_figure, placement ? center.Y - _figure.Height / 2 : h * .04);
    }
}
