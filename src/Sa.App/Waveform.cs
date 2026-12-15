using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Sa.App;

internal sealed class Waveform : Control
{
    private static readonly IBrush Back = new SolidColorBrush(Color.Parse("#121B25"));
    private static readonly Pen Played = new(new SolidColorBrush(Color.Parse("#7ED9CA")), 2);
    private static readonly Pen Ahead = new(new SolidColorBrush(Color.Parse("#609FD5")), 2);
    private static readonly Pen CursorPen = new(Brushes.White);
    public float[] Peaks { get; set; } = [];
    public double Progress { get; set; }

    public override void Render(DrawingContext context)
    {
        double w = Bounds.Width, mid = Bounds.Height / 2;
        context.FillRectangle(Back, new Rect(Bounds.Size));
        if (Peaks.Length == 0 || w == 0) return;
        double cursor = Progress * w;
        int bars = Math.Max(1, (int)(w / 3));
        for (int i = 0; i < bars; i++)
        {
            int start = i * Peaks.Length / bars;
            int end = Math.Max(start + 1, (i + 1) * Peaks.Length / bars);
            float peak = 0;
            for (int j = start; j < end; j++) peak = Math.Max(peak, Peaks[j]);
            double h = Math.Max(1, peak * (mid - 8));
            double x = w * (i + 0.5) / bars;
            context.DrawLine(x < cursor ? Played : Ahead, new Point(x, mid - h), new Point(x, mid + h));
        }
        context.DrawLine(CursorPen, new Point(cursor, 0), new Point(cursor, Bounds.Height));
    }
}
