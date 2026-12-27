using Avalonia.Controls;
using Sa.Core;

namespace Sa.App;

/// <summary>독립판만 만드는 바깥 창. 편집과 단축키는 탭과 같은 본문이 맡는다.</summary>
public sealed partial class MainWindow : Window
{
    internal AssetsView Editor { get; }

    public MainWindow() : this(null) { }

    public MainWindow(string? startPath) : this(startPath, new StScriptQuery()) { }

    public MainWindow(string? startPath, IScriptQuery scripts, IOutside? outside = null)
    {
        Width = 1180;
        Height = 760;
        MinWidth = 760;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = SilverStyle.Shell;
        Editor = new AssetsView(startPath, scripts, outside);
        Title = Editor.Title;
        Editor.TitleChanged += title => Title = title;
        Editor.EnableCompactMode();
        Editor.ModeRequested += ChangeMode;
        Content = Editor;
        Closed += (_, _) => Editor.Dispose();
    }

    private double _wide = 1180, _compact = 320;

    internal void ChangeMode(bool compact)
    {
        if (compact == Editor.IsCompact || !Editor.SetCompact(compact)) return;
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        if (compact) _wide = Math.Max(760, Width);
        else _compact = Math.Clamp(Width, 280, 759);
        MinWidth = compact ? 280 : 760;
        double width = compact ? _compact : _wide;
        if (Screens.ScreenFromWindow(this) is { } screen)
        {
            var area = screen.WorkingArea;
            int span = (int)Math.Round(width * screen.Scaling);
            int x = Position.X + (int)Math.Round((Width - width) * screen.Scaling / 2);
            Position = new Avalonia.PixelPoint(Math.Clamp(x, area.X, Math.Max(area.X, area.Right - span)), Position.Y);
        }
        Width = width;
    }

    internal static void RegisterLocation()
    {
        if (Environment.ProcessPath is not { } exe ||
            Path.GetFileName(exe) is not ("KedStoryAssets.exe" or "KedStoryAssets")) return;
        try
        {
            var dir = Directory.CreateDirectory(StScriptQuery.DefaultProgramsFolder());
            string file = Path.Combine(dir.FullName, "assets.txt");
            if (File.Exists(file) && File.ReadAllText(file).Trim() == exe) return;
            string temp = file + $".{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temp, exe + "\n");
            File.Move(temp, file, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    protected override Type StyleKeyOverride => typeof(Window);
}
