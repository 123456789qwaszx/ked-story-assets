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
            // 열 것은 경로 하나다 — 프로젝트 폴더나 그 안의 아무 자리(런처가 넘긴다). 없으면 빈 창이 뜬다.
            MainWindow.RegisterLocation();
            var window = new MainWindow(desktop.Args is { Length: > 0 } args ? args[0] : null);
            if (desktop.Args is [_, "--asset", var file]) window.OpenAsset(file);
            if (desktop.Args is [_, "--asset", var portrait, "--background", var background] &&
                window.OpenAsset(portrait) && window.Stand?.Backgrounds.Contains(background) == true)
                window.ChooseStand(background: background);
            if (desktop.Args is [_, "--studio"]) window.Opened += async (_, _) => await window.OpenStudio();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
