using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sa.App;

public sealed partial class MainWindow
{
    private static readonly IBrush Surface = new SolidColorBrush(Color.Parse("#20252E"));
    private static readonly IBrush Active = new SolidColorBrush(Color.Parse("#254868"));
    private static readonly IBrush AccentText = new SolidColorBrush(Color.Parse("#9DD5FF"));

    private static Button ActionButton(string title, Action action)
    {
        Button button = new() { Content = title, FontSize = 12, Padding = new Thickness(10, 5),
            VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center };
        button.Click += (_, _) => action();
        return button;
    }

    private static TextBlock Caption(string text, double size = 13) => new()
    {
        Text = text, FontSize = size, FontWeight = FontWeight.SemiBold,
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static ScrollViewer Scroll(Control child) => new()
    {
        Content = child, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
    };

    private static Grid Columns(string sizes, params Control[] controls)
    {
        Grid grid = new() { ColumnDefinitions = new ColumnDefinitions(sizes), ColumnSpacing = 8 };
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

    private static Border Pane(Control child) => new()
    {
        Background = Surface, Padding = new Thickness(10), Child = child, CornerRadius = new CornerRadius(6)
    };

    private static WrapPanel Tools(params Control[] items)
    {
        WrapPanel bar = new();
        foreach (Control item in items)
        {
            item.Margin = new Thickness(0, 0, 6, 5);
            bar.Children.Add(item);
        }
        return bar;
    }

    private static Grid Workspace(Control left, Control center, Control right)
    {
        Grid grid = Columns("186,*,334", left, center, right);
        grid.Margin = new Thickness(4, 6, 4, 10);
        grid.SizeChanged += (_, e) =>
        {
            grid.ColumnDefinitions[0].Width = new GridLength(e.NewSize.Width < 950 ? 144 : 186);
            grid.ColumnDefinitions[2].Width = new GridLength(e.NewSize.Width < 950 ? 302 : 334);
        };
        return grid;
    }
}
