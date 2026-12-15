using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using static Sa.App.Silver.SilverUi;

namespace Sa.App.Silver;

// 기본 Slider의 키보드와 접근성 동작은 유지하고 트랙과 손잡이만 리소스로 그린다.
internal sealed class SilverSlider : Slider
{
    private bool _drag;

    public SilverSlider()
    {
        Template = new FuncControlTemplate<Slider>((_, _) => new Border { Background = Brushes.Transparent });
        ValueChanged += (_, _) => InvalidateVisual();
        PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            Focus();
            _drag = true;
            e.Pointer.Capture(this);
            MoveTo(e.GetPosition(this).X);
            e.Handled = true;
        };
        PointerMoved += (_, e) => { if (_drag) MoveTo(e.GetPosition(this).X); };
        PointerReleased += (_, e) => { if (_drag) e.Pointer.Capture(null); };
        PointerCaptureLost += (_, _) => { _drag = false; InvalidateVisual(); };
    }

    private void MoveTo(double x)
    {
        Value = Minimum + Math.Round(Math.Clamp((x - 6) / Math.Max(1, Bounds.Width - 12), 0, 1) * (Maximum - Minimum));
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width - 12, y = Bounds.Height / 2;
        if (w <= 0 || Minimum >= Maximum) return;
        double p = (Value - Minimum) / (Maximum - Minimum) * w;
        context.DrawImage(Art("RailBase"), new Rect(6, y - 1.5, w, 3));
        if (p > 0) context.DrawImage(Art("RailActive"), new Rect(6, y - 1.5, p, 3));
        context.DrawImage(Art(_drag ? "ThumbDrag" : "ThumbRest"), new Rect(p, y - 9, 12, 18));
    }
}
