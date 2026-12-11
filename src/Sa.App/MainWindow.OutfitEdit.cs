using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

// 옷마다의 배율 · 서는 자리(N3 — docs/PLAN.md §8.10 · 플레이어 0.5부터) — 인물의 값 아래에 옷마다 한 줄.
// 옷에 적지 않은 칸은 칸마다 인물의 값을 따른다 — 그 칸은 흐리게 인물의 값을 보이고, 고치면 그 옷의 값이 된다.
// 「화면 높이에 맞추기」는 그 옷의 첫 표정으로 셈하고, 「인물 값 따르기」는 그 옷의 배율 · 자리를 걷는다(이모지의 자리는 그대로).
// 그 옷의 이모지 자리도 이 줄에 있다(소유자 12-11 — 한 옷의 값을 한곳에).
// 쓰는 길은 인물의 값과 같다 — 잠깐 멈추면 CharacterFile.Write 하나로.
public sealed partial class MainWindow
{
    private const double Following = 0.45;

    // 옷 줄의 첫 라벨(배율 · 이모지)의 너비 — 두 줄의 칸이 나란히 서게.
    private const double OutfitLabelWidth = 46;

    private readonly Dictionary<string, OutfitRow> _outfitRows = new(StringComparer.Ordinal);
    private bool _syncingOutfits;

    /// <summary>옷 줄의 형편 글(「인물의 값을 따른다」 …) — 시험이 본다. 그 옷의 줄이 없으면 <c>null</c>.</summary>
    internal string? OutfitStateText(string outfit) => _outfitRows.TryGetValue(outfit, out OutfitRow? row) ? row.State.Text : null;

    /// <summary>옷 줄의 칸이 인물의 값을 따르는가(흐린가) — 배율 · 자리 — 시험이 본다.</summary>
    internal (bool Scale, bool Offset) OutfitFollowing(string outfit)
        => _outfitRows.TryGetValue(outfit, out OutfitRow? row) ? (row.ScaleBox.Opacity < 1, row.XBox.Opacity < 1) : (false, false);

    /// <summary>옷 줄의 칸에 보이는 수 — 배율 · 자리 x · y — 시험이 본다.</summary>
    internal (double Scale, double X, double Y) OutfitShown(string outfit)
    {
        OutfitRow row = _outfitRows[outfit];
        return ((double)(row.ScaleBox.Value ?? 0), (double)(row.XBox.Value ?? 0), (double)(row.YBox.Value ?? 0));
    }

    /// <summary>옷마다의 값에 붙인 말 — 시험이 본다.</summary>
    internal string? OutfitNoticeText { get; private set; }

    /// <summary>그 옷의 「화면 높이에 맞추기」를 누른다 — 시험이 쓴다.</summary>
    internal void PressOutfitFit(string outfit) => _outfitRows[outfit].Fit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    /// <summary>그 옷의 「인물 값 따르기」를 누른다 — 시험이 쓴다.</summary>
    internal void PressOutfitFollow(string outfit) => _outfitRows[outfit].Follow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    // 옷마다의 줄들 — 옷이 둘 이상이거나 파일에 이미 옷의 값(배율 · 자리 · 이모지)이 적혀 있으면. 옷의 이름은 폴더의 이름이다.
    private Control? BuildOutfitRows(Character character, CharacterEdit edit)
    {
        _outfitRows.Clear();
        OutfitNoticeText = null;

        if (character.Outfits.Count < 2 && edit.OutfitAnchors.Count == 0 && !character.Outfits.Any(outfit => edit.OutfitEmoji.ContainsKey(outfit.Key)))
        {
            return null;
        }

        (string text, Severity? severity) = CharacterSheet.OutfitNotice(PlayerLink.InstalledVersion(_outside));
        OutfitNoticeText = text;

        TextBlock notice = Hint(text);

        if (severity is { } weight)
        {
            notice.Opacity = 1;
            notice.Foreground = weight == Severity.Wrong ? WrongBrush : LookBrush;
        }

        StackPanel rows = new() { Spacing = 10 };
        rows.Children.Add(new TextBlock { Text = "옷마다", FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85 });
        rows.Children.Add(notice);

        foreach (Outfit outfit in character.Outfits)
        {
            rows.Children.Add(BuildOutfitRow(character, outfit, edit));
        }

        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 10, 0, 0),
            Child = rows,
        };
    }

    private Control BuildOutfitRow(Character character, Outfit outfit, CharacterEdit edit)
    {
        string key = outfit.Key;
        string field = $"옷 {key}";

        Control picture = outfit.Expressions.Count > 0
            ? Thumbnails.Create(outfit.Expressions[0].File, 40, 56)
            : new Border { Width = 40, Height = 56 };
        ToolTip.SetTip(picture, outfit.Expressions.Count > 0
            ? $"옷 {key}의 {outfit.Expressions[0].Code} — {outfit.Expressions[0].Width}×{outfit.Expressions[0].Height}"
            : $"옷 {key}에 표정 그림이 없다");

        TextBlock state = new() { FontSize = 12, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center };

        NumericUpDown scale = NumberBox($"{field} 배율", edit.ScaleFor(key), 0.01, 10, 0.01, CharacterFile.ScaleDigits, value => OutfitEdited(edit, key, scale: value));
        NumericUpDown x = NumberBox($"{field} 자리 x", edit.OffsetFor(key).X, -5000, 5000, 1, CharacterFile.PointDigits, value => OutfitEdited(edit, key, x: value));
        NumericUpDown y = NumberBox($"{field} 자리 y", edit.OffsetFor(key).Y, -5000, 5000, 1, CharacterFile.PointDigits, value => OutfitEdited(edit, key, y: value));

        ScreenFit? fit = CharacterFit.ToScreenHeight(character, key);
        Button fitButton = new() { Content = "화면 높이에 맞추기", IsEnabled = edit.Editable && fit is not null, FontSize = 12 };
        ToolTip.SetTip(fitButton, fit is null
            ? $"옷 {key}에 셈할 표정 그림이 없다"
            : $"옷 {key}의 그림 높이가 화면 높이({AssetProject.ScreenHeight})에 꼭 차게 — 그 옷의 배율과 자리 y를 채운다({fit.Basis}의 높이 {fit.PictureHeight})");
        fitButton.Click += (_, _) =>
        {
            if (CharacterFit.ToScreenHeight(character, key) is not { } answer)
            {
                return;
            }

            edit.SetAnchor(key, new OutfitAnchor(answer.Scale, new Point2(edit.OffsetFor(key).X, answer.OffsetY)));
            SyncOutfitRows(edit);
            EditChanged();

            if (FlushCharacterEdit() is null or CharacterWriteOutcome.Written or CharacterWriteOutcome.Same)
            {
                SetStatus(answer.Describe());
            }
        };

        Button follow = new() { Content = "인물 값 따르기", FontSize = 12 };
        ToolTip.SetTip(follow, $"옷 {key}의 배율 · 서는 자리를 걷는다 — 인물의 값으로 선다(이모지의 자리는 그대로)");
        follow.Click += (_, _) =>
        {
            edit.SetAnchor(key, null);
            SyncOutfitRows(edit);
            EditChanged();
        };

        _outfitRows[key] = new OutfitRow(state, scale, x, y, fitButton, follow);

        StackPanel head = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = field, FontSize = 13, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                state,
            },
        };

        StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 6, Children = { fitButton, follow } };
        DockPanel top = new();
        DockPanel.SetDock(buttons, Dock.Right);
        top.Children.Add(buttons);
        top.Children.Add(head);

        StackPanel numbers = new()
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                Label("배율", OutfitLabelWidth), scale,
                Label("자리 x"), x,
                Label("y"), y,
            },
        };

        Control emoji = OutfitEmojiRow(character, edit, key, "이모지", OutfitLabelWidth);
        StackPanel body = new() { Spacing = 6, Children = { top, numbers, emoji } };

        Grid row = new() { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 12 };
        row.Children.Add(picture);
        Grid.SetColumn(body, 1);
        row.Children.Add(body);

        ShowOutfitRow(edit, key);
        return row;

        static TextBlock Label(string text, double width = double.NaN) => new() { Text = text, Width = width, FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
    }

    // 사람이 옷의 칸을 고쳤다 — 그 칸을 옷의 값으로 적는다(다른 칸은 그대로 — 따르던 칸은 계속 따른다).
    private void OutfitEdited(CharacterEdit edit, string outfit, double? scale = null, double? x = null, double? y = null)
    {
        if (_syncingOutfits)
        {
            return;
        }

        OutfitAnchor current = edit.AnchorOf(outfit) ?? new OutfitAnchor(null, null);

        if (scale is { } s)
        {
            current = current with { Scale = s };
        }

        if (x is not null || y is not null)
        {
            Point2 offset = edit.OffsetFor(outfit);
            current = current with { Offset = new Point2(x ?? offset.X, y ?? offset.Y) };
        }

        edit.SetAnchor(outfit, current);
        ShowOutfitRow(edit, outfit);
        EditChanged();
    }

    // 인물의 값이 바뀌었거나 옷의 값을 통째로 바꿨다 — 칸들이 보일 수를 다시 맞춘다(칸의 이벤트는 고침으로 치지 않는다).
    private void SyncOutfitRows(CharacterEdit edit)
    {
        foreach (string outfit in _outfitRows.Keys)
        {
            ShowOutfitRow(edit, outfit);
        }
    }

    private void ShowOutfitRow(CharacterEdit edit, string outfit)
    {
        if (!_outfitRows.TryGetValue(outfit, out OutfitRow? row))
        {
            return;
        }

        OutfitAnchor? anchor = edit.AnchorOf(outfit);

        _syncingOutfits = true;

        try
        {
            Set(row.ScaleBox, edit.ScaleFor(outfit));
            Set(row.XBox, edit.OffsetFor(outfit).X);
            Set(row.YBox, edit.OffsetFor(outfit).Y);
        }
        finally
        {
            _syncingOutfits = false;
        }

        row.ScaleBox.Opacity = anchor?.Scale is null ? Following : 1;
        row.XBox.Opacity = row.YBox.Opacity = anchor?.Offset is null ? Following : 1;
        row.State.Text = CharacterSheet.OutfitState(edit.ToValues(), outfit);
        row.Follow.IsEnabled = edit.Editable && anchor is { IsEmpty: false };

        static void Set(NumericUpDown box, double value)
        {
            if (box.Value != (decimal)value)
            {
                box.Value = (decimal)value;
            }
        }
    }

    private sealed record OutfitRow(TextBlock State, NumericUpDown ScaleBox, NumericUpDown XBox, NumericUpDown YBox, Button Fit, Button Follow);
}
