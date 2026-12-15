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
    private readonly Dictionary<string, Control> _outfitPanels = [];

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
        _outfitPanels.Clear();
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
        if (severity != null) rows.Children.Add(notice);

        foreach (Outfit outfit in character.Outfits)
        {
            Control row = BuildOutfitRow(character, outfit, edit);
            _outfitPanels[outfit.Key] = row;
            rows.Children.Add(row);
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
            ? $"의상 {key} · {outfit.Expressions[0].Code} — {outfit.Expressions[0].Width}×{outfit.Expressions[0].Height}"
            : $"의상 {key}에 표정이 없습니다.");

        TextBlock state = new() { FontSize = 12, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center };

        NumericUpDown scale = NumberBox($"{field} 배율", edit.ScaleFor(key), 0.01, 10, 0.01, CharacterFile.ScaleDigits, value => OutfitEdited(edit, key, scale: value));
        NumericUpDown x = NumberBox($"{field} 자리 x", edit.OffsetFor(key).X, -5000, 5000, 1, CharacterFile.PointDigits, value => OutfitEdited(edit, key, x: value));
        NumericUpDown y = NumberBox($"{field} 자리 y", edit.OffsetFor(key).Y, -5000, 5000, 1, CharacterFile.PointDigits, value => OutfitEdited(edit, key, y: value));

        ScreenFit? fit = CharacterFit.ToScreenHeight(character, key);
        Button fitButton = new() { Content = "높이 맞춤", IsEnabled = edit.Editable && fit is not null, FontSize = 12 };
        ToolTip.SetTip(fitButton, fit is null
            ? $"의상 {key}에 표정 PNG를 먼저 가져오세요."
            : $"의상 {key}의 배율과 위치 Y를 화면 높이에 맞춥니다.");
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

        Button follow = new() { Content = "기본값 사용", FontSize = 12 };
        ToolTip.SetTip(follow, $"의상 {key}에 인물 기본 배율과 위치를 적용합니다. 이모지 기준점은 유지됩니다.");
        follow.Click += (_, _) =>
        {
            edit.SetAnchor(key, null);
            SyncOutfitRows(edit);
            EditChanged();
        };

        _outfitRows[key] = new OutfitRow(state, scale, x, y, fitButton, follow);

        var head = Columns("40,*", picture, new StackPanel { Children = { Caption($"의상 {key}"), state } });
        state.TextWrapping = TextWrapping.Wrap;
        StackPanel body = new() { Spacing = 6, Children =
        {
            head, Tools(fitButton, follow),
            Columns("*,*,*", Hint("배율"), Hint("위치 X"), Hint("위치 Y")),
            Columns("*,*,*", scale, x, y),
            OutfitEmojiRow(character, edit, key, "이모지 기준점", OutfitLabelWidth)
        }};
        ShowOutfitRow(edit, key);
        return Card(body);
    }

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
        row.State.Text = (anchor?.Scale == null, anchor?.Offset == null) switch
        {
            (true, true) => "기본값 사용 중 · 수정하면 이 의상에만 적용",
            (false, true) => "배율 개별 설정 · 위치 기본값",
            (true, false) => "배율 기본값 · 위치 개별 설정",
            _ => "배율과 위치 개별 설정"
        };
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
