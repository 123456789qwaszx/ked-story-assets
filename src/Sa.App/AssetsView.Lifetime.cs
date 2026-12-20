using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private Window? _owner;
    private bool _disposed;

    // Studio는 현재 프로젝트에 고정한다. 프로젝트 전환은 호스트만 맡는다.
    public static AssetsView ForProject(string project, IScriptQuery? scripts = null, IOutside? outside = null)
    {
        if (!File.Exists(Path.Combine(project, AssetProject.FileName)))
            throw new DirectoryNotFoundException("작품 폴더를 다시 확인하세요.");
        return BindProject(new AssetsView(project, scripts ?? new StScriptQuery(), outside));
    }

    private static AssetsView BindProject(AssetsView view)
    {
        view._open.IsVisible = false;
        view.SizeChanged += (_, e) =>
        {
            if (e.WidthChanged && e.NewSize.Width < e.PreviousSize.Width && view.SelectedTab == 0)
                view._revealFace?.Invoke();
        };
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
        owner.Deactivated += OnDeactivated;
        owner.Closing += OnClosing;
        owner.AddHandler(KeyDownEvent, OnSearchKey, RoutingStrategies.Tunnel);
        owner.AddHandler(KeyDownEvent, OnPaneKey, RoutingStrategies.Tunnel);
        ReloadIfChanged();
        if (_tabIndex == 2 && !_voiceOpen) SelectSound(SoundKey, reveal: false);
    }

    private void OnActivated(object? sender, EventArgs e) => ReloadIfChanged();
    private void OnDeactivated(object? sender, EventArgs e) => FlushCharacterEdit();
    private void OnClosing(object? sender, WindowClosingEventArgs e) => FlushCharacterEdit();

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
            owner.Deactivated -= OnDeactivated;
            owner.Closing -= OnClosing;
            owner.RemoveHandler(KeyDownEvent, OnSearchKey);
            owner.RemoveHandler(KeyDownEvent, OnPaneKey);
            _owner = null;
        }
        SetLive(false);
        ReleaseSound();
    }

    // 탭 이동은 기존 편집 타이머를 그대로 둔다. 작품을 닫을 때만 남은 값을 쓴다.
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Disconnect();
        FlushCharacterEdit();
#if K05_MODULE
        // 닫기 가능 여부를 확인한 뒤 다른 탭에서 취소될 수 있다. 실제 폐기할 때만 연결을 끊는다.
        ReportWrite = null;
        _openUsage = null;
        _playerPort = null;
#endif
        _matchGeneration++;
        _removalGeneration++;
    }
}
