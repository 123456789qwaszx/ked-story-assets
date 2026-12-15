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
public sealed partial class MainWindow
{
    private static readonly TimeSpan EditQuiet = TimeSpan.FromMilliseconds(300);

    private readonly DispatcherTimer _editTimer = new() { Interval = EditQuiet };
    private readonly Dictionary<string, NumericUpDown> _editorBoxes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CheckBox> _editorToggles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<TextBox>> _nameBoxes = new(StringComparer.Ordinal);
    private CharacterEdit? _edit;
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

        // 창을 떠나면(플레이어로 가면) 곧 쓴다 — 기다리지 않는다.
        Closing += (_, _) => FlushCharacterEdit();
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (SelectedTab != 0 || _sheet.IsVisible || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
            if (e.Key is not (Key.Z or Key.Y)) return;
            if (e.Source is TextBox) return;
            TraverseHistory(e.Key == Key.Y || e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => FlushCharacterEdit();
    }

    private void EditChanged()
    {
        _editPending = true;
        ShowHistory("저장 대기");
        _editTimer.Stop();
        _editTimer.Start();
    }

    // 쓴다 — 결과에 따라 화면을 맞춘다. 쓰지 못했으면 까닭을 알림 줄에.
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
        QueueStand();
    }

    // 값 칸 — 배율 · 서는 자리 · 이모지의 자리(· 옷마다) · 「화면 높이에 맞추기」 · 파일 줄.
    private Control BuildEditor(Character character, CharacterSheet sheet, out Control? outfitRows)
    {
        _editorBoxes.Clear();
        _editorToggles.Clear();
        _nameBoxes.Clear();
        _editPending = false;
        _editTimer.Stop();

        CharacterEdit edit = new(character.Key, character.File.Values, editable: character.File.Problem is null);
        _edit = edit;

        StackPanel rows = new() { Spacing = 8 };

        rows.Children.Add(Row("배율",
            NumberField("배율", edit.Scale, 0.01, 10, 0.01, CharacterFile.ScaleDigits, (0.1, 2.0), 3, value => { edit.Scale = value; SyncOutfitRows(edit); EditChanged(); })));

        rows.Children.Add(Row("위치 X",
            NumberField("자리 x", edit.OffsetX, -5000, 5000, 1, CharacterFile.PointDigits, (-1080, 1080), 0, value => { edit.OffsetX = value; SyncOutfitRows(edit); EditChanged(); })));

        rows.Children.Add(Row("위치 Y",
            NumberField("자리 y", edit.OffsetY, -5000, 5000, 1, CharacterFile.PointDigits, (-1080, 1080), 0, value => { edit.OffsetY = value; SyncOutfitRows(edit); EditChanged(); })));

        rows.Children.Add(EmojiRow("이모지", "이모지 기준점", edit.Emoji, character, edit.Scale, point => { edit.Emoji = point; EditChanged(); }));

        // 옷마다의 이모지 자리는 옷의 줄에 있다(N3 — 소유자 12-11 안 B). 여기에는 폴더가 없는 옷에 적힌 것만 — 걷을 수 있게.
        foreach (string outfit in edit.OutfitEmoji.Keys.Where(outfit => character.Outfits.All(o => o.Key != outfit)).Order(StringComparer.Ordinal).ToList())
        {
            rows.Children.Add(OutfitEmojiRow(character, edit, outfit, $"옷 {outfit}의 이모지"));
        }

        // 옷마다의 배율 · 서는 자리(N3).
        outfitRows = BuildOutfitRows(character, edit);
        if (outfitRows != null) outfitRows.IsEnabled = edit.Editable;

        ScreenFit? fit = CharacterFit.ToScreenHeight(character);
        Button fitButton = new() { Content = "화면 높이에 맞추기", FontSize = 12, IsEnabled = edit.Editable && fit is not null };
        ToolTip.SetTip(fitButton, fit is null
            ? "셈할 표정 그림이 없다 — <옷>/<표정 번호>.png를 넣는다"
            : $"그림의 높이가 화면 높이({AssetProject.ScreenHeight})에 꼭 차게 — 배율과 자리 y를 채운다({fit.Basis}의 높이 {fit.PictureHeight})");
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

        DockPanel head = new();
        DockPanel.SetDock(fitButton, Dock.Right);
        head.Children.Add(fitButton);
        head.Children.Add(new TextBlock
        {
            Text = edit.Editable ? "인물 기본값" : "파일 오류",
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Opacity = 0.85,
            VerticalAlignment = VerticalAlignment.Center,
        });

        _editorFileLine = Hint(string.Empty);
        ShowFileLine(sheet);

        rows.IsEnabled = edit.Editable;
        return new StackPanel { Spacing = 10, Children = { head, rows, _editorFileLine } };
    }

    private void ShowFileLine(CharacterSheet sheet)
    {
        if (_editorFileLine is not { } line)
        {
            return;
        }

        line.Text = sheet.FileLine;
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
    private Control NamedTile(Control tile, string code)
    {
        if (_edit is not { } edit)
        {
            return tile;
        }

        TextBox box = new()
        {
            Text = edit.ExpressionNames.GetValueOrDefault(code, string.Empty),
            PlaceholderText = "이름",
            FontSize = 11,
            Width = ExpressionTileWidth + 12,
            Margin = new Thickness(0, 3, 0, 0),
            IsEnabled = edit.Editable,
        };
        ToolTip.SetTip(box, $"표정 {code}의 이름 — 붙여도 되고 안 붙여도 된다. 옷이 달라도 같은 번호는 같은 이름이다");

        if (!_nameBoxes.TryGetValue(code, out List<TextBox>? boxes))
        {
            boxes = [];
            _nameBoxes[code] = boxes;
        }

        boxes.Add(box);

        box.TextChanging += (_, _) =>
        {
            if (_edit != edit) return;
            string name = box.Text ?? string.Empty;

            if ((edit.ExpressionNames.GetValueOrDefault(code, string.Empty)) == name)
            {
                return;
            }

            if (name.Trim().Length > 0)
            {
                edit.ExpressionNames[code] = name;
            }
            else
            {
                edit.ExpressionNames.Remove(code);
            }

            // 다른 옷의 같은 번호 칸을 따라 맞춘다 — 그 칸의 이벤트는 값이 같아 위에서 멈춘다.
            foreach (TextBox other in boxes.Where(other => other != box))
            {
                other.Text = name;
            }

            EditChanged();
        };

        return new StackPanel { Children = { tile, box } };
    }

    // 옷 하나의 이모지 자리 한 줄 — 옷의 줄 안(라벨 「이모지」)이거나, 폴더가 없는 옷이면 인물의 값 아래.
    private Control OutfitEmojiRow(Character character, CharacterEdit edit, string outfit, string label, double labelWidth = RowLabelWidth)
    {
        Point2? current = edit.OutfitEmoji.TryGetValue(outfit, out Point2 point) ? point : null;

        return EmojiRow($"옷 {outfit} 이모지", label, current, character, edit.Scale, value =>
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
        }, labelWidth);
    }

    // 이모지의 자리 한 줄 — 「따로 정한다」를 끄면 무대의 기본 자리(파일에서 칸을 걷는다).
    private Control EmojiRow(string field, string label, Point2? current, Character character, double scale, Action<Point2?> changed, double labelWidth = RowLabelWidth)
    {
        // 처음 켤 때의 자리 — 그린 그림 높이의 4분의 3(머리께). 손으로 맞출 출발점일 뿐이다.
        double height = character.Outfits.SelectMany(outfit => outfit.Expressions).Select(expression => expression.Height).FirstOrDefault();
        Point2 start = current ?? new Point2(0, Math.Round(height > 0 ? height * scale * 0.75 : 800));
        Point2 point = start;

        CheckBox toggle = new() { Content = "개별 설정", IsChecked = current is not null, VerticalAlignment = VerticalAlignment.Center };

        NumericUpDown x = NumberBox($"{field} x", point.X, -5000, 5000, 1, CharacterFile.PointDigits, value => { point = point with { X = value }; changed(point); });
        NumericUpDown y = NumberBox($"{field} y", point.Y, -5000, 5000, 1, CharacterFile.PointDigits, value => { point = point with { Y = value }; changed(point); });
        x.IsEnabled = y.IsEnabled = current is not null;

        toggle.IsCheckedChanged += (_, _) =>
        {
            bool on = toggle.IsChecked == true;
            x.IsEnabled = y.IsEnabled = on;
            changed(on ? point : null);
        };

        _editorToggles[field] = toggle;
        ToolTip.SetTip(toggle, "끄면 무대의 기본 자리에 뜬다 — 발에서 잰 px, y는 위");
        return new StackPanel { Spacing = 3, Children =
        {
            Columns("*,Auto", Hint(label), toggle),
            Columns("Auto,*,Auto,*", Caption("X", 11), x, Caption("Y", 11), y)
        }};
    }

    // 수 칸 하나(· 슬라이더) — 슬라이더는 넓게 끌고, 칸은 정확히 넣는다. 둘은 서로 따라간다.
    private Control NumberField(string field, double value, double min, double max, double step, int digits, (double Min, double Max) slide, int slideDigits, Action<double> changed)
    {
        Slider slider = new() { Minimum = slide.Min, Maximum = slide.Max, Value = Math.Clamp(value, slide.Min, slide.Max), MinWidth = 52, Height = 42, VerticalAlignment = VerticalAlignment.Center };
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

        if (field != "배율") return Columns("100,*", box, slider);
        TextBlock percent = Caption($"{box.Value:0.##%}", 12);
        box.ValueChanged += (_, _) => percent.Text = $"{box.Value:0.##%}";
        return Columns("82,*,60", box, slider, percent);
    }

    private NumericUpDown NumberBox(string field, double value, double min, double max, double step, int digits, Action<double> changed)
    {
        NumericUpDown box = new()
        {
            Value = (decimal)value,
            Minimum = (decimal)min,
            Maximum = (decimal)max,
            Increment = (decimal)step,
            FormatString = "0." + new string('#', digits),
            FontSize = 12,
            ShowButtonSpinner = false,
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

    private const double RowLabelWidth = 60;

    private static Control Row(string label, Control value)
        => Columns("46,*", Caption(label, 12), value);

    // 고치는 중인 값 — 칸들이 바꾸고, 쓸 때 CharacterValues로.
    private sealed class CharacterEdit(string key, CharacterValues values, bool editable)
    {
        public string Key { get; } = key;

        public bool Editable { get; } = editable;

        public double Scale { get; set; } = values.Scale;

        public double OffsetX { get; set; } = values.Offset.X;

        public double OffsetY { get; set; } = values.Offset.Y;

        public Point2? Emoji { get; set; } = values.Emoji;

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
