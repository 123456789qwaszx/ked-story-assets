using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private readonly Border _finder = new() { IsVisible = false, Background = ScrimBrush };

    private void OnSearchKey(object? sender, KeyEventArgs e)
    {
        if (_disposed || !IsKeyboardFocusWithin) return;
        if (_sheet.IsVisible)
        {
            if (_browser == null && e.Key == Key.Escape) { CloseSheet(); e.Handled = true; }
            return;
        }
        if (_finder.IsVisible && e.Key == Key.Escape) HideFinder();
        else if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.K && _library != null) ShowFinder();
        else return;
        e.Handled = true;
    }

    private sealed record Hit(string Kind, string Name, string File);
    private IEnumerable<Hit> Results(AssetLibrary lib)
    {
        foreach (var (kind, images) in new[] { ("배경",lib.Backgrounds), ("팝업",lib.Popups),
            ("컷인",lib.CutInPanels), ("이모지",lib.Emojis) })
            foreach (var p in images) yield return new(kind,p.Key, p.File);
        foreach (var c in lib.Characters)
        foreach (var o in c.Outfits)
        foreach (var e in o.Expressions)
        {
            string name = c.ExpressionNames.GetValueOrDefault(e.Code,"");
            yield return new("인물 표정",$"{c.Key}  /  {o.Key}  /  {e.Code}  {name}", e.File);
        }
        foreach (var s in lib.Sounds) yield return new("오디오",s.Key, s.File);
    }

    private void HideFinder()
    {
        _finder.IsVisible = false;
        _finder.Child = null;
        _body.IsEnabled = true;
    }

    private void ShowFinder()
    {
        if (_library is not { } lib || _finder.IsVisible) return;
        var query = new TextBox { Name = "GlobalQuery", PlaceholderText = "인물 · 표정 · 그림 · 오디오 검색" };
        var results = new ListBox { Name = "Results", Background = SilverStyle.Panel,
            ItemTemplate = new FuncDataTemplate<Hit>((h, _) => h == null ? null : Columns("76,*", FieldLabel(h.Kind), Caption(h.Name, 14))) };
        var info = Hint("");
        void Refresh()
        {
            var q = query.Text?.Trim() ?? "";
            var hits = Results(lib).Where(h => (h.Kind+" "+h.Name).Contains(q,StringComparison.OrdinalIgnoreCase)).Take(101).ToArray();
            results.ItemsSource = hits.Take(100).ToArray();
            results.SelectedIndex = hits.Length > 0 ? 0 : -1;
            info.Text = hits.Length > 100 ? "100개까지 표시합니다. 검색어를 더 입력하세요." : $"결과 {hits.Length}개    ·    Enter 열기     Esc 닫기";
        }
        void Go()
        {
            if (!_finder.IsVisible || _library != lib || results.SelectedItem is not Hit hit) return;
            HideFinder();
            if (_browser != null) OpenAsset(hit.File);
            else ShelfSelected?.Invoke(hit.File);
        }
        query.TextChanging += (_, _) => Refresh();
        results.DoubleTapped += (_, _) => Go();
        var pane = new Border { MaxHeight = 520, MaxWidth = 620, Background = SilverStyle.Panel,
            Padding = new Thickness(12), Margin = new Thickness(10), Child = Below(new StackPanel { Spacing = 9,
            Margin = new Thickness(0,0,0,9), Children = { Columns("*,Auto", query, ActionButton("닫기", HideFinder)), info } }, results) };
        pane.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter) { Go(); e.Handled = true; }
            if (e.Key is Key.Up or Key.Down && results.ItemCount > 0)
            {
                results.SelectedIndex = Math.Clamp(results.SelectedIndex + (e.Key == Key.Up ? -1 : 1), 0, results.ItemCount - 1);
                results.ScrollIntoView(results.SelectedIndex);
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _finder.Child = pane;
        _body.IsEnabled = false;
        _finder.IsVisible = true;
        Refresh();
        query.Focus();
    }
}
