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

// 인물 탭 — 왼쪽은 인물의 목록, 오른쪽은 고른 인물(값 · 플레이어에 세워 보기 · 옷마다의 표정).
// 인물이 가운데다(docs/PLAN.md §2) — 초상 · 값이 인물에 매달려 보인다.
// 표정은 옷의 칸에 끌어 놓거나 「넣기…」로 넣고, 새 옷은 「새 옷」 칸에, 새 인물은 목록 위의 「새 인물…」로(N2 — MainWindow.Intake.cs).
// 표정은 오른쪽 클릭 · 옷과 인물은 머리의 단추로 휴지통에 뺀다. 값은 오른쪽 칸에서 고친다(MainWindow.CharacterEdit.cs — M2a).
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
            "새 인물은 「새 인물…」로 만들고, 표정은 옷의 칸에 PNG를 끌어 놓거나 「넣기…」로 넣는다 — " +
            $"{AssetProject.AssetsFolder}/{AssetProject.PortraitsFolder}/<인물>/<옷>/<표정 번호>.png로 간다. 빼려면 표정을 오른쪽 클릭하거나 옷 · 인물의 「… 빼기…」 — 휴지통으로 간다. " +
            $"배율 · 서는 자리 · 이모지의 자리는 오른쪽에서 고친다 — 곧 인물 폴더의 {AssetProject.CharacterFileName}에 쓰고, " +
            "켜 둔 플레이어가 다시 읽는다 — 「플레이어에 세워 보기」로 그 인물을 무대에 세워 두고 보며 맞춘다.",
            PlaceButton("인물", AssetsPath(AssetProject.PortraitsFolder)));

        Button newCharacter = new() { Content = "새 인물…", Margin = new Thickness(0, 8, 0, 0) };
        newCharacter.Click += (_, _) => StartNewCharacter();
        ToolTip.SetTip(newCharacter, "이름 · 첫 옷 · 표정 그림으로 인물을 만든다 — 인물 파일은 화면 높이에 맞춘다");

        if (library.Characters.Count == 0)
        {
            _characterList = null;
            DockPanel empty = new();
            DockPanel.SetDock(guide, Dock.Top);
            empty.Children.Add(guide);
            empty.Children.Add(Padded(new StackPanel { Spacing = 8, Children = { Hint("인물이 없다 — 「새 인물…」로 만든다."), newCharacter } }));
            return empty;
        }

        ListBox list = new() { Width = CharacterListWidth, Margin = new Thickness(0, 8, 0, 8) };

        foreach (Character character in library.Characters)
        {
            list.Items.Add(new ListBoxItem { Tag = character.Key, Content = BuildCharacterRow(library, character) });
        }

        list.SelectionChanged += (_, _) =>
        {
            // 앞 인물의 고침을 마저 쓰고 넘어간다.
            FlushCharacterEdit();
            _selectedCharacter = (list.SelectedItem as ListBoxItem)?.Tag as string;
            ShowCharacter();
        };

        _characterList = list;

        // 다시 지어도 고른 인물을 지킨다 — 없어졌으면 첫 인물.
        string selected = library.Characters.Any(character => character.Key == _selectedCharacter) ? _selectedCharacter! : library.Characters[0].Key;
        SelectCharacter(selected);

        DockPanel side = new() { Width = CharacterListWidth };
        DockPanel.SetDock(newCharacter, Dock.Top);
        side.Children.Add(newCharacter);
        side.Children.Add(list);

        DockPanel panel = new();
        DockPanel.SetDock(guide, Dock.Top);
        panel.Children.Add(guide);
        DockPanel.SetDock(side, Dock.Left);
        panel.Children.Add(side);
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
            _edit = null;
            _fitButton = null;
            _standOutfit = _standExpression = _standBackgroundBox = _standBesideBox = null;
            _standButton = null;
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
                RemoveButton("인물 빼기…", "인물", character.Key, AssetRemoval.ForCharacter(character)),
            },
        });

        detail.Children.Add(Card(BuildEditor(character, sheet)));
        detail.Children.Add(Card(BuildStand(character)));

        List<OutfitView> outfitViews = [];

        foreach (Outfit outfit in character.Outfits)
        {
            string title = $"옷 {outfit.Key} · 표정 {outfit.Expressions.Count}";
            outfitViews.Add(new OutfitView(title, outfit.Expressions.Select(expression => expression.Code).ToList()));

            WrapPanel expressions = new();

            foreach (Expression expression in outfit.Expressions)
            {
                Control tile = BuildTile(expression.File, expression.Code, $"{expression.Width}×{expression.Height}", ExpressionTileWidth, ExpressionTileHeight);
                Removable(tile, "표정", $"{outfit.Key}/{expression.Code}", AssetRemoval.ForExpression(character, outfit, expression));
                expressions.Children.Add(NamedTile(tile, expression.Code));
            }

            void Take(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Outfit(character, outfit.Key), files);

            detail.Children.Add(DropZone($"옷 {outfit.Key}", new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 10,
                        Children =
                        {
                            new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85, VerticalAlignment = VerticalAlignment.Center },
                            PickButton($"옷 {outfit.Key}에 넣을 표정 그림", sounds: false, Take),
                            RemoveButton("옷 빼기…", "옷", outfit.Key, AssetRemoval.ForOutfit(character, outfit)),
                        },
                    },
                    expressions,
                },
            }, Take));
        }

        // 새 옷 — 여기에 놓으면 옷의 이름(다음 알파벳)을 묻는다.
        string next = AssetIntake.NextOutfit(character);
        void TakeNew(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Outfit(character, next), files, character);

        detail.Children.Add(DropZone("새 옷", new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "＋ 새 옷", FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85, VerticalAlignment = VerticalAlignment.Center },
                Hint($"여기에 표정 그림을 끌어 놓거나 「넣기…」 — 옷의 이름을 묻는다(제안 {next})"),
                PickButton("새 옷의 표정 그림", sounds: false, TakeNew),
            },
        }, TakeNew, outlined: true));

        CharacterDetail = new CharacterDetailView(character.Key, sheet, outfitViews);
        _characterDetail.Content = detail;
    }

    private static Control Padded(Control child) => new Border { Padding = new Thickness(16, 16), Child = child };
}
