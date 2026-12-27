using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Sa.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // 데스크톱 수명주기일 때만 주 창을 만든다 — 헤드리스 테스트에서는 주 창이 뜨지 않고,
        // 테스트가 직접 MainWindow를 만든다.
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Launcher는 작품 루트를, Story Tools는 선택할 파일도 넘긴다.
            MainWindow.RegisterLocation();
            var session = Ked.Workspace.WorkspaceWire.Take();
            var args = desktop.Args ?? [];
            var window = FromArgs(args);
            if (session != null && args is [var project] && Sa.Core.AssetProject.Find(project) != null)
            {
                window.ConnectWorkspace(session, project);
            }
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    internal static MainWindow FromArgs(string[] args)
    {
        if (args is not ([] or [_] or [_, "--asset", _]))
            throw new ArgumentException("프로젝트 루트와 자료 선택 인수를 확인하세요.");
        var window = new MainWindow(args.FirstOrDefault());
        if (args.Length == 3) window.Editor.OpenAsset(args[2]);
        return window;
    }
}
