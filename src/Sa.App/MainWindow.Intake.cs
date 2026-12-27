using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Sa.Core;

namespace Sa.App;

/// <summary>넣기 전의 확인 — 한 줄(파일 하나). 시험이 본다.</summary>
internal sealed record IntakeRowView(string Source, string Name, IntakeState State, string? Why, string? Note, bool Replace);

/// <summary>넣기 전의 확인 — 머리 · 덧붙이는 말 · (새 옷이면) 옷의 이름 · 줄들 · 넣을 수. 시험이 본다.</summary>
internal sealed record IntakeSheetView(string Title, string? Notice, string? OutfitName, IReadOnlyList<IntakeRowView> Rows, int PlaceCount);

/// <summary>「새 인물…」의 창 — 이름 · 첫 옷 · 막힌 까닭 · 표정 그림의 줄들. 시험이 본다.</summary>
internal sealed record NewCharacterView(string Name, string Outfit, string? Problem, IReadOnlyList<IntakeRowView> Rows, bool CanCreate);

/// <summary>빼기의 확인 — 머리 · 갈 자리 · 대본이 부르는지의 한 줄 · 곳의 목록 · 단추의 글 · 묻는 중인가. 시험이 본다.</summary>
internal sealed record RemovalSheetView(string Title, string Place, string Line, IReadOnlyList<string> Uses, string ConfirmText, bool Asking);

// 넣기와 빼기(N2 — docs/PLAN.md §6 · §8.9) — 탭의 칸에 끌어 놓거나 「넣기…」로 고르면 넣기 전의 확인이 언제나 한 장 뜬다(갈 자리 · 이름 · 막힌 까닭).
// 「새 인물…」은 이름 · 첫 옷 · 표정 그림을 받아 인물 폴더와 인물 파일을 만든다. 빼기는 칸의 오른쪽 클릭 메뉴(옷 · 인물은 머리의 단추)에서 —
// 빼기 직전에 대본에게 새로 묻고, 부르면 어디서 몇 곳인지 보인다. 지우지 않는다 — 언제나 휴지통이다.
// 확인은 창 위에 덮는 한 장(_sheet)이다 — 창을 따로 띄우지 않는다. 셈은 모두 Sa.Core(AssetIntake · AssetRemoval)가 한다.
public sealed partial class AssetsView
{
    private static readonly IBrush DropBrush = new SolidColorBrush(Color.Parse("#FF3B8DE0"));
    private static readonly IBrush DropFill = new SolidColorBrush(Color.Parse("#223B8DE0"));
    private static readonly IBrush ScrimBrush = new SolidColorBrush(Color.Parse("#B0000000"));
    private static readonly IBrush SheetBrush = new SolidColorBrush(Color.Parse("#FFFAFAF8"));
    private static readonly IBrush OkBrush = new SolidColorBrush(Color.Parse("#FF15654A"));

    private readonly Border _sheet = new() { IsVisible = false, Background = ScrimBrush };

    // 끌어 놓는 자리 — 이름마다 받는 일(시험이 부른다). 탭을 다시 지으면 새로 붙는다.
    private readonly Dictionary<string, Action<IReadOnlyList<string>>> _dropZones = [];

    // 빼는 것 — (자리, 이름)마다. 칸의 오른쪽 클릭 메뉴와 머리의 단추가 연다.
    private readonly Dictionary<(string Zone, string Key), RemovalTarget> _removables = [];

    internal Func<FilePickerOpenOptions, Task<IReadOnlyList<string>>>? IntakePicker { get; set; }
    private IntakePlan? _intake;
    private Character? _intakeCharacter;   // 새 옷이면 그 인물 — 옷의 이름을 고치면 넣을 곳이 바뀐다
    private string? _intakeOutfit;

    private (string Name, string Outfit, List<string> Sources)? _newCharacter;

    private RemovalTarget? _removal;
    private ScriptMatch? _removalMatch;
    private string? _removalStamp;
    private int _removalGeneration;

    // 넣거나 뺀 뒤 알림 줄에 남길 글 — 다시 훑어도(뒤의 맞대기가 끝나도) 지우지 않는다. 사람이 다시 훑으면 걷힌다.
    private string? _actionStatus;

    /// <summary>넣기 전의 확인 — 떠 있지 않으면 <c>null</c>. 시험이 본다.</summary>
    internal IntakeSheetView? IntakeSheet { get; private set; }

    /// <summary>「새 인물…」의 창 — 떠 있지 않으면 <c>null</c>. 시험이 본다.</summary>
    internal NewCharacterView? NewCharacterSheet { get; private set; }

    /// <summary>빼기의 확인 — 떠 있지 않으면 <c>null</c>. 시험이 본다.</summary>
    internal RemovalSheetView? RemovalSheet { get; private set; }

    /// <summary>빼기 전에 대본에게 묻는 일 — 시험이 끝나기를 기다린다.</summary>
    internal Task Asking { get; private set; } = Task.CompletedTask;

    /// <summary>끌어 놓는 자리의 이름들 — 시험이 본다.</summary>
    internal IReadOnlyList<string> DropZones => [.. _dropZones.Keys];

    /// <summary>빼는 것의 (자리, 이름)들 — 오른쪽 클릭 메뉴 · 단추가 있는 것. 시험이 본다.</summary>
    internal IReadOnlyList<(string Zone, string Key)> Removables => [.. _removables.Keys];

    /// <summary>그 자리에 파일들을 끌어 놓은 것과 같다 — 시험이 쓴다(헤드리스에서 진짜 끌기는 흉내 내지 않는다).</summary>
    internal void DropFiles(string zone, IReadOnlyList<string> files) => _dropZones[zone](files);

    /// <summary>넣기 전의 확인에서 그 줄의 이름을 고친다 — 시험이 쓴다.</summary>
    internal void SetIntakeName(int index, string name)
    {
        if (_intake is not null)
        {
            _intake = _intake.WithName(index, name);
            ShowIntake();
        }
    }

    /// <summary>넣기 전의 확인에서 그 줄을 바꿔 넣을지 고른다 — 시험이 쓴다.</summary>
    internal void SetIntakeReplace(int index, bool replace)
    {
        if (_intake is not null)
        {
            _intake = _intake.WithReplace(index, replace);
            ShowIntake();
        }
    }

    /// <summary>새 의상 이름을 고친다 — 시험이 쓴다.</summary>
    internal void SetIntakeOutfit(string outfit)
    {
        if (_intake is not null && _intakeCharacter is not null)
        {
            _intakeOutfit = outfit.Trim().ToLowerInvariant();
            _intake = AssetIntake.Plan(IntakeTarget.Outfit(_intakeCharacter, _intakeOutfit), _intake.Sources);
            ShowIntake();
        }
    }

    /// <summary>「넣기」 — 시험이 쓴다.</summary>
    internal void ConfirmIntake()
    {
        if (_intake is not { PlaceCount: > 0 } plan)
        {
            return;
        }

        if (_disposed || _library?.Project != plan.Target.Project) return;
        var replacement = _replacement;
        if (replacement != null && (!CanReplace(replacement.Path) || ActiveFile(_library) != replacement.Path))
        {
            CloseSheet();
            SetStatus("선택한 파일이 바뀌었습니다. 다시 확인하세요.");
            return;
        }
        FlushCharacterEdit();
        IntakeResult result = AssetIntake.Apply(plan, _outside);
        if (plan.Target.Kind == IntakeKind.Expression && _selectedCharacter is { } key &&
            result.Placed.FirstOrDefault() is { } first)
        {
            _portraits[key] = (Path.GetFileName(plan.Target.Folder).ToLowerInvariant(), first.Name);
        }
        if (replacement == null && plan.Target.Kind is IntakeKind.Background or IntakeKind.CutInPanel or IntakeKind.Popup or IntakeKind.Emoji &&
            result.Placed.FirstOrDefault() is { Destination: { } destination })
        {
            _pictures.Query = "";
            _pictures.Category = plan.Target.Label;
            _pictures.Filter = 0;
            var root = IntakeTarget.Pictures(_library!, plan.Target.Kind).Folder;
            var dir = Path.GetRelativePath(root, Path.GetDirectoryName(destination)!);
            _pictures.Folder = dir == "." ? "" : dir.Replace(Path.DirectorySeparatorChar, '/');
            _pictures.Selected.Clear();
            _pictures.File = destination;
        }
        var status = result.Describe(plan.Target.Label);
        if (replacement == null && IsCompact && _browser != null)
        {
            status = $"{plan.Target.Label} {result.Placed.Count}개 가져옴 · {result.Skipped.Count}개 건너뜀 · {result.Failed.Count}개 실패";
            if (result.Placed.FirstOrDefault() is { } added)
            {
                _tabIndex = plan.Target.Kind == IntakeKind.Sound ? 2 : 1;
                if (_tabIndex == 2) SoundKey = added.Name;
                _browser.RevealPreview();
                if (_browser.HasSearch) status = "검색 해제 · " + status;
            }
            else
            {
                CloseSheet();
                SetStatus(status);
                if (result.Failed.Count > 0) _browser.OfferRetry(plan.Target.Kind, result);
                return;
            }
        }
        if (replacement != null && result.Placed.Count == 1)
        {
            if (IsCompact) _browser?.RevealPreview();
            status = "교체 완료 · 게임에서 같은 장면을 다시 재생해 확인하세요.";
        }
        CloseSheet();
        Reload(status);
        if (replacement == null && IsCompact && result.Failed.Count > 0)
            _browser?.OfferRetry(plan.Target.Kind, result);
    }

    /// <summary>덮인 한 장을 닫는다(「취소」) — 시험이 쓴다.</summary>
    internal void CloseSheet()
    {
        _replacement = null;
        _replacementUses = null;
        _intake = null;
        _intakeCharacter = null;
        _intakeOutfit = null;
        _newCharacter = null;
        _removal = null;
        _removalMatch = null;
        _removalStamp = null;
        _removalGeneration++;
        IntakeSheet = null;
        NewCharacterSheet = null;
        RemovalSheet = null;
        _sheet.Child = null;
        _sheet.IsVisible = false;
    }

    /// <summary>「새 인물…」을 연다 — 시험이 쓴다.</summary>
    internal void StartNewCharacter(IReadOnlyList<string>? files = null)
    {
        CloseSheet();
        _newCharacter = (string.Empty, "a", [.. files ?? []]);
        ShowNewCharacter();
    }

    /// <summary>「새 인물…」의 이름 · 첫 옷을 적는다 — 시험이 쓴다.</summary>
    internal void SetNewCharacter(string name, string outfit)
    {
        if (_newCharacter is { } now)
        {
            _newCharacter = (name, outfit, now.Sources);
            ShowNewCharacter();
        }
    }

    /// <summary>「새 인물…」에 표정 그림을 더한다(끌어 놓기 · 고르기) — 시험이 쓴다.</summary>
    internal void AddNewCharacterFiles(IReadOnlyList<string> files)
    {
        if (_newCharacter is { } now)
        {
            now.Sources.AddRange(files.Where(file => !now.Sources.Contains(file)));
            ShowNewCharacter();
        }
    }

    /// <summary>「만들기」 — 시험이 쓴다.</summary>
    internal void ConfirmNewCharacter()
    {
        if (_library is null || _newCharacter is not { } draft)
        {
            return;
        }

        NewCharacterPlan plan = AssetIntake.PlanCharacter(_library, draft.Name, draft.Outfit, draft.Sources);

        if (!plan.CanCreate)
        {
            return;
        }

        FlushCharacterEdit();
        (IntakeResult? pictures, CharacterWrite? file, string? problem) = AssetIntake.CreateCharacter(plan, _outside);
        CloseSheet();

        if (problem is not null)
        {
            SetStatus($"인물을 만들지 못했다 — {problem}");
            return;
        }

        _selectedCharacter = plan.Name;
        _castOpen = false;
        _tabIndex = 0;
        string where = AssetProject.Relative(_library.Project, Path.Combine(plan.Folder, AssetProject.CharacterFileName));
        string made = file?.Outcome == CharacterWriteOutcome.Written ? $"높이 맞춤 완료 ({where})" : file?.Describe(where) ?? string.Empty;
        Reload($"인물 생성 · {plan.Name} · {pictures!.Describe("표정")} · {made}");
    }

    /// <summary>그 (자리, 이름)을 빼려 한다 — 오른쪽 클릭 메뉴의 「휴지통으로 보내기…」와 같다. 시험이 쓴다.</summary>
    internal void RemoveItem(string zone, string key) => StartRemoval(_removables[(zone, key)]);

    /// <summary>「휴지통으로」(「그래도 휴지통으로」) — 시험이 쓴다. 대본에게 묻는 중이면 누를 수 없다.</summary>
    internal void ConfirmRemoval()
    {
        if (_library is null || _removal is not { } target || !CanRemove)
        {
            return;
        }

        FlushCharacterEdit();
        if (_removalStamp != _stamp || !CurrentSnapshot() || (!File.Exists(target.Path) && !Directory.Exists(target.Path)))
        {
            CloseSheet();
            Reload("파일이나 대본이 변경되어 휴지통으로 보내지 않았습니다. 대상과 사용처를 다시 확인하세요.");
            return;
        }
        string where = AssetProject.Relative(_library.Project, target.Path);
        string? why = AssetRemoval.Remove(target, _outside);
        CloseSheet();

        if (why is not null)
        {
            SetStatus($"휴지통으로 보내지 못해 그대로 두었다 — {where}: {why}");
            return;
        }

        Reload($"휴지통으로 보냈다 — {where}");
    }

    // ── 끌어 놓는 자리 ──────────────────────────────────────────────────────────

    // 그 칸을 끌어 놓는 자리로 — 파일을 끌고 오면 테두리가 밝아지고, 놓으면 받는 일을 한다.
    // outlined면 끌어 오지 않을 때도 흐린 테두리를 둔다(「새 옷」처럼 빈 자리).
    private Border DropZone(string? name, Control content, Action<IReadOnlyList<string>> take, bool outlined = false)
    {
        IBrush rest = outlined ? LineBrush : Brushes.Transparent;
        Border zone = new()
        {
            Child = content,
            BorderThickness = new Thickness(2),
            BorderBrush = rest,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6),
        };

        DragDrop.SetAllowDrop(zone, true);

        void Light(bool on)
        {
            zone.BorderBrush = on ? DropBrush : rest;
            zone.Background = on ? DropFill : null;
        }

        zone.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            bool files = e.DataTransfer.TryGetFiles() is { Length: > 0 };
            e.DragEffects = files ? DragDropEffects.Copy : DragDropEffects.None;
            Light(files);
            e.Handled = true;
        });
        zone.AddHandler(DragDrop.DragLeaveEvent, (_, _) => Light(false));
        zone.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            Light(false);

            if (e.DataTransfer.TryGetFiles() is { } items)
            {
                List<string> files = [.. items.Select(item => item.TryGetLocalPath()).OfType<string>()];

                if (files.Count > 0)
                {
                    take(files);
                }
            }

            e.Handled = true;
        });

        if (name != null) _dropZones[name] = take;
        return zone;
    }

    // 「넣기…」 — 파일 고르기 창. 고른 것은 끌어 놓은 것과 같다.
    private Button PickButton(string title, bool sounds, Action<IReadOnlyList<string>> take)
    {
        Button button = ActionButton("가져오기…");
        button.Background = Active;
        button.Click += async (_, _) => take(await PickFilesAsync(title, sounds));
        ToolTip.SetTip(button, $"{(sounds ? "WAV" : "PNG")} 파일을 선택하거나 끌어 놓으세요. 저장 위치와 이름을 먼저 확인합니다.");
        return button;
    }

    private async Task<IReadOnlyList<string>> PickFilesAsync(string title, bool sounds, bool multiple = true)
    {
        if (_owner is not { } owner) return [];
        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = multiple,
            FileTypeFilter = [sounds ? new FilePickerFileType("WAV") { Patterns = ["*.wav"] } : new FilePickerFileType("PNG") { Patterns = ["*.png"] }],
        };
        if (IntakePicker != null) return await IntakePicker(options);
        IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(options);
        if (_owner != owner) return [];
        return [.. files.Select(file => file.TryGetLocalPath()).OfType<string>()];
    }

    // 빼는 것 하나를 그 칸에 단다 — 오른쪽 클릭 메뉴(「탐색기에서 보기」 · 「휴지통으로 보내기…」).
    private void Removable(Control tile, string zone, string key, RemovalTarget target)
    {
        _removables[(zone, key)] = target;

        MenuItem reveal = new() { Header = "탐색기에서 보기" };
        reveal.Click += (_, _) => Reveal(new FolderSpot(target.Path, Select: true));
        MenuItem trash = new() { Header = "휴지통으로 보내기…" };
        trash.Click += (_, _) => StartRemoval(target);
        tile.ContextMenu = new ContextMenu { Items = { reveal, trash } };
    }

    // 머리의 「… 빼기…」 단추(옷 · 인물).
    private Button RemoveButton(string text, string zone, string key, RemovalTarget target)
    {
        _removables[(zone, key)] = target;
        Button button = ActionButton(text);
        button.Click += (_, _) => StartRemoval(target);
        ToolTip.SetTip(button, "대본 사용처를 확인한 뒤 휴지통으로 이동합니다.");
        return button;
    }

    // ── 넣기 ────────────────────────────────────────────────────────────────

    // 넣기 전의 확인을 연다 — 언제나(소유자 12-11 — E1).
    private void OpenIntake(IntakeTarget target, IReadOnlyList<string> files, Character? newOutfitOf = null)
    {
        if (files.Count == 0 || _disposed || _library?.Project != target.Project) return;

        CloseSheet();
        _intake = AssetIntake.Plan(target, files);
        _intakeCharacter = newOutfitOf;
        _intakeOutfit = newOutfitOf is null ? null : target.Folder[(target.Folder.TrimEnd(Path.DirectorySeparatorChar).LastIndexOf(Path.DirectorySeparatorChar) + 1)..];
        ShowIntake();
    }

    private void ShowIntake()
    {
        if (_intake is not { } plan || _library is null)
        {
            return;
        }

        if (IsCompact && plan.Target.Kind != IntakeKind.Expression)
        {
            ShowCompactIntake(plan);
            return;
        }

        List<IntakeRowView> rows = [.. plan.Items.Select(item => new IntakeRowView(item.SourceName, item.Name, item.State, item.Why, item.Note, item.Replace))];
        IntakeSheet = new IntakeSheetView(plan.Title, plan.Notice, _intakeOutfit, rows, plan.PlaceCount);

        StackPanel body = new() { Spacing = 8 };
        body.Children.Add(SheetTitle(plan.Title));
        body.Children.Add(Hint("원본은 유지됩니다. 이름 중복 시 교체를 선택하면 기존 파일은 휴지통으로 이동합니다."));

        if (plan.Notice is { } notice)
        {
            body.Children.Add(new TextBlock { Text = notice, FontSize = 12, Foreground = LookBrush, TextWrapping = TextWrapping.Wrap });
        }

        if (_intakeOutfit is not null)
        {
            TextBox outfit = new() { Text = _intakeOutfit, Width = 120, FontSize = 13 };
            Commit(outfit, SetIntakeOutfit);
            body.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { new TextBlock { Text = "새 의상 이름", FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, outfit, Hint("폴더 이름은 소문자로 저장됩니다.") },
            });
        }

        body.Children.Add(IntakeRows(plan, editable: true));

        if (plan.PlaceCount == 0)
        {
            body.Children.Add(new TextBlock { Text = "가져올 파일이 없습니다. 이름을 수정하거나 중복 파일의 교체 여부를 선택하세요.", FontSize = 12, Foreground = LookBrush });
        }

        Button cancel = new() { Content = "취소" };
        cancel.Click += (_, _) => CloseSheet();
        Button place = new() { Content = $"가져오기 ({plan.PlaceCount})", IsEnabled = plan.PlaceCount > 0, Classes = { "accent" } };
        place.Click += (_, _) => ConfirmIntake();
        body.Children.Add(Footer(cancel, place));

        ShowSheet(body);
    }

    // 줄들 — 원본 → 갈 자리(이름 칸) · 갈래.
    private Control IntakeRows(IntakePlan plan, bool editable)
    {
        Grid grid = new() { ColumnDefinitions = new ColumnDefinitions("200,24,*,190") };
        string folder = AssetProject.Relative(Path.Combine(_library!.Project, AssetProject.AssetsFolder), plan.Target.Folder);

        for (int i = 0; i < plan.Items.Count; i++)
        {
            int index = i;
            IntakeItem item = plan.Items[i];
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            TextBlock source = new() { Text = item.SourceName, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4) };
            TextBlock arrow = new() { Text = "→", FontSize = 12, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };

            StackPanel place = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
            place.Children.Add(new TextBlock { Text = folder + "/", FontSize = 12, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center });

            if (editable)
            {
                TextBox name = new() { Text = item.Name, FontSize = 12, MinWidth = 140, Padding = new Thickness(4, 1) };
                Commit(name, text => SetIntakeName(index, text));
                place.Children.Add(name);
            }
            else
            {
                place.Children.Add(new TextBlock { Text = item.Name, FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            }

            place.Children.Add(new TextBlock { Text = plan.Target.Extension, FontSize = 12, Opacity = 0.7, VerticalAlignment = VerticalAlignment.Center });

            StackPanel state = new() { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 4, 0, 4) };

            switch (item.State)
            {
                case IntakeState.Add:
                    state.Children.Add(new TextBlock { Text = "추가", FontSize = 12, Foreground = OkBrush });
                    break;

                case IntakeState.Exists:
                    state.Children.Add(new TextBlock { Text = item.Why, FontSize = 12, Foreground = LookBrush });

                    if (editable)
                    {
                        ComboBox choice = new() { ItemsSource = new[] { "건너뛰기", "교체" }, SelectedIndex = item.Replace ? 1 : 0, FontSize = 11 };
                        choice.SelectionChanged += (_, _) => SetIntakeReplace(index, choice.SelectedIndex == 1);
                        state.Children.Add(choice);
                    }

                    break;

                default:
                    state.Children.Add(new TextBlock { Text = $"가져오기 불가 · {item.Why}", FontSize = 12, Foreground = WrongBrush, TextWrapping = TextWrapping.Wrap });
                    break;
            }

            if (item.Replace && item.Existing is { } old && _library != null)
            {
                state.Children.Add(OriginInfo(old, replacing: true));
                state.Children.Add(new TextBlock { Text = "교체 파일의 이용 조건과 공유 사용처를 확인하세요.",
                    FontSize = 11, TextWrapping = TextWrapping.Wrap });
            }

            if (item.Note is { } note)
            {
                state.Children.Add(new TextBlock { Text = note, FontSize = 11, Opacity = 0.65, TextWrapping = TextWrapping.Wrap });
            }

            Control[] cells = [source, arrow, place, state];

            for (int c = 0; c < cells.Length; c++)
            {
                Grid.SetRow(cells[c], i);
                Grid.SetColumn(cells[c], c);
                grid.Children.Add(cells[c]);
            }
        }

        return new ScrollViewer { MaxHeight = 360, Content = grid };
    }

    // ── 새 인물 ─────────────────────────────────────────────────────────────

    private void ShowNewCharacter()
    {
        if (_library is null || _newCharacter is not { } draft)
        {
            return;
        }

        NewCharacterPlan plan = AssetIntake.PlanCharacter(_library, draft.Name, draft.Outfit, draft.Sources);
        bool named = draft.Name.Trim().Length > 0;
        string? problem = named ? plan.Problem : "인물의 이름을 적는다";
        NewCharacterSheet = new NewCharacterView(
            draft.Name, draft.Outfit, problem,
            [.. plan.Pictures.Items.Select(item => new IntakeRowView(item.SourceName, item.Name, item.State, item.Why, item.Note, item.Replace))],
            plan.CanCreate);

        StackPanel body = new() { Spacing = 8 };
        body.Children.Add(SheetTitle("새 인물"));

        TextBox name = new() { Text = draft.Name, Width = 180, FontSize = 13, PlaceholderText = "maru" };
        Commit(name, text => SetNewCharacter(text, _newCharacter?.Outfit ?? "a"));
        TextBox outfit = new() { Text = draft.Outfit, Width = 80, FontSize = 13 };
        Commit(outfit, text => SetNewCharacter(_newCharacter?.Name ?? string.Empty, text));

        body.Children.Add(Field("이름", name, "대본에서 사용할 이름입니다. 폴더는 소문자로 생성됩니다."));
        body.Children.Add(Field("첫 의상", outfit, "의상 폴더 이름 (기본 a)"));

        Button pick = PickButton("표정 이미지", sounds: false, AddNewCharacterFiles);
        pick.Content = "고르기…";
        body.Children.Add(Field("표정 이미지", pick, draft.Sources.Count == 0 ? "PNG를 이 창에 끌어 놓으세요." : $"{draft.Sources.Count}개 선택 · PNG 추가 가능"));

        if (draft.Sources.Count > 0)
        {
            body.Children.Add(IntakeRows(plan.Pictures, editable: false));
        }

        body.Children.Add(Hint("첫 표정을 화면 높이에 맞추고 이모지는 Player 기본 위치를 사용합니다."));

        if (problem is not null)
        {
            body.Children.Add(new TextBlock { Text = problem, FontSize = 12, Foreground = LookBrush, TextWrapping = TextWrapping.Wrap });
        }

        Button cancel = new() { Content = "취소" };
        cancel.Click += (_, _) => CloseSheet();
        Button create = new() { Content = "만들기", IsEnabled = plan.CanCreate, Classes = { "accent" } };
        create.Click += (_, _) => ConfirmNewCharacter();
        body.Children.Add(Footer(cancel, create));

        ShowSheet(DropZone("새 인물", body, AddNewCharacterFiles));
    }

    // ── 빼기 ────────────────────────────────────────────────────────────────

    // 빼기 직전에 대본에게 새로 묻는다(쥐고 있던 결과가 아니라) — 뒤에서 묻고, 답이 오면 확인을 다시 짓는다.
    private void StartRemoval(RemovalTarget target)
    {
        if (_library is null)
        {
            return;
        }

        CloseSheet();
        _removal = target;
        _removalStamp = _stamp;
        int generation = ++_removalGeneration;
        string project = _library.Project;
        ShowRemoval();
        Asking = AskAsync(project, generation);
    }

    private async Task AskAsync(string project, int generation)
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

        if (generation != _removalGeneration || _removal is null)
        {
            return;
        }

        _removalMatch = match.Matched && (_removalStamp != _stamp || !CurrentSnapshot())
            ? ScriptMatch.Failed("조회 중 파일이 변경되었습니다. 새로 고침 후 다시 확인하세요.")
            : match;
        ShowRemoval();
    }

    private bool CanRemove => _removalMatch is { Matched: true, Problems.Count: 0 };

    private void ShowRemoval()
    {
        if (_library is null || _removal is not { } target)
        {
            return;
        }

        bool asking = _removalMatch is null;
        IReadOnlyList<ScriptUse> uses = asking ? [] : AssetRemoval.UsesOf(target, _removalMatch!);
        string line = asking ? "대본 검사 중…" : AssetRemoval.Describe(uses, _removalMatch!);
        if (!asking && !CanRemove)
            line = "사용처 미확인 · " + (_removalMatch!.Why ?? (_removalMatch.Problems.FirstOrDefault() is { } error ? $"{error.File} · {error.Why}" : "일부 대본을 검사하지 못했습니다."));
        string confirm = !CanRemove ? "확인 대기" : uses.Count > 0 ? "그래도 휴지통으로" : "휴지통으로";
        string place = AssetProject.Relative(_library.Project, target.Path);
        RemovalSheet = new RemovalSheetView($"휴지통으로 — {target.Title}", place, line, [.. uses.Select(AssetRemoval.Where)], confirm, asking);

        StackPanel body = new() { Spacing = 8 };
        body.Children.Add(SheetTitle(RemovalSheet.Title));
        body.Children.Add(new TextBlock { Text = place + (Directory.Exists(target.Path) ? "/ — 폴더째" : string.Empty), FontSize = 12, Opacity = 0.75 });
        body.Children.Add(new TextBlock
        {
            Text = line,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = uses.Count > 0 ? LookBrush : null,
            TextWrapping = TextWrapping.Wrap,
        });

        if (uses.Count > 0)
        {
            StackPanel list = new() { Spacing = 2 };

            foreach (string where in RemovalSheet.Uses)
            {
                list.Children.Add(new TextBlock { Text = where, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }

            body.Children.Add(new ScrollViewer { MaxHeight = 220, Content = list });
            body.Children.Add(Hint("삭제하면 해당 대본에 누락 오류가 표시됩니다. 파일은 휴지통에서 복원할 수 있습니다."));
        }
        else if (!asking)
        {
            body.Children.Add(Hint(CanRemove ? "삭제한 파일은 휴지통에서 복원할 수 있습니다." :
                "점검에서 대본 검사 문제를 해결한 뒤 다시 시도하세요."));
        }

        Button cancel = new() { Content = "취소" };
        cancel.Click += (_, _) => CloseSheet();
        Button trash = new() { Content = confirm, IsEnabled = CanRemove };

        if (uses.Count > 0)
        {
            trash.Background = WrongBrush;
            trash.Foreground = Brushes.White;
        }
        else
        {
            trash.Classes.Add("accent");
        }

        trash.Click += (_, _) => ConfirmRemoval();
        body.Children.Add(Footer(cancel, trash));

        ShowSheet(body);
    }

    // ── 덮는 한 장의 모양 ───────────────────────────────────────────────────

    private void ShowSheet(Control content)
    {
        _sheet.Child = new Border
        {
            Background = SheetBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(18, 14),
            MaxWidth = 860,
            Margin = new Thickness(40, 30),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = content,
        };
        _sheet.IsVisible = true;
    }

    private static TextBlock SheetTitle(string text) => new() { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold };

    private static Control Footer(Button cancel, Button confirm)
        => new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0), Children = { cancel, confirm } };

    private static Control Field(string label, Control editor, string hint)
        => new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { new TextBlock { Text = label, Width = 80, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, editor, Hint(hint) },
        };

    // 글 칸 — Enter를 치거나 떠날 때 알린다. 같은 글이면 알리지 않는다(칸을 다시 지으면 포커스가 떠나서다).
    private static void Commit(TextBox box, Action<string> commit)
    {
        string last = box.Text ?? string.Empty;

        void Send()
        {
            string now = box.Text ?? string.Empty;

            if (now != last)
            {
                last = now;
                commit(now);
            }
        }

        box.LostFocus += (_, _) => Send();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Send();
                e.Handled = true;
            }
        };
    }
}
