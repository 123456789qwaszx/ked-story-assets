using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sa.App;

// 작업 영역 공통 규격. 선택은 선과 바탕, 켜짐은 체크, 실행은 채운 버튼으로 구분한다.
internal static class SilverStyle
{
    public const double Unit = 4, Gap = 8, Inset = 12, SectionGap = 16;
    public const double Detail = 12, Body = 13, Heading = 15, Title = 17;

    public static readonly IBrush Shell = Brush("#ECEFEE"), Panel = Brush("#FAFAF8"),
        Line = Brush("#C3CBCE"), Text = Brush("#1D2125"), Muted = Brush("#586571"),
        Accent = Brush("#252A2F"), Light = Brush("#17242B"), Selection = Brush("#D9E2E4"),
        Tile = Brush("#FCFDFC"), PortraitTile = Brush("#D6DADB");
    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static Button Quiet(Button button)
    {
        button.Classes.Add("quiet");
        button.Padding = new Thickness(8, 4);
        return button;
    }

    public static void Select(Button button, bool selected, bool tab = false)
    {
        button.Background = selected ? Selection : tab ? Brushes.Transparent : Tile;
        button.BorderThickness = tab ? new Thickness(0, 0, 0, 2) : new Thickness(2);
        button.BorderBrush = selected ? Accent : Brushes.Transparent;
        button.Foreground = selected ? Light : Text;
    }

    public static void Option(Button button, bool on)
    {
        button.Classes.Set("on", on);
        button.ContentTemplate = on ? Checked : null;
    }

    private static readonly FuncDataTemplate<string> Checked = new((label, _) =>
        Horizontal(4, Icon("M2 8 L6 12 L14 4", 13, Light), new TextBlock { Text = label,
            VerticalAlignment = VerticalAlignment.Center }));

    public static StackPanel Horizontal(double gap, params Control[] children)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = gap,
            VerticalAlignment = VerticalAlignment.Center };
        row.Children.AddRange(children);
        return row;
    }

    public static Control Icon(string path, double size = 16, IBrush? stroke = null) =>
        new Viewbox { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
            Child = new Avalonia.Controls.Shapes.Path { Width = 16, Height = 16,
                Data = Geometry.Parse(path), Stroke = stroke ?? Muted, StrokeThickness = 1.6,
                StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round } };

    public static void WithIcon(Button button, string path)
    {
        button.ContentTemplate = new FuncDataTemplate<string>((text, _) =>
            Horizontal(6, Icon(path, 14), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }));
    }

    public const string Folder = "M1 4 L1 13 L15 13 L15 5 L7 5 L5 3 L1 3 Z";
    public const string Reload = "M14 6 A6 6 0 1 0 13 12 M14 2 L14 6 L10 6";
    public const string Undo = "M6 2 L2 6 L6 10 M2 6 L10 6 Q14 6 14 10 Q14 14 10 14 L7 14";
    public const string Redo = "M10 2 L14 6 L10 10 M14 6 L6 6 Q2 6 2 10 Q2 14 6 14 L9 14";
    public const string Focus = "M1 6 V2 H5 M11 2 H15 V6 M1 10 V14 H5 M11 14 H15 V10";
    public const string Play = "M4 2 L14 8 L4 14 Z";
}
