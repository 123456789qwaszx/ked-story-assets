using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Sa.App;

// 원본 좌상단이 (0, 0)이다. 확대·이동은 뷰어 상태만 따르고 실제 무대 값은 바꾸지 않는다.
internal sealed class ImageGuides : Control
{
    private Rect _bounds;
    private double _scale;
    private static readonly IBrush Rail = StudioStyle.Brush("#24292F");
    private static readonly IBrush Ink = StudioStyle.Brush("#C4CDD1");
    private static readonly Pen Tick = new(StudioStyle.Brush("#74808B"));
    private static readonly Pen Frame = new(StudioStyle.Brush("#66FFFFFF"));
    private static readonly Pen Corner = new(Brushes.White, 2);

    public void Show(Rect rect, double scale)
    {
        _bounds = rect;
        _scale = scale;
        InvalidateVisual();
    }

    public override void Render(DrawingContext dc)
    {
        if (_scale <= 0 || Bounds.Height < 220 || Bounds.Width < 475) return;
        var rect = _bounds;
        dc.DrawRectangle(null, Frame, rect);
        foreach (var p in new[] { rect.TopLeft, rect.TopRight, rect.BottomLeft, rect.BottomRight })
        {
            dc.DrawLine(Corner, p, new Point(p.X + (p.X == rect.X ? 10 : -10), p.Y));
            dc.DrawLine(Corner, p, new Point(p.X, p.Y + (p.Y == rect.Y ? 10 : -10)));
        }
        dc.FillRectangle(Rail, new Rect(0, 0, Bounds.Width, 18));
        dc.FillRectangle(Rail, new Rect(0, 0, 22, Bounds.Height));
        double unit = Math.Pow(10, Math.Ceiling(Math.Log10(70 / _scale)));
        if (unit * _scale >= 350) unit /= 5;
        else if (unit * _scale >= 140) unit /= 2;
        void Label(string text, double x, double y) => dc.DrawText(new FormattedText(text,
            CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("avares://KedStoryAssets/Fonts#Pretendard"), 9, Ink), new Point(x,y));
        Label("px", 4, 3);
        void Axis(double start, double limit, bool vertical)
        {
            double step = unit * _scale / 10;
            for (double i = Math.Ceiling((22 - start) / step); i * step + start < limit; i++)
            {
                double at = Math.Round(i * step + start) + .5;
                bool major = i % 10 == 0;
                double length = major ? 11 : 3;
                dc.DrawLine(Tick, vertical ? new Point(22, at) : new Point(at, 18),
                    vertical ? new Point(22-length, at) : new Point(at, 18-length));
                if (!major) continue;
                string text = (i * unit / 10).ToString("0", CultureInfo.InvariantCulture);
                if (vertical)
                {
                    using (dc.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(2, at-2)))
                        Label(text, 0, 0);
                }
                else Label(text, at+3, 2);
            }
        }
        Axis(rect.X, Bounds.Width, false);
        Axis(rect.Y, Bounds.Height, true);
    }
}
