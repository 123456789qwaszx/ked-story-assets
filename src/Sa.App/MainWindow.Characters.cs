using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>인물 화면의 옷 하나 — 시험이 본다.</summary>
internal sealed record OutfitView(string Title, IReadOnlyList<string> Codes);

/// <summary>인물 화면에서 고른 인물 — 시험이 본다. 글은 <see cref="CharacterSheet"/>가 정한 그대로다.</summary>
internal sealed record CharacterDetailView(string Key, CharacterSheet Sheet, IReadOnlyList<OutfitView> Outfits);

// 인물 탭 — 왼쪽은 인물의 목록, 오른쪽은 고른 인물(값 · 옷마다의 표정).
// 인물이 가운데다(docs/PLAN.md §2) — 초상 · 값이 인물에 매달려 보인다.
// 지금은 읽기만 한다. 값을 고치고 플레이어에 세워 보는 일은 M2다 — 그때 이 파일에 붙인다.
// 그림을 넣고 바꾸는 일은 탐색기로 한다 — 머리의 안내와 인물 폴더로 가는 단추(§8.4 F3).
public sealed partial class MainWindow
{
    private const double CharacterListWidth = 250;

    private ContentControl _characterDetail = new();
    private ListBox? _characterList;
    private string? _selectedCharacter;

    /// <summary>목록의 인물 이름들 — 시험이 본다.</summary>
    internal IReadOnlyList<string> CharacterKeys => _library?.Characters.Select(character => character.Key).ToList() ?? [];

    /// <summary>고른 인물의 모습 — 시험이 본다. 고른 인물이 없으면 <c>null</c>.</summary>
    internal CharacterDetailView? CharacterDetail { get; private set; }

    /// <summary>인물을 고른다 — 시험이 쓴다.</summary>
    internal void SelectCharacter(string key)
    {
        if (_characterList?.Items.OfType<ListBoxItem>().FirstOrDefault(item => item.Tag as string == key) is { } item)
        {
            _characterList.SelectedItem = item;
        }
    }

    private Control BuildCharactersTab(AssetLibrary library)
    {
        // 다시 지을 때마다 새 칸을 쓴다 — 앞의 탭이 쥐고 있던 칸을 다시 꽂을 수 없다.
        CharacterDetail = null;
        _characterDetail = new ContentControl();

        Control guide = Guide(
            $"인물을 넣거나 표정을 바꾸는 일은 탐색기로 한다 — {AssetProject.AssetsFolder}/{AssetProject.PortraitsFolder}/<인물>/<옷>/<표정 번호>.png(01.png). " +
            $"같은 이름의 그림으로 덮어쓰면 바뀐다. 배율 · 서는 자리는 인물 폴더의 {AssetProject.CharacterFileName}에 있다 — 화면에서 고치는 일은 다음 단계(M2)다.",
            PlaceButton("인물", AssetsPath(AssetProject.PortraitsFolder)));

        if (library.Characters.Count == 0)
        {
            _characterList = null;
            DockPanel empty = new();
            DockPanel.SetDock(guide, Dock.Top);
            empty.Children.Add(guide);
            empty.Children.Add(Padded(Hint("인물이 없다 — 위의 꼴로 그림을 넣으면 인물이 생긴다.")));
            return empty;
        }

        ListBox list = new() { Width = CharacterListWidth, Margin = new Thickness(0, 8, 0, 8) };

        foreach (Character character in library.Characters)
        {
            list.Items.Add(new ListBoxItem { Tag = character.Key, Content = BuildCharacterRow(library, character) });
        }

        list.SelectionChanged += (_, _) =>
        {
            _selectedCharacter = (list.SelectedItem as ListBoxItem)?.Tag as string;
            ShowCharacter();
        };

        _characterList = list;

        // 다시 지어도 고른 인물을 지킨다 — 없어졌으면 첫 인물.
        string selected = library.Characters.Any(character => character.Key == _selectedCharacter) ? _selectedCharacter! : library.Characters[0].Key;
        SelectCharacter(selected);

        DockPanel panel = new();
        DockPanel.SetDock(guide, Dock.Top);
        panel.Children.Add(guide);
        DockPanel.SetDock(list, Dock.Left);
        panel.Children.Add(list);
        panel.Children.Add(new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Content = _characterDetail });
        return panel;
    }

    private static Control BuildCharacterRow(AssetLibrary library, Character character)
    {
        CharacterSheet sheet = CharacterSheet.Of(library, character);
        TextBlock name = new() { Text = character.Key, FontSize = 14, FontWeight = FontWeight.SemiBold };

        // 인물 파일에 걸린 것이 있으면 이름에 색을 준다 — 까닭은 고르면 보인다.
        if (sheet.FileSeverity is { } severity)
        {
            name.Foreground = severity == Severity.Wrong ? WrongBrush : LookBrush;
        }

        return new StackPanel { Spacing = 1, Children = { name, new TextBlock { Text = sheet.Summary, FontSize = 11, Opacity = 0.65 } } };
    }

    private void ShowCharacter()
    {
        if (_library?.Characters.FirstOrDefault(character => character.Key == _selectedCharacter) is not { } character)
        {
            CharacterDetail = null;
            _characterDetail.Content = null;
            return;
        }

        CharacterSheet sheet = CharacterSheet.Of(_library, character);
        StackPanel detail = new() { Spacing = 14, Margin = new Thickness(16, 12, 12, 16) };

        detail.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = character.Key, FontSize = 22, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Bottom },
                new TextBlock { Text = sheet.Summary, FontSize = 12, Opacity = 0.65, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) },
                PlaceButton("고른 인물", character.Folder),
            },
        });

        detail.Children.Add(Card(BuildValues(sheet)));

        List<OutfitView> outfitViews = [];

        foreach (Outfit outfit in character.Outfits)
        {
            string title = $"옷 {outfit.Key} · 표정 {outfit.Expressions.Count}";
            outfitViews.Add(new OutfitView(title, outfit.Expressions.Select(expression => expression.Code).ToList()));

            WrapPanel expressions = new();

            foreach (Expression expression in outfit.Expressions)
            {
                expressions.Children.Add(BuildTile(expression.File, expression.Code, $"{expression.Width}×{expression.Height}", ExpressionTileWidth, ExpressionTileHeight));
            }

            detail.Children.Add(new StackPanel
            {
                Spacing = 6,
                Children = { new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85 }, expressions },
            });
        }

        if (character.Outfits.Count == 0)
        {
            detail.Children.Add(Hint("읽을 표정이 없다 — <옷>/<표정 번호>.png 로 넣는다(01.png)."));
        }

        CharacterDetail = new CharacterDetailView(character.Key, sheet, outfitViews);
        _characterDetail.Content = detail;
    }

    private static Control BuildValues(CharacterSheet sheet)
    {
        StackPanel values = new() { Spacing = 3 };

        foreach (string line in sheet.ValueLines)
        {
            values.Children.Add(new TextBlock { Text = line, FontSize = 13 });
        }

        TextBlock file = Hint(sheet.FileLine);
        file.Margin = new Thickness(0, 5, 0, 0);

        if (sheet.FileSeverity is { } severity)
        {
            file.Opacity = 1;
            file.Foreground = severity == Severity.Wrong ? WrongBrush : LookBrush;
        }

        values.Children.Add(file);
        return values;
    }

    private static Control Padded(Control child) => new Border { Padding = new Thickness(16, 16), Child = child };
}
