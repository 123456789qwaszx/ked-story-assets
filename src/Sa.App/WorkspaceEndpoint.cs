using Avalonia.Controls;
using Avalonia.Threading;
using Ked.Workspace;

namespace Sa.App;

public partial class MainWindow
{
    internal void ConnectWorkspace(string? session, string? path)
    {
        if (session == null || string.IsNullOrWhiteSpace(path)) return;
        var wire = new WorkspaceWire(session, "assets", path);
        var stop = new CancellationTokenSource();
        Deactivated += (_, _) => Editor.StopWorkspacePreview();
        Closed += (_, _) => stop.Cancel();
        _ = wire.Serve(["hello", "focus"], async call =>
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (stop.IsCancellationRequested || !IsVisible || !IsEnabled || Environment.TickCount64 >= call.Deadline ||
                    !wire.Matches(Editor.WorkspaceProject)) return "rejected";
                if (call.Command == "focus")
                {
                    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                    Activate();
                }
                return "completed";
            }), stop.Token);
    }
}

public sealed partial class AssetsView
{
    internal void StopWorkspacePreview() => Listen(player => player.Stop());
    internal string? WorkspaceProject => _library?.Project;
}
