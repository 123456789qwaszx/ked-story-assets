using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Sa.Core;

namespace Sa.App;

/// <summary>인물 탭의 값 칸 — 지금 넣은 값 · 고칠 수 있는가 · 「화면 높이에 맞추기」를 누를 수 있는가와 그 까닭 — 시험이 본다.</summary>
internal sealed record CharacterEditorView(string Key, CharacterValues Values, bool Editable, bool CanFit, string FitTip, IReadOnlyList<string> Fields);

// 인물의 값 고치기(docs/PLAN.md §6.3 · M2a) — 배율 · 서는 자리는 숫자와 슬라이더로(A7), 이모지의 자리(옷마다)는 숫자로.
// 고칠 때마다 잠깐 멈추면(0.3초) 인물 파일에 쓴다 — 켜 둔 플레이어가 0.5초마다 읽고 그 인물이 선 줄을 다시 튼다.
// 쓰고 나서 칸을 다시 짓지 않는다(끌던 슬라이더 · 치던 칸을 놓치지 않게) — 목록 · 점검 · 파일 줄만 새로 적는다.
// 쓰는 규칙(한 번에 · 모르는 칸 · 바깥의 변경 · 깨진 파일)은 CharacterFile.Write가 지킨다.
public sealed partial class AssetsView
{
    private static readonly TimeSpan EditQuiet = TimeSpan.FromMilliseconds(300);

    private readonly DispatcherTimer _editTimer = new() { Interval = EditQuiet };
    private readonly Dictionary<string, NumericUpDown> _editorBoxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CheckBox> _editorToggles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<TextBox>> _nameBoxes = new(StringComparer.Ordinal);
    private CharacterEdit? _edit;
    private readonly Dictionary<string, Action> _emojiUpdates = [];

    private void SyncEmojiFields()
    {
        _emojiUpdates.GetValueOrDefault("")?.Invoke();
        if (_standOutfit?.SelectedItem is string key) _emojiUpdates.GetValueOrDefault(key)?.Invoke();
    }
    private bool _editPending;
    private TextBlock? _editorFileLine;
    private Button? _fitButton;

    /// <summary>고른 인물의 값 칸 — 시험이 본다. 고른 인물이 없으면 <c>null</c>.</summary>
    internal CharacterEditorView? CharacterEditor => _edit is null || _fitButton is null
        ? null
        : new CharacterEditorView(_edit.Key, _edit.ToValues(), _edit.Editable, _fitButton.IsEnabled, ToolTip.GetTip(_fitButton) as string ?? string.Empty,
            _editorBoxes.Keys.Concat(_editorToggles.Keys).ToList());

    /// <summary>쓰지 않고 기다리는 고침이 있다 — 시험이 본다.</summary>
    internal bool HasPendingEdit => _editPending;

    /// <summary>값 칸 하나에 수를 넣는다(사람이 넣은 것처럼 — 칸의 이벤트를 지난다) — 시험이 쓴다. 칸의 이름은 <see cref="CharacterEditorView.Fields"/>.</summary>
    internal void SetEditorNumber(string field, double value) => _editorBoxes[field].Value = (decimal)value;

    /// <summary>「따로 정한다」를 켜고 끈다 — 시험이 쓴다.</summary>
    internal void SetEditorToggle(string field, bool on) => _editorToggles[field].IsChecked = on;

    /// <summary>표정의 이름을 넣는다(그 번호의 첫 칸에 — 다른 옷의 칸이 따라온다) — 시험이 쓴다.</summary>
    internal void SetExpressionName(string code, string name)
    {
        _nameBoxes[code][0].Text = name;

        // 글 칸은 TextChanged를 뒤에 올린다 — 사람이 칠 때처럼 그 일을 마저 돌린다.
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>그 번호의 이름 칸들의 글(옷마다 하나) — 시험이 본다.</summary>
    internal IReadOnlyList<string> ExpressionNameTexts(string code)
        => _nameBoxes.TryGetValue(code, out List<TextBox>? boxes) ? boxes.Select(box => box.Text ?? string.Empty).ToList() : [];

    /// <summary>「화면 높이에 맞추기」를 누른다 — 시험이 쓴다.</summary>
    internal void PressFit() => _fitButton?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    /// <summary>기다리는 고침을 지금 쓴다 — 다른 인물을 고를 때 · 창을 떠날 때 · 다시 읽기 앞에. 시험도 부른다.</summary>
    internal CharacterWriteOutcome? FlushCharacterEdit()
    {
        _editTimer.Stop();

        if (!_editPending || _edit is not { } edit)
        {
            return null;
        }

        _editPending = false;
        return WriteCharacter(edit.Key, edit.ToValues());
    }

    private void InitCharacterEditing()
    {
        _editTimer.Tick += (_, _) => FlushCharacterEdit();

        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (IsCompact || SelectedTab != 0 || InCastLibrary || _finder.IsVisible || _sheet.IsVisible || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
            if (e.Key is not (Key.Z or Key.Y)) return;
            if (e.Source is TextBox) return;
            TraverseHistory(e.Key == Key.Y || e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    private void EditChanged()
    {
        SyncEmojiFields();
        _updatePlacement?.Invoke();
        _refreshSummary?.Invoke();
        _editPending = true;
        ShowHistory("저장 대기");
        _editTimer.Stop();
        _editTimer.Start();
    }

    // 쓴다 — 결과에 따라 화면을 맞춘다. 쓰지 못했으면 까닭을 알림 줄에.
    partial void CharacterWritten(string key, CharacterWriteOutcome outcome);

    private CharacterWriteOutcome? WriteCharacter(string key, CharacterValues values)
    {
        if (_library?.Characters.FirstOrDefault(character => character.Key == key) is not { } character)
        {
            return null;
        }

        string file = Path.Combine(character.Folder, AssetProject.CharacterFileName);
        string where = AssetProject.Relative(_library.Project, file);
        CharacterWrite write = CharacterFile.Write(file, character.File.Text, values);

        switch (write.Outcome)
        {
            case CharacterWriteOutcome.Written:
                Remember(key, character.File.Text, write.Text);
                RefreshAfterOwnWrite(key);
                ShowHistory("저장됨");
                SetStatus(write.Describe(where));
                break;

            case CharacterWriteOutcome.Same:
                ShowHistory("저장됨");
                break;

            case CharacterWriteOutcome.ChangedOutside:
                // 바깥의 것이 이긴다 — 다시 읽고 다시 짓는다(넣던 값은 버린다).
                Load(_library.Project);
                SetStatus(write.Describe(where));
                break;

            default:
                ShowHistory("저장 실패");
                SetStatus(write.Describe(where));
                break;
        }

        CharacterWritten(key, write.Outcome);
        return write.Outcome;
    }

    // 제가 쓴 뒤 — 폴더를 다시 읽되 값 칸은 그대로 두고, 그것에 매달린 글(탭의 이름 · 목록의 줄 · 점검 · 파일 줄)만 새로 적는다.
    private void RefreshAfterOwnWrite(string key)
    {
        if (_library is null)
        {
            return;
        }

        // 원본 PNG 목록은 그대로 두고 방금 쓴 인물 파일만 다시 읽는다.
        _library = _library with { Characters = _library.Characters.Select(c => c.Key == key
            ? c with { File = CharacterFile.Read(Path.Combine(c.Folder, AssetProject.CharacterFileName)) } : c).ToList() };

        _findings = AssetChecks.Run(_library, _match);

        RefreshCheckTab();

        if (_library.Characters.FirstOrDefault(character => character.Key == key) is not { } character)
        {
            return;
        }

        _stamp = AssetLibrary.AfterWrite(_stamp, Path.Combine(character.Folder, AssetProject.CharacterFileName));
        CharacterSheet sheet = CharacterSheet.Of(_library, character);

        if (_characterList?.Items.OfType<ListBoxItem>().FirstOrDefault(item => item.Tag as string == key) is { } row)
        {
            row.Content = BuildCharacterRow(_library, character);
        }

        if (CharacterDetail is { } detail && detail.Key == key)
        {
            CharacterDetail = detail with { Sheet = sheet };
        }

        ShowFileLine(sheet);
        _refreshFaceOrigin?.Invoke();
        QueueStand();
    }

    // 값 칸 — 배율 · 서는 자리 · 이모지의 자리(· 옷마다) · 「화면 높이에 맞추기」 · 파일 줄.
    private Control BuildEditor(Character character, CharacterSheet sheet, out Control? outfitRows)
    {
        _editorBoxes.Clear();
        _editorToggles.Clear();
        _emojiUpdates.Clear();
        _nameBoxes.Clear();
        _editPending = false;
        _editTimer.Stop();

        CharacterEdit edit = new(character.Key, character.File.Values, editable: character.File.Problem is null);
        _edit = edit;

        StackPanel rows = TransformRows(edit);
        rows.Children.Add(EmojiRow("이모지", "이모지 기준점", edit.Emoji, edit, null, point => { edit.Emoji = point; EditChanged(); }));

        // 옷마다의 이모지 자리는 옷의 줄에 있다(N3 — 소유자 12-11 안 B). 여기에는 폴더가 없는 옷에 적힌 것만 — 걷을 수 있게.
        foreach (string outfit in edit.OutfitEmoji.Keys.Where(outfit => character.Outfits.All(o => o.Key != outfit)).Order(StringComparer.Ordinal).ToList())
        {
            rows.Children.Add(OutfitEmojiRow(edit, outfit, $"의상 {outfit} 이모지"));
        }

        // 옷마다의 배율 · 서는 자리(N3).
        outfitRows = BuildOutfitRows(character, edit);
        if (outfitRows != null) outfitRows.IsEnabled = edit.Editable;

        ScreenFit? fit = CharacterFit.ToScreenHeight(character);
        Button fitButton = new() { Content = "높이 맞춤", FontSize = 12, IsEnabled = edit.Editable && fit is not null };
        ToolTip.SetTip(fitButton, fit is null
            ? "표정 PNG를 먼저 가져오세요."
            : $"{fit.Basis}의 높이({fit.PictureHeight}px)를 기준으로 배율과 위치 Y를 조절합니다.");
        fitButton.Click += (_, _) =>
        {
            if (CharacterFit.ToScreenHeight(character) is { } answer)
            {
                // 인물의 값만 — 옷에 적은 값은 그대로 둔다(옷은 옷의 줄에서 맞춘다).
                SetEditorNumber("배율", answer.Scale);
                SetEditorNumber("자리 y", answer.OffsetY);

                // 못 썼으면 그 까닭이 알림 줄에 남는다.
                if (FlushCharacterEdit() is null or CharacterWriteOutcome.Written or CharacterWriteOutcome.Same)
                {
                    SetStatus(answer.Describe());
                }
            }
        };
        _fitButton = fitButton;

        var head = Columns("*,Auto", Caption(edit.Editable ? "크기와 위치" : "파일 오류", 14), fitButton);
        _editorFileLine = Hint(string.Empty);
        ShowFileLine(sheet);

        rows.IsEnabled = edit.Editable;
        return new StackPanel { Spacing = SilverStyle.Gap, Children = { head, rows, _editorFileLine } };
    }

    private void ShowFileLine(CharacterSheet sheet)
    {
        if (_editorFileLine is not { } line)
        {
            return;
        }

        line.Text = sheet.FileLine;
        line.IsVisible = sheet.FileSeverity != null;
        line.Opacity = sheet.FileSeverity is null ? 0.7 : 1;

        if (sheet.FileSeverity is { } severity)
        {
            line.Foreground = severity == Severity.Wrong ? WrongBrush : LookBrush;
        }
        else
        {
            line.ClearValue(TextBlock.ForegroundProperty);
        }
    }

    // 표정의 작은 그림과 그 아래 이름 칸(A10) — 이름은 인물마다 하나라 옷이 달라도 같은 번호의 칸은 함께 바뀐다.
    private TextBox NameEditor(string code)
    {
        var edit = _edit!;
        var box = new TextBox { Text = edit.ExpressionNames.GetValueOrDefault(code, ""), PlaceholderText = "표정 이름",
            IsEnabled = edit.Editable, FontSize = 12, IsVisible = false };
        if (!_nameBoxes.TryGetValue(code, out var boxes)) _nameBoxes[code] = boxes = [];
        boxes.Add(box);
        box.TextChanging += (_, _) =>
        {
            if (_edit != edit) return;
            string name = box.Text ?? "";
            if (edit.ExpressionNames.GetValueOrDefault(code, "") == name) return;
            if (string.IsNullOrWhiteSpace(name)) edit.ExpressionNames.Remove(code);
            else edit.ExpressionNames[code] = name;
            foreach (var other in boxes.Where(other => other != box)) other.Text = name;
            EditChanged();
        };
        return box;
    }

    // 옷 하나의 이모지 자리 한 줄 — 옷의 줄 안(라벨 「이모지」)이거나, 폴더가 없는 옷이면 인물의 값 아래.
    private Control OutfitEmojiRow(CharacterEdit edit, string outfit, string label)
    {
        Point2? current = edit.OutfitEmoji.TryGetValue(outfit, out Point2 point) ? point : null;

        return EmojiRow($"옷 {outfit} 이모지", label, current, edit, outfit, value =>
        {
            if (value is { } p)
            {
                edit.OutfitEmoji[outfit] = p;
            }
            else
            {
                edit.OutfitEmoji.Remove(outfit);
            }

            EditChanged();
        });
    }

    // 기본 상태에서는 선택 중인 표정과 배율을 따른다. 개별 설정을 켜는 시점의 표시값을 저장한다.
    private Control EmojiRow(string field, string label, Point2? current, CharacterEdit edit, string? outfit, Action<Point2?> changed)
    {
        Point2 point = current ?? edit.EmojiFor(outfit);
        bool syncing = false;
        CheckBox toggle = new() { Content = "개별 설정", IsChecked = current is not null, VerticalAlignment = VerticalAlignment.Center };

        NumericUpDown x = NumberBox($"{field} x", point.X, -5000, 5000, 1, CharacterFile.PointDigits, value => { if (syncing) return; point = point with { X = value }; changed(point); });
        NumericUpDown y = NumberBox($"{field} y", point.Y, -5000, 5000, 1, CharacterFile.PointDigits, value => { if (syncing) return; point = point with { Y = value }; changed(point); });
        x.IsEnabled = y.IsEnabled = current is not null;

        void Refresh()
        {
            if (toggle.IsChecked == true) return;
            point = edit.EmojiFor(outfit);
            syncing = true;
            try { x.Value = (decimal)point.X; y.Value = (decimal)point.Y; }
            finally { syncing = false; }
        }
        _emojiUpdates[outfit ?? ""] = Refresh;
        toggle.IsCheckedChanged += (_, _) =>
        {
            bool on = toggle.IsChecked == true;
            x.IsEnabled = y.IsEnabled = on;
            changed(on ? point : null);
            if (!on) Refresh();
        };

        _editorToggles[field] = toggle;
        ToolTip.SetTip(toggle, "끄면 기본 기준점을 사용합니다. 발 기준 픽셀 단위이며 위쪽이 +Y입니다.");
        return new StackPanel { Spacing = 4, Margin = new Thickness(0,4,0,0), Children =
        {
            Columns("*,Auto", Caption(label, 14), toggle),
            Columns("Auto,*,Auto,*", Caption("X"), x, Caption("Y"), y)
        }};
    }

    // 두 범위에서 같은 행과 같은 입력 순서를 쓴다. 슬라이더 범위 밖의 정밀 입력도 허용한다.
    private StackPanel TransformRows(CharacterEdit edit, string? outfit = null)
    {
        string prefix = outfit == null ? "" : $"옷 {outfit} ";
        double scale = outfit == null ? edit.Scale : edit.ScaleFor(outfit);
        var offset = outfit == null ? new Point2(edit.OffsetX, edit.OffsetY) : edit.OffsetFor(outfit);

        void Apply(double? scale = null, double? x = null, double? y = null)
        {
            if (outfit != null) { OutfitEdited(edit, outfit, scale, x, y); return; }
            edit.Scale = scale ?? edit.Scale;
            edit.OffsetX = x ?? edit.OffsetX;
            edit.OffsetY = y ?? edit.OffsetY;
            SyncOutfitRows(edit);
            EditChanged();
        }

        return new StackPanel { Spacing = SilverStyle.Unit, Children =
        {
            Row("배율", NumberField(prefix + "배율", scale, 0.01, 10, 0.01, CharacterFile.ScaleDigits,
                (0.1, 2.0), 3, v => Apply(scale: v))),
            Row("위치 X", NumberField(prefix + "자리 x", offset.X, -5000, 5000, 1, CharacterFile.PointDigits,
                (-1080, 1080), 0, v => Apply(x: v))),
            Row("위치 Y", NumberField(prefix + "자리 y", offset.Y, -5000, 5000, 1, CharacterFile.PointDigits,
                (-1080, 1080), 0, v => Apply(y: v)))
        }};
    }

    // 수 칸 하나(· 슬라이더) — 슬라이더는 넓게 끌고, 칸은 정확히 넣는다. 둘은 서로 따라간다.
    private Control NumberField(string field, double value, double min, double max, double step, int digits, (double Min, double Max) slide, int slideDigits, Action<double> changed)
    {
        Slider slider = new() { Classes = { "compact" }, Minimum = slide.Min, Maximum = slide.Max, Value = Math.Clamp(value, slide.Min, slide.Max), MinWidth = 40, MinHeight = 30, Height = 32, VerticalAlignment = VerticalAlignment.Center };
        slider.AddHandler(PointerPressedEvent, (_, _) => BeginGesture(), RoutingStrategies.Tunnel);
        slider.AddHandler(PointerReleasedEvent, (_, _) => EndGesture(), RoutingStrategies.Tunnel);
        slider.AddHandler(PointerCaptureLostEvent, (_, _) => EndGesture(), RoutingStrategies.Bubble, handledEventsToo: true);
        bool syncing = false;

        NumericUpDown box = NumberBox(field, value, min, max, step, digits, number =>
        {
            if (!syncing)
            {
                syncing = true;
                slider.Value = Math.Clamp(number, slide.Min, slide.Max);
                syncing = false;
            }

            changed(number);
        });

        slider.ValueChanged += (_, e) =>
        {
            if (syncing)
            {
                return;
            }

            // 칸이 바뀌면 칸의 이벤트가 changed를 부른다 — 여기서 또 부르지 않는다.
            syncing = true;
            box.Value = (decimal)Math.Round(e.NewValue, slideDigits, MidpointRounding.AwayFromZero);
            syncing = false;
        };

        if (!field.EndsWith("배율", StringComparison.Ordinal)) return Columns("92,*", box, slider);
        TextBlock percent = Caption($"{box.Value:0.##%}", 12);
        box.ValueChanged += (_, _) => percent.Text = $"{box.Value:0.##%}";
        percent.Foreground = SilverStyle.Muted;
        percent.HorizontalAlignment = HorizontalAlignment.Right;
        return Columns("92,*,Auto", box, slider, percent);
    }

    private NumericUpDown NumberBox(string field, double value, double min, double max, double step, int digits, Action<double> changed)
    {
        NumericUpDown box = new()
        {
            Tag = field,
            Value = (decimal)value,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Increment = (decimal)step,
            FormatString = "0." + new string('#', digits),
            FontSize = SilverStyle.Body,
            ShowButtonSpinner = false,
            TextAlignment = TextAlignment.Right,
            MinWidth = 48,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };

        box.ValueChanged += (_, e) =>
        {
            if (e.NewValue is { } number)
            {
                changed((double)Math.Round(number, digits, MidpointRounding.AwayFromZero));
            }
        };

        _editorBoxes[field] = box;
        return box;
    }

    private static Control Row(string label, Control value)
        => Columns("46,*", Caption(label), value);

    // 고치는 중인 값 — 칸들이 바꾸고, 쓸 때 CharacterValues로.
    private sealed class CharacterEdit(string key, CharacterValues values, bool editable)
    {
        public string Key { get; } = key;

        public bool Editable { get; } = editable;

        public double Scale { get; set; } = values.Scale;

        public double OffsetX { get; set; } = values.Offset.X;

        public double OffsetY { get; set; } = values.Offset.Y;

        public Point2? Emoji { get; set; } = values.Emoji;
        public int FaceHeight { get; set; }

        public Point2 EmojiFor(string? outfit)
        {
            if (outfit != null && OutfitEmoji.TryGetValue(outfit, out var own)) return own;
            double scale = outfit == null ? Scale : ScaleFor(outfit);
            return Emoji ?? new Point2(0, FaceHeight > 0 ? Math.Min(5000, Math.Round(FaceHeight * scale * 0.75)) : 800);
        }

        public Dictionary<string, Point2> OutfitEmoji { get; } = new(values.OutfitEmoji, StringComparer.Ordinal);

        public Dictionary<string, string> ExpressionNames { get; } = new(values.ExpressionNames, StringComparer.Ordinal);

        /// <summary>옷마다의 배율 · 서는 자리 — 파일에 적힌 옷의 이름 그대로.</summary>
        public Dictionary<string, OutfitAnchor> OutfitAnchors { get; } = new(values.OutfitAnchors, StringComparer.Ordinal);

        public OutfitAnchor? AnchorOf(string outfit) => ToValues().AnchorOf(outfit);

        public double ScaleFor(string outfit) => AnchorOf(outfit)?.Scale ?? Scale;

        public Point2 OffsetFor(string outfit) => AnchorOf(outfit)?.Offset ?? new Point2(OffsetX, OffsetY);

        /// <summary>그 옷의 값을 바꾼다 — 비우면(<c>null</c> · 빈 값) 걷는다. 파일에 대소문자만 다른 이름이 있으면 그 이름에 적는다(같은 옷이 둘이 되지 않게).</summary>
        public void SetAnchor(string outfit, OutfitAnchor? anchor)
        {
            string key = OutfitAnchors.Keys.LastOrDefault(existing => string.Equals(existing.Trim(), outfit.Trim(), StringComparison.OrdinalIgnoreCase)) ?? outfit;

            if (anchor is null || anchor.IsEmpty)
            {
                OutfitAnchors.Remove(key);
            }
            else
            {
                OutfitAnchors[key] = anchor;
            }
        }

        public CharacterValues ToValues() => new(Scale, new Point2(OffsetX, OffsetY), Emoji, new Dictionary<string, Point2>(OutfitEmoji, StringComparer.Ordinal))
        {
            ExpressionNames = new Dictionary<string, string>(ExpressionNames, StringComparer.Ordinal),
            OutfitAnchors = new Dictionary<string, OutfitAnchor>(OutfitAnchors, StringComparer.Ordinal),
        };
    }
}
