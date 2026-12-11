using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>「플레이어에 세워 보기」 칸의 모습 — 시험이 본다. 고른 것이 없는 칸(빈 배경 · 혼자)은 <c>null</c>이다.</summary>
internal sealed record StandView(
    IReadOnlyList<string> Outfits,
    IReadOnlyList<string> Expressions,
    IReadOnlyList<string> Backgrounds,
    IReadOnlyList<string> Besides,
    string? Outfit,
    string? Expression,
    string? Background,
    string? Beside);

// 인물 탭의 「플레이어에 세워 보기」(M2b — docs/PLAN.md §4.4 · §8.7) — 고른 인물 · 옷 · 표정을 켜 둔 플레이어의 배경 앞에 세운다.
// 무대는 플레이어가 보인다(§2의 2) — 이 칸은 무엇을 세울지 고르고 플레이어에 말할 뿐이다(PlayerLink).
// 세워 둔 뒤 위의 값을 고치면 곧 인물 파일에 쓰고, 플레이어가 그것을 다시 읽어 다시 세운다.
// 배경과 곁에 세울 인물(A9 — 키를 견준다)은 다른 인물을 골라도 지킨다. 옷 · 표정은 인물마다 첫 것에서 시작한다.
public sealed partial class MainWindow
{
    private const string NoBackground = "(빈 배경)";
    private const string Alone = "(혼자)";

    private string? _standBackground;
    private string? _standBeside;

    private ComboBox? _standOutfit;
    private ComboBox? _standExpression;
    private ComboBox? _standBackgroundBox;
    private ComboBox? _standBesideBox;
    private Button? _standButton;

    /// <summary>세워 보기 칸 — 시험이 본다. 고른 인물이 없으면 <c>null</c>.</summary>
    internal StandView? Stand => _standOutfit is null || _standExpression is null || _standBackgroundBox is null || _standBesideBox is null
        ? null
        : new StandView(
            Items(_standOutfit),
            Items(_standExpression),
            Items(_standBackgroundBox).Skip(1).ToList(),
            Items(_standBesideBox).Skip(1).ToList(),
            _standOutfit.SelectedItem as string,
            _standExpression.SelectedItem as string,
            _standBackground,
            _standBeside);

    /// <summary>세워 볼 것을 고른다 — 시험이 쓴다. <c>null</c>인 칸은 그대로 둔다. 빈 배경 · 혼자는 빈 글(<c>""</c>)로 고른다.</summary>
    internal void ChooseStand(string? outfit = null, string? expression = null, string? background = null, string? beside = null)
    {
        if (outfit is not null)
        {
            _standOutfit!.SelectedItem = outfit;
        }

        if (expression is not null)
        {
            _standExpression!.SelectedItem = expression;
        }

        if (background is not null)
        {
            _standBackgroundBox!.SelectedItem = background.Length == 0 ? NoBackground : background;
        }

        if (beside is not null)
        {
            _standBesideBox!.SelectedItem = beside.Length == 0 ? Alone : beside;
        }
    }

    /// <summary>「플레이어에 세워 보기」를 누른다 — 시험이 쓴다.</summary>
    internal void PressStand() => _standButton?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static List<string> Items(ComboBox box) => box.Items.OfType<string>().ToList();

    private Control BuildStand(Character character)
    {
        AssetLibrary library = _library!;

        ComboBox outfitBox = new() { MinWidth = 70, ItemsSource = character.Outfits.Select(outfit => outfit.Key).ToList() };
        ComboBox expressionBox = new() { MinWidth = 70 };

        List<string> backgrounds = [NoBackground, .. library.Backgrounds.Select(picture => picture.Key)];
        ComboBox backgroundBox = new() { MinWidth = 140, ItemsSource = backgrounds };

        List<string> besides = [Alone, .. library.Characters.Select(other => other.Key).Where(key => key != character.Key)];
        ComboBox besideBox = new() { MinWidth = 120, ItemsSource = besides };

        // 옷을 바꾸면 그 옷의 표정으로 — 첫 표정부터.
        void ShowExpressions()
        {
            Outfit? outfit = character.Outfits.FirstOrDefault(o => o.Key == outfitBox.SelectedItem as string);
            List<string> codes = outfit?.Expressions.Select(expression => expression.Code).ToList() ?? [];
            expressionBox.ItemsSource = codes;
            expressionBox.SelectedItem = codes.FirstOrDefault();
        }

        outfitBox.SelectionChanged += (_, _) => ShowExpressions();
        outfitBox.SelectedItem = character.Outfits.FirstOrDefault()?.Key;
        ShowExpressions();

        // 배경 · 곁에 세울 인물은 지킨다 — 없어졌으면 빈 배경 · 혼자.
        backgroundBox.SelectedItem = _standBackground is { } kept && backgrounds.Contains(kept) ? kept : NoBackground;
        besideBox.SelectedItem = _standBeside is { } friend && besides.Contains(friend) ? friend : Alone;
        backgroundBox.SelectionChanged += (_, _) => _standBackground = backgroundBox.SelectedItem as string is { } key && key != NoBackground ? key : null;
        besideBox.SelectionChanged += (_, _) => _standBeside = besideBox.SelectedItem as string is { } key && key != Alone ? key : null;
        _standBackground = backgroundBox.SelectedItem as string is { } b && b != NoBackground ? b : null;
        _standBeside = besideBox.SelectedItem as string is { } s && s != Alone ? s : null;

        Button button = new() { Content = "플레이어에 세워 보기", IsEnabled = character.Outfits.Count > 0 };
        ToolTip.SetTip(button,
            "켜 둔 플레이어의 무대에 이 인물을 세운다 — 꺼져 있으면 켠다(플레이어 0.4부터). 세워 둔 동안 위의 값을 고치면 플레이어가 다시 세운다. " +
            "세워 보기는 플레이어의 이어하기 저장을 덮지 않는다");
        button.Click += (_, _) => StandInPlayer(character.Key);

        _standOutfit = outfitBox;
        _standExpression = expressionBox;
        _standBackgroundBox = backgroundBox;
        _standBesideBox = besideBox;
        _standButton = button;

        DockPanel head = new();
        DockPanel.SetDock(button, Dock.Right);
        head.Children.Add(button);
        head.Children.Add(new TextBlock
        {
            Text = "플레이어에 세워 보기 — 무대에서 크기와 자리를 본다",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Opacity = 0.85,
            VerticalAlignment = VerticalAlignment.Center,
        });

        return new StackPanel
        {
            Spacing = 10,
            Children =
            {
                head,
                new WrapPanel
                {
                    Children =
                    {
                        StandField("옷", outfitBox),
                        StandField("표정", expressionBox),
                        StandField("배경", backgroundBox),
                        StandField("곁에 세울 인물", besideBox),
                    },
                },
                Hint("곁에 세울 인물은 이미 맞춘 인물 옆에 세워 키를 견줄 때 쓴다 — 그 인물은 옷 a · 표정 01(없으면 첫 옷 · 첫 표정)로 선다."),
            },
        };
    }

    private static Control StandField(string label, ComboBox box) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Margin = new Thickness(0, 0, 18, 4),
        Children = { new TextBlock { Text = label, FontSize = 13, VerticalAlignment = VerticalAlignment.Center }, box },
    };

    private void StandInPlayer(string character)
    {
        if (_library is not { } library)
        {
            return;
        }

        // 기다리던 고침을 먼저 쓴다 — 플레이어가 읽을 값은 지금 칸의 값이어야 한다. 못 썼으면 그 까닭이 알림 줄에 남는다.
        if (FlushCharacterEdit() is CharacterWriteOutcome outcome and not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same))
        {
            return;
        }

        StandRequest request = new(
            new StandFigure(character, _standOutfit?.SelectedItem as string, _standExpression?.SelectedItem as string),
            _standBackground,
            _standBeside is { } beside ? new StandFigure(beside) : null);

        SetStatus(PlayerLink.Stand(library.Project, request, _outside).Message);
    }
}
