using Avalonia.Controls;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow : Window
{
    internal AssetsView Editor { get; }

    public MainWindow() : this(null) { }

    public MainWindow(string? startPath) : this(startPath, new StScriptQuery()) { }

    public MainWindow(string? startPath, IScriptQuery scripts, IOutside? outside = null)
    {
        Width = 320;
        Height = 760;
        MinWidth = 280;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = SilverStyle.Shell;
        Editor = new AssetsView(startPath, scripts, outside);
        Title = Editor.Title;
        Editor.TitleChanged += title => Title = title;
        Content = Editor;
        Closed += (_, _) => Editor.Dispose();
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
