using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView : UserControl, IDisposable
{
    private static readonly IBrush WrongBrush = SilverStyle.Brush("#B83B2C");
    private static readonly IBrush LookBrush = SilverStyle.Brush("#925800");
    private readonly Button _open = ActionButton("프로젝트 열기…");
    private readonly TextBlock _welcome = Hint("작품 폴더를 선택하세요.");
    private readonly ContentControl _body = new();
    private readonly IScriptQuery _scripts;
    private readonly IOutside _outside;
    private AssetBrowser? _browser;
    private AssetLibrary? _library;
    private string _stamp = "";
    private ScriptMatch? _match;
    private AssetUsage? _usage;
    private bool _matching;
    private int _matchGeneration;
    internal Task Matching { get; private set; } = Task.CompletedTask;
    internal string Title { get; private set; } = "Story Assets";
    internal event Action<string>? TitleChanged;
    internal string StatusText { get; private set; } = "";
    internal string? SelectedFile => _browser?.SelectedTarget?.Path;
    protected override Type StyleKeyOverride => typeof(UserControl);

    internal AssetsView(string? startPath, IScriptQuery scripts, IOutside? outside = null)
    {
        _scripts = scripts;
        _outside = outside ?? new DesktopOutside(scripts as StScriptQuery ?? new StScriptQuery());
        var styles = new Uri("avares://KedStoryAssets/AssetsStyles.axaml");
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(styles) { Source = styles });
        FontFamily = new FontFamily("avares://KedStoryAssets/Fonts#Pretendard");
        FontSize = 13;
        Background = SilverStyle.Shell;
        Focusable = true;
        _open.Click += async (_, _) => await PickFolderAsync();
        _body.Content = new StackPanel { Margin = new(12), Spacing = 10,
            Children = { Caption(Title, 15), _welcome, _open } };
        var root = new Grid { Children = { _body, _finder, _sheet } };
        root.SetValue(Avalonia.Controls.Documents.TextElement.ForegroundProperty, SilverStyle.Text);
        Content = new ThemeVariantScope { RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light, Child = root };
        _soundTimer.Tick += (_, _) => Listen(p => p.Tick());
        if (startPath != null) OpenProject(startPath);
    }

    internal void OpenProject(string path)
    {
        if (AssetProject.Find(path) is not { } project)
        {
            SetStatus($"유효한 ked-project/2 작품 폴더를 선택하세요. {path}");
            return;
        }
        if (_library?.Project != project)
        {
            _browser = new AssetBrowser(this);
            _body.Content = _browser.Root;
        }
        Load(project);
    }

    internal void Reload(string? action = null, string? select = null)
    {
        if (_library != null) Load(_library.Project, action, select);
    }

    private void ReloadIfChanged()
    {
        if (!_sheet.IsVisible && _library != null && AssetLibrary.StampOf(_library.Project) != _stamp)
            Reload();
    }

    private void Load(string project, string? action = null, string? select = null)
    {
        CloseSheet();
        HideFinder();
        _library = AssetLibrary.Read(project);
        _stamp = AssetLibrary.StampOf(project);
        _match = null;
        _usage = null;
        _matching = true;
        Title = $"Story Assets — {_library.Name}";
        TitleChanged?.Invoke(Title);
        StatusText = "";
        _browser!.Enter(_library, select);
        if (action != null) SetStatus(action);
        else if (_library.Problems.Count > 0) SetStatus(string.Join(" · ", _library.Problems));
        Matching = MatchAsync(project, ++_matchGeneration);
    }

    private async Task MatchAsync(string project, int generation)
    {
        ScriptMatch match;

        try
        {
            match = await Task.Run(() => _scripts.Ask(project));
        }
        catch (Exception exception)
        {
            match = ScriptMatch.Failed($"st에게 묻다가 막혔다 — {exception.Message}");
        }

        if (generation != _matchGeneration || _library?.Project != project)
        {
            return;
        }

        _matching = false;
        if (match.Matched && !CurrentSnapshot())
            match = ScriptMatch.Failed("조회 중 파일이 변경되었습니다. 새로 고침을 눌러 주세요.");
        _match = match;
        _usage = AssetUsage.Of(match);
        if (_replacementUses != null && _replacement != null) _replacementUses.Content = ReferenceList(_replacement);
        _browser?.MatchFinished();
    }

    private async Task PickFolderAsync()
    {
        if (!_open.IsVisible || _owner is not { } owner) return;
        var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "작품 폴더 선택", AllowMultiple = false
        });
        if (_owner == owner && folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
            OpenProject(path);
    }

    private void SetStatus(string text)
    {
        StatusText = text;
        if (_browser == null) _welcome.Text = text;
        else _browser.Message(text);
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text, FontSize = SilverStyle.Detail, Foreground = SilverStyle.Muted, TextWrapping = TextWrapping.Wrap
    };
}
