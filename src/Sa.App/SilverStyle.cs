using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sa.App;

// 작업 영역 공통 규격. 선택은 선과 바탕, 켜짐은 체크, 실행은 채운 버튼으로 구분한다.
internal static class SilverStyle
{
    public const double Gap = 8;
    public const double Detail = 12, Body = 13;

    public static readonly IBrush Shell = Brush("#ECEFEE"), Panel = Brush("#FAFAF8"),
        Line = Brush("#C3CBCE"), Text = Brush("#1D2125"), Muted = Brush("#586571"),
        Accent = Brush("#252A2F"), Light = Brush("#17242B"), Selection = Brush("#D9E2E4");
    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static Button Quiet(Button button)
    {
        button.Classes.Add("quiet");
        button.Padding = new Thickness(8, 4);
        return button;
    }

    public static void Select(Button button, bool selected)
    {
        button.Background = selected ? Selection : Brushes.Transparent;
        button.BorderThickness = new Thickness(0, 0, 0, 2);
        button.BorderBrush = selected ? Accent : Brushes.Transparent;
        button.Foreground = selected ? Light : Text;
    }

}
