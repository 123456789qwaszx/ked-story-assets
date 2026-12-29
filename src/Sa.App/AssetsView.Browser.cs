using Avalonia.Controls.Primitives;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.App.Silver;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private sealed class AssetBrowser
    {
        private enum Section { Background, Picture, Character, Sound }
        private sealed record Entry(Section Section, string Folder, string File, string Label, string Info, AssetTarget Target);
        private sealed record Row(string Path, int Depth, Entry? Item);
        private sealed class Place
        {
            public string Query = "";
            public string? File;
            public Vector Offset;
            public readonly HashSet<string> Closed = [];
        }

        private readonly AssetsView _view;
        private readonly Place[] _places = [new(), new(), new(), new()];
        private readonly Button[] _buttons = new Button[4];
        private readonly TextBox _search = new() { Name = "CompactSearch", PlaceholderText = "이름 검색" };
        private readonly ContentControl _listHost = new();
        private ListBox _list;
        private readonly TextBlock _count = Caption("", 12);
        private readonly ContentControl _preview = new() { Name = "CompactPreview" };
        private readonly Button _fold, _replace;
        private readonly Border _addZone;
        private readonly TextBlock _addHint = Hint("");
        public bool HasSearch => Here.Query.Length != 0;
        private readonly Button _uses;
        private readonly Button _retry;
        private Action? _retryFailed;
        private bool _showUses;
        private readonly TextBlock _message = Caption("", 12);
        private Button? _play;
        private TextBlock? _soundInfo;
        private List<Entry> _entries = [];
        private Section _section;
        private Place Here => _places[(int)_section];
        private bool _changing, _collapsed;
        private int _revision;
        public Control Root { get; }

        public AssetBrowser(AssetsView view)
        {
            _view = view;
            _list = CreateList();
            _listHost.Content = _list;
            var tabs = new UniformGrid { Columns = 4, Rows = 1 };
            string[] labels = ["배경", "그림", "인물", "오디오"];
            string[] icons = ["Background", "Folder", "Character", "Music"];
            foreach (var section in Enum.GetValues<Section>())
            {
                int index = (int)section;
                var button = _buttons[index] = ActionButton(labels[index], () => Switch(section));
                button.Name = $"CompactSection{index}";
                AutomationProperties.SetName(button, labels[index]);
                button.Content = new StackPanel { Spacing = 2, Children =
                    { SilverUi.Icon(icons[index], 17), Caption(labels[index], 12) } };
                button.Padding = new Thickness(2, 6);
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                tabs.Children.Add(button);
            }
            var reload = ActionButton("새로 고침", () => view.Reload());
            reload.Name = "Reload";
            var title = Caption("Story Assets", 15);
            var find = ActionButton("전체", view.ShowFinder);
            ToolTip.SetTip(find, "통합 검색 (Ctrl+K)");
            var add = ActionButton("추가…", async () =>
            {
                var section = _section;
                var library = view._library;
                bool sound = section == Section.Sound;
                var files = await view.PickFilesAsync(sound ? "WAV 여러 개 추가" : "PNG 여러 개 추가", sound);
                if (_section == section && library == view._library) Add(files);
            });
            add.Name = "CompactAdd";
            add.Classes.Add("accent");
            _addZone = DropZone(add, Add);
            _addZone.Name = "CompactAddZone";
            _addZone.Padding = default;
            ToolTip.SetTip(_addZone, "여러 파일을 여기에 놓아 추가합니다. 기존 자료와 장면은 유지됩니다.");
            var head = new StackPanel { Spacing = 7, Children =
                { Columns("*,Auto", title, reload), tabs, Columns("*,Auto,Auto", _search, find, _addZone), _addHint } };
            _search.TextChanging += (_, _) =>
            {
                if (_changing) return;
                Here.Query = _search.Text ?? "";
                Here.Offset = default;
                Refresh();
            };
            _search.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { _search.Text = ""; e.Handled = true; }
                if (e.Key is Key.Enter or Key.Down && _list.Items.OfType<Row>().FirstOrDefault(r => r.Item != null) is { } first)
                {
                    _list.SelectedItem = first;
                    _list.ScrollIntoView(first);
                    _list.Focus();
                    e.Handled = true;
                }
            };
            _replace = view.ReplaceButton("교체…", "CompactReplace");
            ToolTip.SetTip(_preview, "파일 하나를 놓으면 선택한 자료를 교체합니다. 같은 키를 쓰는 장면이 함께 바뀝니다.");
            view.ReplacementDrop(_preview);
            _uses = ActionButton("사용처", () =>
            {
                _showUses = !_showUses;
                Preview((_list.SelectedItem as Row)?.Item);
            });
            _uses.Name = "CompactUses";
            _fold = ActionButton("접기");
            _fold.Name = "CompactFold";
            _fold.Click += (_, _) =>
            {
                _showUses = false;
                _collapsed = !_collapsed;
                _fold.Content = _collapsed ? "미리보기" : "접기";
                _preview.IsVisible = !_collapsed;
                Preview((_list.SelectedItem as Row)?.Item);
            };
            _retry = ActionButton("실패 항목", () => _retryFailed?.Invoke());
            _retry.Name = "RetryAdd";
            _retry.IsVisible = false;
            _message.Name = "CompactMessage";
            _message.TextWrapping = TextWrapping.Wrap;
            _message.MaxLines = 2;
            _message.IsVisible = false;
            var bottom = new StackPanel { Children = { Columns("*,Auto,Auto,Auto", _count, _replace, _uses, _fold), _preview, Columns("*,Auto", _message, _retry) } };
            DockPanel.SetDock(head, Dock.Top);
            DockPanel.SetDock(bottom, Dock.Bottom);
            var layout = new DockPanel { Margin = new Thickness(8), LastChildFill = true, Children = { head, bottom, _listHost } };
            Root = layout;
            Root.SizeChanged += (_, e) =>
            {
                // In the wide Studio pane keep the list and the selected asset side by side.
                bool side = view.LocateLine != null && e.NewSize.Width >= 550 && e.NewSize.Height < 510;
                DockPanel.SetDock(bottom, side ? Dock.Right : Dock.Bottom);
                bottom.Width = side ? Math.Max(275, e.NewSize.Width * .47) : double.NaN;
                bottom.Margin = side ? new Thickness(8, 0, 0, 0) : default;
                head.Children[0].IsVisible = !side;
                _addHint.IsVisible = _addZone.IsVisible && e.NewSize.Height >= 510;
                if (_preview.Content is StackPanel pane && pane.Children.FirstOrDefault() is Image)
                    pane.Children[0].MaxHeight = e.NewSize.Height < 510 ? 56 : 108;
            };
        }

        private ListBox CreateList()
        {
            var list = new ListBox { Name = "CompactList", AutoScrollToSelectedItem = false,
                Background = SilverStyle.Panel, Padding = default };
            list.ItemTemplate = new FuncDataTemplate<Row>((row, _) => row == null ? null : MakeRow(row));
            list.KeyDown += (_, e) =>
            {
                if (list.SelectedItem is Row { Item: null } folder && e.Key == Key.Enter &&
                    string.IsNullOrWhiteSpace(Here.Query))
                {
                    ToggleFolder(folder);
                    e.Handled = true;
                }
            };
            list.SelectionChanged += (_, _) =>
            {
                if (_changing || list != _list) return;
                if (list.SelectedItem is not Row { Item: { } entry })
                {
                    Preview(null);
                    return;
                }
                Here.File = entry.File;
                Preview(entry);
            };
            list.Margin = new Thickness(0, 7, 0, 5);
            list.SizeChanged += (_, e) =>
            {
                // 출처와 처리 결과가 표시되어도 선택한 행을 보이게 한다.
                if (_message.IsVisible && e.NewSize.Height < e.PreviousSize.Height && list.SelectedItem is Row { Item: not null } row)
                    list.ContainerFromItem(row)?.BringIntoView();
            };
            return list;
        }

        public void Enter(AssetLibrary library, string? select)
        {
            RememberOffset();
            _entries = Entries(library).ToList();
            if (select == null || !SelectFile(select)) Restore(reveal: false);
        }

        public bool SelectFile(string file)
        {
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var entry = _entries.FirstOrDefault(e => string.Equals(e.File, file, comparison));
            if (entry == null || !File.Exists(entry.File)) return false;
            ChangeSection(entry.Section);
            RevealPreview();
            Here.File = entry.File;
            Here.Query = "";
            Here.Closed.RemoveWhere(key => entry.Folder == key || entry.Folder.StartsWith(key + "/", StringComparison.Ordinal));
            Here.Offset = default;
            Restore(reveal: true);
            return true;
        }

        private void Add(IReadOnlyList<string> files)
        {
            if (_view._browser != this || _view._disposed || _view._sheet.IsVisible ||
                _section == Section.Character || _view._library is not { } library) return;
            var target = _section switch
            {
                Section.Sound => IntakeTarget.Sounds(library),
                Section.Background => IntakeTarget.Pictures(library, IntakeKind.Background),
                _ => IntakeTarget.Pictures(library, SelectedTarget?.Use switch
                {
                    UseKind.CutInPanel => IntakeKind.CutInPanel,
                    UseKind.Popup => IntakeKind.Popup,
                    _ when SelectedTarget != null => IntakeKind.Emoji,
                    _ => IntakeKind.Popup
                })
            };
            if (files.Count > 0) _view.ShowIntake(AssetIntake.Plan(target, files));
        }

        public void HighlightReplacement(bool? valid)
        {
            _replace.Content = valid switch { true => "교체할 파일", false => "한 개만", null => "교체…" };
            if (valid == null)
            {
                _replace.ClearValue(BackgroundProperty);
                _replace.ClearValue(ForegroundProperty);
            }
            else
            {
                _replace.Background = LookBrush;
                _replace.Foreground = Brushes.White;
            }
        }

        public AssetTarget? SelectedTarget => (_list.SelectedItem as Row)?.Item?.Target;

        public void RevealPreview()
        {
            _showUses = _collapsed = false;
            _preview.IsVisible = true;
            _fold.Content = "접기";
        }

        private void RememberOffset()
        {
            if (_list.FindDescendantOfType<ScrollViewer>() is { } scroll) Here.Offset = scroll.Offset;
        }

        private void Switch(Section section)
        {
            if (_section == section) return;
            ChangeSection(section);
            Restore(reveal: false);
        }

        private void ChangeSection(Section section)
        {
            if (_section == section) return;
            RememberOffset();
            // 크기 변경 후 다른 분류의 가상화된 행이 재사용되지 않게 한다.
            _showUses = false;
            _section = section;
            _list = CreateList();
            _listHost.Content = _list;
        }

        private void Restore(bool reveal)
        {
            _addZone.IsVisible = _section != Section.Character;
            _addHint.IsVisible = _addZone.IsVisible && Root.Bounds.Height >= 510;
            _addHint.Text = (_section == Section.Sound ? "WAV" : "PNG") + " 여러 개를 ‘추가…’ 버튼에 놓아 새로 추가하세요.";
            for (int i = 0; i < _buttons.Length; i++) SilverStyle.Select(_buttons[i], i == (int)_section);
            _changing = true;
            _search.Text = Here.Query;
            _changing = false;
            if (!_entries.Any(x => x.File == Here.File && x.Section == _section))
                Here.File = _entries.FirstOrDefault(x => x.Section == _section)?.File;
            Refresh(reveal);
        }

        private static string FolderOf(string path)
        {
            int i = path.LastIndexOf('/');
            return i < 0 ? "" : path[..i];
        }

        private static IEnumerable<Entry> Entries(AssetLibrary library)
        {
            foreach (var (category, pictures, kind) in new[] { ("배경", library.Backgrounds, (UseKind?)UseKind.Background),
                         ("컷인 판", library.CutInPanels, UseKind.CutInPanel), ("팝업", library.Popups, UseKind.Popup),
                         ("이모지", library.Emojis, null) })
            foreach (var picture in pictures)
                yield return new(category == "배경" ? Section.Background : Section.Picture,
                    category + FolderOf("/" + picture.Key), picture.File, Path.GetFileName(picture.File),
                    $"{picture.Width} × {picture.Height}", AssetReferences.ForPicture(library, kind, picture));
            foreach (var character in library.Characters)
            foreach (var outfit in character.Outfits)
            foreach (var face in outfit.Expressions)
            {
                string name = character.ExpressionNames.GetValueOrDefault(face.Code, "");
                yield return new(Section.Character, $"{character.Key}/{outfit.Key}", face.File,
                    $"{face.Code}  {name}".TrimEnd(), $"{face.Width} × {face.Height}",
                    AssetReferences.ForExpression(character, outfit, face));
            }
            foreach (var sound in library.Sounds)
                yield return new(Section.Sound, FolderOf(sound.Key), sound.File,
                    Path.GetFileName(sound.File), $"{sound.Info.LengthText} · {sound.Info.SampleRate} Hz",
                    AssetReferences.ForSound(sound));
        }

        private void Refresh(bool reveal = false)
        {
            int revision = ++_revision;
            string query = Here.Query.Trim();
            var matches = _entries.Where(x => x.Section == _section &&
                (query == "" || $"{x.Folder}/{x.Label} {Path.GetFileName(x.File)}".Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();
            var rows = new List<Row>();
            void Append(IEnumerable<Entry> source, string parent, int depth)
            {
                foreach (var group in source.GroupBy(e => e.Folder.Split('/').ElementAtOrDefault(depth)))
                {
                    if (string.IsNullOrEmpty(group.Key))
                    {
                        rows.AddRange(group.Select(e => new Row(e.File, depth, e)));
                        continue;
                    }
                    string path = parent == "" ? group.Key : $"{parent}/{group.Key}";
                    rows.Add(new Row(path, depth, null));
                    if (query != "" || !Here.Closed.Contains(path)) Append(group, path, depth + 1);
                }
            }
            Append(matches, "", 0);
            var selected = rows.FirstOrDefault(r => r.Item?.File == Here.File && r.Item != null);
            _changing = true;
            _list.ItemsSource = rows;
            _list.SelectedItem = selected;
            _changing = false;
            _count.Text = matches.Count == 0 ? (query == "" ? "파일이 없습니다" : "검색 결과 없음") : $"{matches.Count:N0}개";
            Preview(selected?.Item);
            Dispatcher.UIThread.Post(() =>
            {
                if (revision != _revision || _view._browser != this) return;
                if (_list.FindDescendantOfType<ScrollViewer>() is { } scroll) scroll.Offset = Here.Offset;
                if (reveal && selected != null) _list.ScrollIntoView(selected);
            }, DispatcherPriority.Loaded);
        }

        private void ToggleFolder(Row row)
        {
            RememberOffset();
            if (!Here.Closed.Add(row.Path)) Here.Closed.Remove(row.Path);
            Refresh();
        }

        private Control MakeRow(Row row)
        {
            var indent = new Thickness(10 * Math.Min(row.Depth, 5), 0, 0, 0);
            if (row.Item is not { } entry)
            {
                bool closed = Here.Closed.Contains(row.Path) && string.IsNullOrWhiteSpace(Here.Query);
                var button = ActionButton("", () => ToggleFolder(row));
                button.Content = new TextBlock { Text = (closed ? "▸  " : "▾  ") + Path.GetFileName(row.Path),
                    TextTrimming = TextTrimming.CharacterEllipsis };
                AutomationProperties.SetName(button, row.Path);
                button.IsHitTestVisible = button.Focusable = string.IsNullOrWhiteSpace(Here.Query);
                button.Margin = indent;
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
                SilverStyle.Quiet(button);
                ToolTip.SetTip(button, row.Path);
                return button;
            }
            Control icon = entry.Section == Section.Sound ? SilverUi.Icon("Music", 16)
                : Thumbnails.Create(entry.File, 24, 24);
            var content = Columns("24,*", icon, Caption(entry.Label));
            content.Background = Avalonia.Media.Brushes.Transparent;
            _view.ReplacementDrop(content, entry.File);
            content.Margin = indent;
            ToolTip.SetTip(content, $"{entry.Folder}/{Path.GetFileName(entry.File)}");
            return content;
        }

        public void UpdateIntake()
        {
            _addZone.IsEnabled = !_view.IntakeLocked;
            _replace.IsEnabled = !_view.IntakeLocked && _list.SelectedItem is Row { Item: { } item } && CanReplace(item.File);
        }

        private void Preview(Entry? entry)
        {
            _view.ReleaseSound();
            _play = null;
            _soundInfo = null;
            Message("");
            _replace.IsVisible = entry != null;
            UpdateIntake();
            _uses.IsVisible = entry != null && !_collapsed;
            _uses.Content = _showUses ? "미리보기" : "사용처";
            if (entry == null || _collapsed)
            {
                _preview.Content = null;
                return;
            }
            var pane = new StackPanel { Margin = new Thickness(2, 6), Spacing = 3 };
            if (!_showUses && entry.Section != Section.Sound)
            {
                var image = Thumbnails.Create(entry.File, 224, 108, 480);
                image.MaxHeight = Root.Bounds.Height < 510 ? 56 : 108;
                pane.Children.Add(image);
            }
            string path = entry.Folder.Length == 0 ? Path.GetFileName(entry.File) : $"{entry.Folder}/{Path.GetFileName(entry.File)}";
            var name = Caption(path);
            ToolTip.SetTip(name, path + "\n도구 미리보기 · 게임 반영은 다시 재생해서 확인하세요.");
            pane.Children.Add(name);
            pane.Children.Add(_view.OriginInfo(entry.File));
            if (_showUses)
            {
                pane.Children.Add(_view.ReferenceList(entry.Target, inPreview: true));
            }
            else if (entry.Section == Section.Sound)
            {
                _view.PrepareSound(entry.File);
                _play = ActionButton("재생", () => { Message(""); _view.Listen(p => p.Toggle()); });
                _play.Name = "CompactPlay";
                var stop = ActionButton("정지", () => _view.Listen(p => p.Stop()));
                stop.Name = "CompactStop";
                _play.IsEnabled = stop.IsEnabled = _view._audio != null;
                if (!_play.IsEnabled) Message("오디오를 읽을 수 없습니다. 파일을 확인하세요.");
                _soundInfo = Caption("", 12);
                pane.Children.Add(_soundInfo);
                pane.Children.Add(Columns("*,*", _play, stop));
                UpdateAudio();
                UpdateCatalogs();
            }
            else pane.Children.Add(Hint(entry.Info));
            _preview.Content = pane;
        }

        public void OfferRetry(IntakeKind kind, IntakeResult result)
        {
            _retry.IsVisible = true;
            ToolTip.SetTip(_retry, string.Join("\n", result.Failed.Select(f => $"{f.Item.SourceName} · {f.Why}")));
            _retryFailed = () =>
            {
                if (_view._browser != this || _view._library is not { } library || _view._sheet.IsVisible) return;
                var current = AssetLibrary.Read(library.Project);
                var target = kind == IntakeKind.Sound ? IntakeTarget.Sounds(current) : IntakeTarget.Pictures(current, kind);
                var plan = AssetIntake.Plan(target, result.Failed.Select(f => f.Item.Source));
                var errors = result.Failed.ToDictionary(f => f.Item.Source);
                for (int i = 0; i < plan.Sources.Count; i++)
                    plan = plan.WithName(i, errors[plan.Sources[i]].Item.Name);
                _view.ShowIntake(plan, errors.ToDictionary(e => e.Key, e => e.Value.Why));
            };
        }

        public void Message(string text)
        {
            _retry.IsVisible = false;
            _retryFailed = null;
            _message.Text = text;
            ToolTip.SetTip(_message, text);
            _message.IsVisible = text.Length > 0;
        }

        public void ResumeAudio()
        {
            if (_play != null && _view._audio == null && _list.SelectedItem is Row { Item: { } entry })
                Preview(entry);
        }

        public void UpdateAudio()
        {
            if (_play != null) _play.Content = _view._audio?.Playing == true ? "일시 정지" : "재생";
        }

        public void MatchFinished()
        {
            if (_showUses && _preview.Content is StackPanel pane && SelectedTarget is { } target)
                pane.Children[^1] = _view.ReferenceList(target, inPreview: true);
            else UpdateCatalogs();
        }

        private void UpdateCatalogs()
        {
            if (_soundInfo == null || _list.SelectedItem is not Row { Item: { } entry }) return;
            var uses = _view._match is { Matched: true } match
                ? AssetReferences.UsesOf(entry.Target, match) : [];
            var catalogs = uses.Select(u => u.Catalog).ToHashSet();
            string groups = catalogs.Count == 0 ? (_view._usage == null ? "사용처 미확인" : "미사용 오디오") :
                string.Join(" / ", new[] { ("bgm", "배경 음악"), ("sfx", "효과음"), ("voice", "목소리"), ("audio", "템플릿") }
                    .Where(pair => catalogs.Contains(pair.Item1)).Select(pair => pair.Item2));
            _soundInfo.Text = groups.Length > 0 ? $"{entry.Info} · {groups}" : entry.Info;
            ToolTip.SetTip(_soundInfo, _soundInfo.Text);
        }
    }
}
