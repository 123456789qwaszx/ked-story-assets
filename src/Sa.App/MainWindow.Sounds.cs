using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;
using Avalonia.Controls.Templates;

namespace Sa.App;

/// <summary>소리 화면의 한 묶음("배경 음악 1")과 그 소리의 이름들 · 이름마다 쓰는 장면의 글(맞대지 못했으면 빈 글) — 시험이 본다.</summary>
internal sealed record SoundSectionView(string Title, IReadOnlyList<string> Keys, IReadOnlyList<string> Scenes)
{
    internal string Label { get; init; } = "";
}

// 소리 탭 — 소리마다 이름(대본이 부르는 그 이름) · 길이 · 형식. 선택한 소리의 파형과 사용처를 보이고 미리 듣는다.
// 폴더는 배경 음악 · 효과음 · 목소리를 가르지 않는다 — 어느 커맨드로 부르는지는 대본이 안다. 그래서 대본과 맞댔으면
// 부르는 커맨드로 묶는다(배경 음악 · 효과음 · 목소리 · 미사용 오디오 — 둘로 부르는 소리는 두 묶음에 다 선다).
// 맞대지 못했으면 한 묶음이다. 탭 전체가 끌어 놓는 자리이고(쓰임을 묻지 않는다 — 폴더는 가르지 않는다), 머리에 「넣기…」와 그 폴더로 가는 단추(§8.4 F3 · N2).
// 소리 줄을 오른쪽 클릭하면 「휴지통으로 보내기…」(N2).
public sealed partial class AssetsView
{
    /// <summary>소리 탭의 묶음들 — 시험이 본다.</summary>
    internal IReadOnlyList<SoundSectionView> SoundSections { get; private set; } = [];

    private sealed record SoundEntry(Sound File, string Scenes, string Group);
    private Control BuildSoundsTab(AssetLibrary library, AssetUsage? usage)
    {
        ReleaseSound();
        if (!library.Sounds.Any(s => s.Key == SoundKey)) SoundKey = library.Sounds.FirstOrDefault()?.Key;
        _soundDetail = new ContentControl { Content = Hint("미리 들을 오디오를 선택하세요.") };
        var entries = new List<SoundEntry>();
        var query = new TextBox { PlaceholderText = "오디오 이름 · 장면 검색", Name = "AudioQuery" };
        var group = new ComboBox { MinWidth = 114, Name = "AudioGroup" };
        var total = Caption("");
        var list = new ListBox { Name = "SoundList", Background = Brushes.Transparent,
            ItemTemplate = new FuncDataTemplate<SoundEntry>((entry, _) =>
            {
                if (entry == null) return null;
                var row = BuildSoundRow(entry.File, entry.Scenes);
                ReplacementDrop(row, entry.File.File);
                Removable(row, "소리", entry.File.Key, AssetRemoval.ForSound(entry.File));
                return row;
            }) };
        bool changing = false;
        void SelectRow(bool reveal)
        {
            var selected = list.Items.OfType<SoundEntry>().FirstOrDefault(e => e.File.Key == SoundKey);
            changing = true;
            list.SelectedItem = selected;
            if (reveal && selected != null) list.ScrollIntoView(selected);
            changing = false;
        }
        void Filter()
        {
            if (changing) return;
            string q = query.Text?.Trim() ?? "";
            var filtered = entries.Where(e => (group.SelectedIndex <= 0 || e.Group == group.SelectedItem as string)
                    && (e.File.Key.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Scenes.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .DistinctBy(e => e.File.Key).ToArray();
            total.Text = filtered.Length == 0 ? "검색 결과 없음" : $"{filtered.Length:N0}개";
            changing = true;
            list.ItemsSource = filtered;
            changing = false;
            SelectRow(false);
        }
        _highlightSound = reveal =>
        {
            if (reveal && SoundKey != null && !list.Items.OfType<SoundEntry>().Any(e => e.File.Key == SoundKey))
            {
                query.Text = "";
                group.SelectedIndex = 0;
            }
            SelectRow(reveal);
        };
        list.SelectionChanged += (_, _) =>
        {
            if (!changing && list.SelectedItem is SoundEntry e) SelectSound(e.File.Key);
        };
        query.TextChanging += (_, _) => Filter();
        group.SelectionChanged += (_, _) => Filter();
        var filters = Columns("Auto,*,Auto", group, query, total);
        filters.Margin = new Thickness(0,0,0,12);
        foreach (var sound in library.Sounds) _removables[("소리", sound.Key)] = AssetRemoval.ForSound(sound);
        List<SoundSectionView> views = [];

        void Take(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Sounds(library), files);

        Control guide = Guide(
            "WAV 파일을 끌어 놓거나 가져오기를 선택하세요.",
            PlaceButton("소리", AssetsPath(AssetProject.AudioFolder)));
        guide.Margin = new Thickness(0);
        var import = PickButton("WAV 가져오기", sounds: true, Take);
        var files = ActionButton("음악·효과음", () => SelectTab(2));
        var voices = ActionButton("보이스", () => SelectTab(2, secondary: true));
        files.Name = "AudioFiles";
        voices.Name = "AudioVoices";
        files.Content = Silver.SilverUi.Line(Silver.SilverUi.Icon("Music",16), Caption("음악·효과음"));
        voices.Content = Silver.SilverUi.Line(Silver.SilverUi.Icon("Record",16), Caption("보이스"));
        files.Height = voices.Height = 36;
        var head = Columns("Auto,Auto,*,Auto", files, voices, guide, import);
        head.Margin = new Thickness(0,0,0,8);
        guide.VerticalAlignment = VerticalAlignment.Center;

        void Add(string label, IReadOnlyList<Sound> sounds, bool includeEmpty = true)
        {
            if (sounds.Count == 0 && !includeEmpty)
            {
                return;
            }

            string title = $"{label} {sounds.Count}";
            List<string> scenes = sounds.Select(sound => usage?.ScenesText(UseKind.Sound, sound.Key) ?? string.Empty).ToList();
            views.Add(new SoundSectionView(title, sounds.Select(sound => sound.Key).ToList(), scenes));
            for (int i = 0; i < sounds.Count; i++) entries.Add(new(sounds[i], scenes[i], label));
        }


        void Refresh()
        {
            entries.Clear();
            views.Clear();
            if (usage is null || library.Sounds.Count == 0)
            {
                Add("오디오", library.Sounds);
            }
            else
            {
                Add("배경 음악", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("bgm")).ToList());
                Add("효과음", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("sfx")).ToList());
                Add("목소리", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("voice")).ToList());
                Add("템플릿", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("audio")).ToList(), includeEmpty: false);
                Add("미사용 오디오", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Count == 0).ToList(), includeEmpty: false);
            }

            SoundSections = views;
            changing = true;
            string? selectedGroup = group.SelectedItem as string;
            var groups = new[] { "전체" }.Concat(entries.Select(e => e.Group).Distinct()).ToArray();
            group.ItemsSource = groups;
            group.SelectedIndex = Math.Max(0, Array.IndexOf(groups, selectedGroup));
            changing = false;
            Filter();
            if (library.Sounds.FirstOrDefault(s => s.Key == SoundKey) is { } selected)
                _soundUses.Content = ReferenceList(AssetRemoval.ForSound(selected));
        }
        _refreshSounds = () => { usage = AssetUsage.Of(_match); Refresh(); };
        Refresh();
        var browser = Columns("4*,5*", Pane(Below(filters, list)), Pane(Scroll(_soundDetail)));
        var page = new ContentControl();
        _showAudioPage = () =>
        {
            SilverStyle.Select(files, !_voiceOpen, tab: true);
            SilverStyle.Select(voices, _voiceOpen, tab: true);
            _refreshVoices = null;
            if (_voiceOpen)
            {
                if (_audio?.Playing == true) Listen(p => p.Toggle());
                page.Content = new Border { Padding = new Thickness(12), Child = VoiceLibrary(library) };
            }
            else
            {
                page.Content = browser;
                if (_tabIndex == 2) SelectSound(SoundKey, reveal: false);
            }
        };
        _showAudioPage();
        return DropZone("소리", Below(head, page), Take);
    }

    // 소리 한 줄 — 이름(· 쓰는 장면) · 길이 · 형식.
    private Control BuildSoundRow(Sound sound, string scenes)
    {
        Grid row = new() { ColumnDefinitions = new ColumnDefinitions("*,72") };

        StackPanel name = new() { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock { Text = sound.Key, FontSize = 13, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });

        if (scenes.Length > 0)
        {
            name.Children.Add(new TextBlock { Text = scenes, FontSize = 11, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis });
        }

        TextBlock length = new() { Text = sound.Info.LengthText, FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        TextBlock format = new() { Text = sound.Info.FormatText, FontSize = 11, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };

        Grid.SetColumn(length, 1);
        name.Children.Add(format);
        row.Children.Add(name);
        row.Children.Add(length);
        return row;
    }
}
