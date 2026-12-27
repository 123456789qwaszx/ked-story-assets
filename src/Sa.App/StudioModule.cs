#if K05_MODULE
using Avalonia.Controls;
using Ked.Studio.Contract;
using Sa.Core;

namespace Sa.App;

public sealed class StudioModule : IModule<Control>
{
    public Tool Tool => Tool.Assets;

    public IView<Control> Open(Project project, Action<Change> notify, PlayerPort player)
    {
        if (AssetProject.Find(project.Root) is null)
            throw new InvalidDataException("지원하는 작품 형식을 확인하세요. 편집을 시작하지 않았습니다.");
        return AssetsView.ForProject(project.Root);
    }
}

public sealed partial class AssetsView : IView<Control>, IUsageLinks
{
    private Func<string, string?, string?>? _openUsage;
    void IUsageLinks.BindUsage(Func<string, string?, string?> open) => _openUsage = open;
    Control IView<Control>.Body => this;
    bool IView<Control>.ReadOnly => false;

    bool IView<Control>.Activate(Target? target)
    {
        _browser?.ResumeAudio();
        return target == null || (target is { Resource: { } file, Line: null } && OpenAsset(file));
    }

    ViewState IView<Control>.Deactivate()
    {
        var state = new ViewState(false, _audio?.Playing == true);
        ReleaseSound();
        return state;
    }

    bool IView<Control>.TryClose(CloseChoice choice, CancellationToken cancellation)
    {
        return !cancellation.IsCancellationRequested && choice != CloseChoice.Cancel;
    }
}
#endif
