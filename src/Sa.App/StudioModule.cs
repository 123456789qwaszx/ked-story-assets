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
        using var meta = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(project.Root, AssetProject.FileName)));
        if (meta.RootElement.GetProperty("format").GetString() != "ked-project/1")
            throw new InvalidDataException("지원하는 작품 형식을 확인하세요. 편집을 시작하지 않았습니다.");
        var view = AssetsView.ForStudio(project.Root, player);
        long revision = 0;
        view.ReportWrite = (key, outcome) => notify(new Change(project, Tool,
            new Target(Resource: $"assets/portraits/{key}/character.json"), "character",
            ++revision, outcome == CharacterWriteOutcome.Written));
        return view;
    }
}

public sealed partial class AssetsView : IView<Control>, IUsageLinks
{
    internal Action<string, CharacterWriteOutcome>? ReportWrite { get; set; }
    private Func<string, string?, string?>? _openUsage;
    void IUsageLinks.BindUsage(Func<string, string?, string?> open) => _openUsage = open;
    private bool _saveFailed;
    private PlayerPort? _playerPort;

    internal static AssetsView ForStudio(string project, PlayerPort player)
    {
        var view = new AssetsView(null, new StScriptQuery()) { _playerPort = player };
        view.OpenProject(project);
        return BindProject(view);
    }

    private void UpdateStandAccess()
    {
        if (_playerPort == null || _standButton == null || _liveBox == null) return;
        var info = _playerPort.Inspect();
        _liveBox.IsEnabled = info.Problem == null && _standOutfit?.ItemCount > 0;
        _standButton.IsEnabled = _liveBox.IsEnabled && !_live;
        ToolTip.SetTip(_standButton, info.Problem ?? $"인물 확인 · {info.Label}");
        ToolTip.SetTip(_liveBox, info.Problem ?? $"실시간 연결 · {info.Label}");
        if (info.Problem != null) SetStatus(info.Problem);
    }

    partial void CharacterWritten(string key, CharacterWriteOutcome outcome)
    {
        _saveFailed = outcome is not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same);
        if (outcome != CharacterWriteOutcome.Same) ReportWrite?.Invoke(key, outcome);
    }

    Control IView<Control>.Body => this;
    bool IView<Control>.ReadOnly => false;

    bool IView<Control>.Activate(Target? target)
    {
        var ok = target == null || (target is { Resource: { } file, Line: null } && OpenAsset(file));
        UpdateStandAccess();
        return ok;
    }

    ViewState IView<Control>.Deactivate()
    {
        var state = new ViewState(HasPendingEdit || _saveFailed, _live || _audio?.Playing == true);
        SetLive(false);
        ReleaseSound();
        return state;
    }

    bool IView<Control>.TryClose(CloseChoice choice, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested || choice == CloseChoice.Cancel) return false;
        if (choice == CloseChoice.Discard)
        {
            _editTimer.Stop();
            _editPending = false;
        }
        else
        {
            FlushCharacterEdit();
            if (_saveFailed) return false;
        }
        return true;
    }
}
#endif
