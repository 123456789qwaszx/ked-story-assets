using Avalonia;
using Avalonia.Input;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Sa.App;

public sealed partial class MainWindow
{
    private static readonly IBrush Surface = StudioStyle.Panel;
    private static readonly IBrush Active = StudioStyle.Selection;
    private static readonly IBrush AccentText = StudioStyle.Light;

    private static Button ActionButton(string title, Action? action = null)
    {
        Button button = new() { Content = title, FontSize = StudioStyle.Body, Padding = new Thickness(10, 4),
            VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center };
        if (action != null) button.Click += (_, _) => action();
        return button;
    }

    private static TextBlock Caption(string text, double size = StudioStyle.Body) => new()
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
        Grid grid = new() { ColumnDefinitions = new ColumnDefinitions(sizes), ColumnSpacing = StudioStyle.Gap };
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
        Background = Surface, Padding = new Thickness(StudioStyle.Inset), Child = child, CornerRadius = new CornerRadius(0)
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

    private sealed class PaneLayout
    {
        public double? Left, Right;
        public bool Compact, HideLeft, HideRight, CompactLeft = true, CompactRight, Focus;
        public Action? Arrange;
    }

    private readonly PaneLayout[] _layouts = [new(), new()];
    private readonly Button _leftPane = new(), _rightPane = new(), _focusPane = new();
    private readonly StackPanel _paneTools = new() { Orientation = Orientation.Horizontal, Spacing = 5,
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0) };

    private void InitWorkspace()
    {
        foreach (var button in new[] { _leftPane, _rightPane, _focusPane })
        {
            StudioStyle.Quiet(button);
            button.FontSize = StudioStyle.Detail;
            button.Padding = new Thickness(10, 4);
            _paneTools.Children.Add(button);
        }
        StudioStyle.WithIcon(_focusPane, StudioStyle.Focus);
        _leftPane.Click += (_, _) => TogglePane(0);
        _rightPane.Click += (_, _) => TogglePane(1);
        _focusPane.Click += (_, _) => TogglePane(2);
        ToolTip.SetTip(_focusPane, "양쪽 패널 숨기기 / 복원 (F11)");
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (_sheet.IsVisible || _finder.IsVisible || _catalog.IsVisible || SelectedTab is not (0 or 1)) return;
            if (SelectedTab == 1) _pictureKeys?.Invoke(e);
            if (e.Handled) return;
            if (e.Key == Key.F11 || (e.Key == Key.Escape && _layouts[SelectedTab].Focus))
            {
                TogglePane(2);
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    private void UpdateWorkspace()
    {
        MarkSection();
        _paneTools.IsVisible = !_catalog.IsVisible && _library != null && _tabIndex is 0 or 1;
        if (_paneTools.IsVisible) _layouts[_tabIndex].Arrange?.Invoke();
    }

    internal void TogglePane(int part)
    {
        if (SelectedTab is not (0 or 1)) return;
        var state = _layouts[SelectedTab];
        if (part == 2) state.Focus = !state.Focus;
        else
        {
            if (state.Compact)
            {
                if (part == 0) state.CompactLeft = state.Focus || !state.CompactLeft;
                else state.CompactRight = state.Focus || !state.CompactRight;
                if (part == 0 && state.CompactLeft) state.CompactRight = false;
                if (part == 1 && state.CompactRight) state.CompactLeft = false;
            }
            else if (part == 0) state.HideLeft = !state.Focus && !state.HideLeft;
            else state.HideRight = !state.Focus && !state.HideRight;
            state.Focus = false;
        }
        state.Arrange?.Invoke();
    }

    private Grid Workspace(Control left, Control center, Control right, int tab = 0)
    {
        var state = _layouts[tab];
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("186,8,*,8,334"), Margin = new Thickness(0) };
        Border first = null!, last = null!;
        first = Grip(true);
        last = Grip(false);
        foreach (var control in new[] { left, first, center, last, right })
        {
            Grid.SetColumn(control, grid.Children.Count);
            grid.Children.Add(control);
        }
        Border Grip(bool leading)
        {
            var grip = new Border { Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.SizeWestEast),
                Child = new Border { Width = 2, Height = 44, Background = LineBrush, CornerRadius = new CornerRadius(1) } };
            ToolTip.SetTip(grip, "드래그로 폭 조절 · 두 번 클릭해 초기화");
            double? start = null;
            double original = 0;
            grip.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed) return;
                start = e.GetPosition(grid).X;
                original = (leading ? left : right).Bounds.Width;
                e.Pointer.Capture(grip);
            };
            grip.PointerMoved += (_, e) =>
            {
                if (start == null) return;
                double delta = e.GetPosition(grid).X - start.Value;
                if (leading) state.Left = Math.Clamp(original + delta, 144, 390);
                else state.Right = Math.Clamp(original - delta, 310, 540);
                Arrange();
            };
            grip.PointerReleased += (_, e) => { start = null; e.Pointer.Capture(null); };
            grip.PointerCaptureLost += (_, _) => start = null;
            grip.DoubleTapped += (_, _) => { if (leading) state.Left = null; else state.Right = null; Arrange(); };
            return grip;
        }

        void Arrange()
        {
            double width = grid.Bounds.Width;
            if (width <= 0) return;
            bool compact = state.Compact = width < 908;
            bool showLeft = !state.Focus && (compact ? state.CompactLeft : !state.HideLeft);
            bool showRight = !state.Focus && (compact ? state.CompactRight : !state.HideRight);
            double available = Math.Max(310, width - 400 - (showLeft ? 4 : 0) - (showRight ? 4 : 0));
            double r = showRight ? Math.Min(state.Right ?? Math.Clamp(width * .215, 304, 360), available - (showLeft ? 144 : 0)) : 0;
            double l = showLeft ? Math.Min(state.Left ?? Math.Clamp(width * .15, 182, 250), available - r) : 0;
            left.IsVisible = first.IsVisible = showLeft;
            right.IsVisible = last.IsVisible = showRight;
            grid.ColumnDefinitions[0].Width = new GridLength(l);
            grid.ColumnDefinitions[1].Width = new GridLength(showLeft ? 4 : 0);
            grid.ColumnDefinitions[3].Width = new GridLength(showRight ? 4 : 0);
            grid.ColumnDefinitions[4].Width = new GridLength(r);
            if (_tabIndex != tab) return;
            _leftPane.Content = tab == 0 ? "인물 목록" : "폴더";
            _rightPane.Content = "속성";
            _focusPane.Content = state.Focus ? "패널 복원" : "집중 보기";
            StudioStyle.Option(_leftPane, showLeft);
            StudioStyle.Option(_rightPane, showRight);
        }
        state.Arrange = Arrange;
        grid.SizeChanged += (_, _) => Arrange();
        return grid;
    }
}
