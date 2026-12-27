using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sa.App;

public sealed partial class AssetsView
{
    private static Button ActionButton(string title, Action? action = null)
    {
        Button button = new() { Content = title, FontSize = SilverStyle.Body, Padding = new Thickness(10, 4),
            VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center };
        if (action != null) button.Click += (_, _) => action();
        return button;
    }

    private static TextBlock Caption(string text, double size = SilverStyle.Body) => new()
    {
        Text = text, FontSize = size, FontWeight = FontWeight.SemiBold,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static TextBlock FieldLabel(string text)
    {
        var label = Hint(text);
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }

    private static ScrollViewer Scroll(Control child) => new()
    {
        Content = child, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private static Grid Columns(string sizes, params Control[] controls)
    {
        Grid grid = new() { ColumnDefinitions = new ColumnDefinitions(sizes), ColumnSpacing = SilverStyle.Gap };
        for (int i = 0; i < controls.Length; i++)
        {
            Grid.SetColumn(controls[i], i);
            grid.Children.Add(controls[i]);
        }
        return grid;
    }

    private static DockPanel Below(Control head, Control content)
    {
        DockPanel.SetDock(head, Dock.Top);
        return new DockPanel { Children = { head, content } };
    }
}
