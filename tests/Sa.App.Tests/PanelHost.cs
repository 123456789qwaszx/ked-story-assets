using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Sa.Core;

namespace Sa.App.Tests;

internal sealed class PanelTestApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }
}

// Test-only host exercises the same project-bound panel as Workbench.
internal sealed class PanelHost : Window
{
    internal AssetsView Editor { get; }
    internal PanelHost(string project,IScriptQuery query,FakeOutside? outside = null)
    {
        Width = 320;
        Height = 760;
        MinWidth = 280;
        MinHeight = 420;
        Editor = AssetsView.ForProject(project,query,outside);
        if (outside != null) Editor.LocateLine = outside.Lines.Add;
        Content = Editor;
        Closed += (_,_) => Editor.Dispose();
    }
}
