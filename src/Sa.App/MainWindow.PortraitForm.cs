using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private void OpenPortraitForm(Character? actor, string outfit, IReadOnlyList<string> files, bool newOutfit)
    {
        if (_disposed || _library == null || _sheet.IsVisible) return;
        if (FlushCharacterEdit() is not (null or CharacterWriteOutcome.Written or CharacterWriteOutcome.Same)) return;
        if (actor != null)
        {
            actor = _library.Characters.FirstOrDefault(c => c.Folder == actor.Folder);
            if (actor == null) return;
        }
        bool compact = IsCompact;
        if (compact) ModeRequested?.Invoke(false);
        if (IsCompact) return;
        CloseSheet();
        _portraitForm = new PortraitForm(this, _library, actor, outfit, newOutfit, compact);
        _portraitForm.Show(files);
    }

    private sealed class PortraitForm
    {
        private sealed class Row(string source)
        {
            public readonly string Source = source;
            public readonly CheckBox Include = new() { IsChecked = true };
            public readonly TextBox Code = new() { PlaceholderText = "번호", MaxLength = 6 };
            public readonly TextBox Label = new() { PlaceholderText = "이름 없음" };
            public readonly CheckBox Replace = new() { Content = "기존 그림 교체", IsVisible = false };
            public readonly TextBlock Status = Hint("");
            public readonly ContentControl Reference = new(), Warning = new();
            public string? PreviousCode;
            public bool Pending, Suggested;
            public string? ReplacementHash;
        }

        private readonly AssetsView _view;
        private readonly AssetLibrary _library;
        private readonly Character? _actor;
        private readonly bool _newOutfit, _compact;
        private readonly TextBox _key = new() { Name = "ActorKey", PlaceholderText = "인물 키 (예: maru)" };
        private readonly TextBox _outfit = new() { Name = "OutfitKey" };
        private readonly TextBlock _summary = Hint("");
        private readonly StackPanel _list = new() { Spacing = 6 };
        private readonly List<Row> _rows = [];
        private readonly Button _save;
        private readonly Dictionary<string, Expression> _references;
        private readonly HashSet<string> _known;
        private IntakePlan _inputs;
        private IntakePlan? _plan;
        private NewCharacterPlan? _creation;
        private bool _updating, _saving, _valid;
        private Row? _active;
        private bool Current => _view._portraitForm == this && !_view._disposed && _view._library?.Project == _library.Project;

        public PortraitForm(AssetsView view, AssetLibrary library, Character? actor, string outfit, bool newOutfit, bool compact)
        {
            _view = view;
            _library = library;
            _actor = actor;
            _compact = compact;
            _newOutfit = newOutfit;
            _key.Text = actor?.Key ?? "";
            _key.IsReadOnly = actor != null;
            _outfit.Text = outfit;
            _outfit.IsReadOnly = !newOutfit;
            _save = ActionButton("", Save);
            _save.Name = "SaveFaces";
            _save.Classes.Add("accent");
            _references = actor?.Outfits.OrderByDescending(o => o.Key == view.Stand?.Outfit)
                .SelectMany(o => o.Expressions).DistinctBy(e => e.Code).ToDictionary(e => e.Code) ?? [];
            _known = [.. _references.Keys, .. actor?.File.Values.ExpressionNames.Keys ?? []];
            _inputs = AssetIntake.Plan(Target("draft", "a"), []);
        }

        private IntakeTarget Target(string key, string outfit)
        {
            if (_actor != null) return IntakeTarget.Outfit(_actor, outfit);
            return IntakeTarget.New(Path.Combine(_library.Project, AssetProject.AssetsFolder, AssetProject.PortraitsFolder, key), key, outfit);
        }

        private string CommonName(string code) => _actor?.File.Values.ExpressionNames.GetValueOrDefault(code) ?? "";
        public void SetOutfit(string key) => _outfit.Text = key;
        public void SetCharacter(string key, string outfit) { _key.Text = key; SetOutfit(outfit); }
        public void SetNumber(int index, string code) => _rows[index].Code.Text = code;
        public void SetReplace(int index, bool replace) => _rows[index].Replace.IsChecked = replace;

        public void Show(IReadOnlyList<string> files)
        {
            string title = _actor == null ? "새 인물" : _newOutfit ? "새 의상" : "표정 추가";
            var pick = ActionButton("PNG 여러 장 선택…", async () =>
            {
                var selected = await _view.PickFilesAsync("표정 PNG 여러 장 선택", false);
                if (Current) Add(selected);
            });
            pick.Name = "PickFaces";
            var zone = _view.DropZone(_actor == null ? "새 인물" : null,
                Columns("Auto,*", pick, Hint("여기에 PNG를 놓거나 선택하세요. 체크를 풀면 제외됩니다.")), Add, outlined: true);
            zone.Name = "FaceDropZone";
            var head = new StackPanel { Spacing = 7, Margin = new Thickness(0, 0, 0, 8), Children =
            {
                SheetTitle(title),
                Columns("Auto,*,Auto,110", Caption("인물 키"), _key, Caption("의상"), _outfit),
                zone,
                Hint("표정 번호는 저장 경로를 정합니다. 이름은 같은 번호의 모든 의상에 적용됩니다.")
            }};
            if (_actor?.File.Problem != null) head.Children.Add(Hint("설정을 읽을 수 없어 그림만 등록합니다. 표정 이름은 변경할 수 없습니다."));
            _key.TextChanging += (_, _) => Update();
            _outfit.TextChanging += (_, _) => Update();
            var cancel = ActionButton("취소", Cancel);
            cancel.Name = "CancelFaces";
            var footer = Columns("*,Auto", _summary, Footer(cancel, _save));
            footer.Margin = new Thickness(0, 9, 0, 0);
            Control center = Scroll(_list);
            if (_known.Count > 0)
            {
                var choices = new StackPanel { Spacing = 4 };
                foreach (var code in _known.Order())
                {
                    var button = ActionButton("", () =>
                    {
                        if (_active == null || _active.Include.IsChecked != true) return;
                        _active.Suggested = false;
                        _active.Code.Text = code;
                        Update();
                        _active.Code.Focus();
                    });
                    button.Name = "Match" + code;
                    button.HorizontalAlignment = button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    var label = Caption($"{code}  {CommonName(code)}", 12);
                    if (_references.TryGetValue(code, out var face))
                    {
                        button.Content = Columns("42,*", FaceImage(face, 42, 46, true), label);
                        ToolTip.SetTip(button, AssetProject.Relative(_library.Project, face.File));
                    }
                    else button.Content = label;
                    choices.Children.Add(button);
                }
                center = Columns("*,190", center, Below(new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 6),
                    Children = { Caption("공통 표정", 14), Hint("왼쪽 번호 칸을 누른 뒤 그림을 고르세요. 없는 번호는 비워 둡니다.") } }, Scroll(choices)));
            }
            DockPanel.SetDock(head, Dock.Top);
            DockPanel.SetDock(footer, Dock.Bottom);
            var panel = new DockPanel { Children = { head, footer, center } };
            panel.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; Cancel(); }
            };
            _view._sheet.Child = new Border
            {
                Background = SheetBrush, Margin = new Thickness(12), Padding = new Thickness(16),
                CornerRadius = new CornerRadius(8), MaxWidth = 930, MaxHeight = 690, Child = panel
            };
            _view._sheet.IsVisible = true;
            Add(files);
            if (_actor == null) _key.Focus();
            else pick.Focus();
        }

        private void Cancel()
        {
            if (!Current) return;
            _view.CloseSheet();
            if (!_compact) return;
            _view.ModeRequested?.Invoke(true);
            _view._browser?.ReturnToCharacters();
        }

        private void Add(IReadOnlyList<string> files)
        {
            if (!Current) return;
            var paths = files.Except(_rows.Select(r => r.Source), StringComparer.OrdinalIgnoreCase).ToArray();
            var taken = _known.Concat(_rows.Select(r => r.Code.Text))
                .Concat(paths.Select(p => AssetLibrary.NormalizeExpressionCode(Path.GetFileNameWithoutExtension(p)))).ToHashSet();
            int start = _rows.Count;
            foreach (var file in paths)
            {
                var stem = Path.GetFileNameWithoutExtension(file);
                var code = AssetLibrary.NormalizeExpressionCode(stem);
                bool suggested = code.Length == 0 && !stem.All(char.IsDigit);
                if (suggested)
                {
                    code = Enumerable.Range(1, 99).Select(i => i.ToString("00")).FirstOrDefault(n => !taken.Contains(n)) ?? "";
                    taken.Add(code);
                }
                else if (code.Length == 0) code = stem;
                var row = new Row(file) { Suggested = suggested };
                row.Code.Text = code;
                row.Label.Text = _actor?.File.Problem != null ? "" : _known.Contains(code) ? CommonName(code) : suggested ? stem : "";
                _rows.Add(row);
            }
            _inputs = _inputs.MapFaces(_inputs.Target, _rows.Select(r => (r.Source, r.Code.Text ?? "", false)).ToArray());
            for (int i = start; i < _rows.Count; i++) AddRow(i);
            _active ??= _rows.FirstOrDefault();
            Update();
        }

        private void AddRow(int index)
        {
            var r = _rows[index];
            r.Include.Name = $"Include{index}";
            r.Code.Name = $"FaceCode{index}";
            r.Label.Name = $"FaceName{index}";
            r.Replace.Name = $"Replace{index}";
            var file = Caption(Path.GetFileName(r.Source), 13);
            ToolTip.SetTip(file, r.Source);
            var fields = new StackPanel { Spacing = 3, Children =
            {
                file, Columns("Auto,62,Auto,*", Caption("번호", 12), r.Code, Caption("이름", 12), r.Label),
                r.Status, r.Replace, r.Warning
            }};
            var item = _inputs.Items[index];
            Control thumb = Hint("PNG 오류");
            if (item.Width > 0 && item.SourceHash != null)
            {
                r.Pending = true;
                thumb = Thumbnails.Create(r.Source, 76, 88, 260, ok =>
                {
                    if (!Current) return;
                    r.Pending = false;
                    if (!ok) _inputs = _inputs.WithInputProblem(index, "PNG를 읽을 수 없습니다.");
                    Update();
                }, item.SourceHash.ToLowerInvariant());
            }
            r.Include.IsCheckedChanged += (_, _) => Update();
            r.Replace.IsCheckedChanged += (_, _) =>
            {
                r.ReplacementHash = null;
                Update();
            };
            r.Code.GotFocus += (_, _) => _active = r;
            r.Code.TextChanging += (_, _) =>
            {
                r.Suggested = false;
                r.Replace.IsChecked = false;
                string code = AssetLibrary.NormalizeExpressionCode(r.Code.Text ?? "");
                if (_known.Contains(code)) r.Label.Text = CommonName(code);
                else if (r.PreviousCode != null && _known.Contains(r.PreviousCode)) r.Label.Text = "";
                Update();
            };
            var card = new Border
            {
                Background = SilverStyle.Shell, Padding = new Thickness(8), CornerRadius = new CornerRadius(5),
                Child = Columns("28,76,*,74", r.Include, thumb, fields, r.Reference)
            };
            card.PointerPressed += (_, _) => _active = r;
            _list.Children.Add(card);
        }

        private void Update()
        {
            if (!Current || _updating) return;
            _updating = true;
            try
            {
                string key = (_key.Text ?? "").Trim().Normalize().ToLowerInvariant();
                string outfit = (_outfit.Text ?? "").Trim().Normalize().ToLowerInvariant();
                var problem = key == "" ? "인물의 이름을 적는다" : AssetIntake.FolderNameProblem(key, "인물의 이름") ??
                    AssetIntake.FolderNameProblem(outfit, "옷의 이름");
                var target = problem == null ? Target(key, outfit) : _inputs.Target;
                var selected = _rows.Where(r => r.Include.IsChecked == true).ToArray();
                var plan = _plan = _inputs.MapFaces(target, selected.Select(r =>
                    (r.Source, r.Code.Text ?? "", r.Replace.IsChecked == true)).ToArray());
                if (_actor == null)
                {
                    _creation = problem == null ? AssetIntake.PlanCharacter(_library, key, outfit, plan) : null;
                    problem ??= _creation?.Problem;
                }
                else if (_newOutfit && (_actor.Outfits.Any(o => o.Key == outfit) || Directory.Exists(target.Folder)))
                    problem ??= "이미 있는 의상입니다. 다른 이름을 입력하세요.";

                int i = 0;
                foreach (var row in _rows)
                {
                    bool include = row.Include.IsChecked == true;
                    row.Code.IsEnabled = include;
                    row.Label.IsEnabled = include && _actor?.File.Problem == null;
                    if (!include)
                    {
                        row.Replace.IsVisible = row.Warning.IsVisible = false;
                        row.Status.Text = "제외";
                        continue;
                    }
                    var item = plan.Items[i++];
                    string code = item.Name;
                    if (row.PreviousCode != code)
                    {
                        row.PreviousCode = code;
                        row.Reference.Content = _references.TryGetValue(code, out var face)
                            ? new StackPanel { Children = { FaceImage(face, 64, 60, true), Caption($"{code} {CommonName(code)}", 11) } } : null;
                    }
                    row.Replace.IsVisible = item.State == IntakeState.Exists;
                    if (item.Replace)
                    {
                        row.ReplacementHash ??= item.PreviousHash;
                        if (item.PreviousHash == null || item.PreviousHash != row.ReplacementHash)
                            problem ??= "교체 대상이 바뀌었습니다. 교체를 해제하고 다시 확인하세요.";
                    }
                    if (row.Warning.IsVisible != item.Replace || row.Warning.Content == null)
                        row.Warning.Content = item.Replace ? _view.OriginInfo(item.Existing!, replacing: true) : null;
                    row.Warning.IsVisible = item.Replace;
                    bool uncertain = row.Suggested && _newOutfit && _actor != null;
                    bool blocked = item.State == IntakeState.Blocked;
                    row.Status.Foreground = blocked ? WrongBrush : item.State == IntakeState.Exists || row.Suggested ? LookBrush : OkBrush;
                    row.Status.Text = blocked ? item.Why : item.Replace ? "교체 · 기존 그림은 휴지통으로 이동하며 사용처가 함께 바뀝니다."
                        : item.State == IntakeState.Exists ? "같은 번호가 있어 건너뜁니다."
                        : uncertain ? "새 번호 제안 · 공통 표정을 고르거나 번호를 직접 입력하세요."
                        : $"{(row.Suggested ? "번호·이름 제안" : "등록")} · {outfit}/{code}.png";
                    if (uncertain && !blocked) problem ??= "새 의상의 제안 번호를 직접 확인해 주세요.";
                }
                var rows = plan.Items.Select(item => new IntakeRowView(item.SourceName, item.Name,
                    item.State, item.Why, item.Note, item.Replace)).ToList();
                if (_actor == null) _view.NewCharacterSheet = new(key, outfit, problem, rows, problem == null && plan.PlaceCount > 0);
                else
                {
                    _view._intake = plan;
                    _view.IntakeSheet = new(plan.Title, null, _newOutfit ? outfit : null, rows, plan.PlaceCount);
                }
                bool pending = selected.Any(r => r.Pending);
                _summary.Text = problem ?? (pending ? "그림 확인 중…" :
                    $"등록 {plan.PlaceCount}개 · 건너뜀 {selected.Length - plan.PlaceCount}개 · 제외 {_rows.Count - selected.Length}개");
                _summary.Foreground = problem == null ? SilverStyle.Muted : LookBrush;
                _save.Content = _actor == null ? "만들고 배치" : "등록하고 배치";
                _valid = problem == null && plan.PlaceCount > 0;
                _save.IsEnabled = _valid && !pending;
            }
            finally { _updating = false; }
        }

        public void Save()
        {
            if (!Current || _saving || _plan == null) return;
            var plan = _plan;
            if (!_valid) return;
            _saving = true;
            var labels = _rows.ToDictionary(r => r.Source, r => r.Label.Text ?? "");
            IntakeResult? result;
            string? error = null;
            string key = _actor?.Key ?? _creation!.Name;
            string outfit = Path.GetFileName(plan.Target.Folder);
            if (_actor == null)
            {
                (result, var file, error) = AssetIntake.CreateCharacter(_creation!, _view._outside, labels);
                if (file != null && file.Outcome is not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same))
                    error = file.Describe("character.json");
            }
            else
            {
                if ((_newOutfit && Directory.Exists(plan.Target.Folder)) ||
                    CharacterFile.Read(Path.Combine(_actor.Folder, AssetProject.CharacterFileName)).Text != _actor.File.Text)
                {
                    _view.CloseSheet();
                    _view.Reload("의상 또는 설정이 변경되었습니다. 다시 확인하세요.");
                    return;
                }
                result = AssetIntake.Apply(plan, _view._outside);
                if (_actor.File.Problem == null && result.Placed.Any(item => labels[item.Source].Trim() != CommonName(item.Name)))
                {
                    var values = AssetIntake.WithPlacedNames(_actor.File.Values, result, labels);
                    if (_view.WriteCharacter(key, values) is not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same))
                        error = _view.StatusText;
                }
            }
            _view.CloseSheet();
            if (result?.Placed.FirstOrDefault() is not { } first)
            {
                _view.SetStatus(result?.Describe("표정") ?? error ?? "등록하지 못했습니다.");
                return;
            }
            _view._selectedCharacter = key;
            _view._characterQuery = "";
            _view._portraits[key] = (outfit, first.Name);
            _view._castOpen = false;
            _view._tabIndex = 0;
            _view._placementMode = true;
            _view._scope = _actor == null ? 0 : 1;
            string status = result.Describe("표정");
            if (error != null) status = $"설정 저장 실패 · 그림 {result.Placed.Count}개 저장 · {error}";
            else if (_actor == null) status = $"인물 생성 · {key} · {status} · 높이 맞춤 완료";
            _view.Reload(status);
        }
    }
}
