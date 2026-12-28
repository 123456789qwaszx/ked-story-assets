using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private Window? _owner;
    private bool _disposed;

    public Action<string>? LocateLine { get; set; }
    public bool IntakeLocked
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _browser?.UpdateIntake();
        }
    }
    public bool HasPendingAction => _sheet.IsVisible;
    public void RefreshProject() => Reload();

    // Studio는 현재 프로젝트에 고정한다. 프로젝트 전환은 호스트만 맡는다.
    public static AssetsView ForProject(string project, IScriptQuery? scripts = null, IOutside? outside = null)
    {
        if (!File.Exists(Path.Combine(project, AssetProject.FileName)))
            throw new DirectoryNotFoundException("작품 폴더를 다시 확인하세요.");
        var view = new AssetsView(null, scripts ?? new StScriptQuery(), outside);
        view._open.IsVisible = false;
        view.OpenProject(project);
        // 탭으로 돌아왔을 때만 마지막 입력 칸을 찾는다. 사라진 칸은 붙잡지 않는다.
        WeakReference<Control>? last = null;
        view.GotFocus += (_, e) =>
        {
            if (e.Source is Control control && control != view) last = new(control);
        };
        view.Loaded += (_, _) =>
        {
            if (view.IsKeyboardFocusWithin || view._owner is null) return;
            if (last != null && last.TryGetTarget(out var target) &&
                TopLevel.GetTopLevel(target) == view._owner && target.Focus()) return;
            view.Focus();
        };
        return view;
    }

    // 창의 키와 활성화는 본문이 붙어 있는 동안만 받는다.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_disposed || TopLevel.GetTopLevel(this) is not Window owner) return;
        _owner = owner;
        owner.Activated += OnActivated;
        owner.AddHandler(KeyDownEvent, OnSearchKey, RoutingStrategies.Tunnel);
        ReloadIfChanged();
        _browser?.ResumeAudio();
    }

    private void OnActivated(object? sender, EventArgs e) => ReloadIfChanged();
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Disconnect();
        base.OnDetachedFromVisualTree(e);
    }

    private void Disconnect()
    {
        if (_owner is { } owner)
        {
            owner.Activated -= OnActivated;
            owner.RemoveHandler(KeyDownEvent, OnSearchKey);
            _owner = null;
        }
        ReleaseSound();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        LocateLine = null;
        Disconnect();
#if K05_MODULE
        // 닫기 가능 여부를 확인한 뒤 다른 탭에서 취소될 수 있다. 실제 폐기할 때만 연결을 끊는다.
        _openUsage = null;
#endif
        CloseSheet();
        _matchGeneration++;
    }
}
