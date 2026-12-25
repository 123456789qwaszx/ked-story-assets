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
            // 열 것은 경로 하나다 — 제작 프로젝트 루트(런처가 넘긴다). 없으면 빈 창이 뜬다.
            MainWindow.RegisterLocation();
            var session = Ked.Workspace.WorkspaceWire.Take();
            var args = desktop.Args ?? [];
            var window = FromArgs(args);
            if (session != null && args is [var project] && Sa.Core.AssetProject.Find(project) != null)
            {
                window.ChangeMode(true);
                window.ConnectWorkspace(session, project);
            }
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    internal static MainWindow FromArgs(string[] args)
    {
        bool compact = args is ["--compact", ..];
        if (compact) args = args[1..];
        if (args is not ([] or [_] or [_, "--asset", _] or [_, "--asset", _, "--background", _]))
            throw new ArgumentException("프로젝트 루트와 자료 선택 인수를 확인하세요.");
        var window = new MainWindow(args.FirstOrDefault());
        bool found = true;
        if (args is [_, "--asset", _] or [_, "--asset", _, "--background", _])
        {
            found = window.Editor.OpenAsset(args[2]);
            if (found && args.Length == 5 && window.Editor.Stand?.Backgrounds.Contains(args[4]) == true)
                window.Editor.ChooseStand(background: args[4]);
        }
        if (compact && found) window.ChangeMode(true);
        return window;
    }
}
