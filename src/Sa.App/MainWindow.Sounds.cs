using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>소리 화면의 한 묶음("배경 음악 1")과 그 소리의 이름들 · 이름마다 쓰는 이야기의 글(맞대지 못했으면 빈 글) — 시험이 본다.</summary>
internal sealed record SoundSectionView(string Title, IReadOnlyList<string> Keys, IReadOnlyList<string> Stories);

// 소리 탭 — 소리마다 이름(대본이 부르는 그 이름) · 길이 · 형식. 선택한 소리의 파형과 사용처를 보이고 미리 듣는다.
// 폴더는 배경 음악 · 효과음 · 목소리를 가르지 않는다 — 어느 커맨드로 부르는지는 대본이 안다. 그래서 대본과 맞댔으면
// 부르는 커맨드로 묶는다(배경 음악 · 효과음 · 목소리 · 부르는 대본이 없는 소리 — 둘로 부르는 소리는 두 묶음에 다 선다).
// 맞대지 못했으면 한 묶음이다. 탭 전체가 끌어 놓는 자리이고(쓰임을 묻지 않는다 — 폴더는 가르지 않는다), 머리에 「넣기…」와 그 폴더로 가는 단추(§8.4 F3 · N2).
// 소리 줄을 오른쪽 클릭하면 「휴지통으로 보내기…」(N2).
public sealed partial class MainWindow
{
    /// <summary>소리 탭의 묶음들 — 시험이 본다.</summary>
    internal IReadOnlyList<SoundSectionView> SoundSections { get; private set; } = [];

    private Control BuildSoundsTab(AssetLibrary library, AssetUsage? usage)
    {
        ReleaseSound();
        if (!library.Sounds.Any(s => s.Key == SoundKey)) SoundKey = library.Sounds.FirstOrDefault()?.Key;
        _soundDetail = new ContentControl { Content = Hint("미리 들을 소리를 선택하세요.") };
        StackPanel sections = new() { Spacing = 18, Margin = new Thickness(4) };
        List<SoundSectionView> views = [];

        void Take(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Sounds(library), files);

        Control guide = Guide(
            "WAV 파일을 끌어 놓거나 가져오기를 선택하세요.",
            PlaceButton("소리", AssetsPath(AssetProject.AudioFolder)));
        guide.Margin = new Thickness(0);
        var head = Tools(PickButton("넣을 WAV", sounds: true, Take), guide);

        void Add(string label, IReadOnlyList<Sound> sounds, string? empty)
        {
            if (sounds.Count == 0 && empty is null)
            {
                return;
            }

            string title = $"{label} {sounds.Count}";
            List<string> stories = sounds.Select(sound => usage?.StoriesText(UseKind.Sound, sound.Key) ?? string.Empty).ToList();
            views.Add(new SoundSectionView(title, sounds.Select(sound => sound.Key).ToList(), stories));
            sections.Children.Add(BuildSoundSection(title, sounds, stories, empty ?? string.Empty));
        }

        string noSounds = "등록한 소리가 없습니다.";

        void Refresh()
        {
            _soundRows.Clear();
            sections.Children.Clear();
            views.Clear();
            if (usage is null || library.Sounds.Count == 0)
            {
                Add("소리", library.Sounds, noSounds);
            }
            else
            {
                Add("배경 음악", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("bgm")).ToList(), "대본이 bgm으로 부르는 소리가 없다.");
                Add("효과음", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("sfx")).ToList(), "대본이 sfx로 부르는 소리가 없다.");
                Add("목소리", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Contains("voice")).ToList(), "대본이 voice로 부르는 소리가 없다.");
                Add("부르는 대본이 없는 소리", library.Sounds.Where(sound => usage.SoundCatalogsOf(sound.Key).Count == 0).ToList(), null);
            }

            SoundSections = views;
            HighlightSound();
            if (library.Sounds.FirstOrDefault(s => s.Key == SoundKey) is { } selected)
                _soundUses.Content = ReferenceList(AssetRemoval.ForSound(selected));
        }
        _refreshSounds = () => { usage = AssetUsage.Of(_match); Refresh(); };
        Refresh();
        if (_tabIndex == 2) SelectSound(SoundKey);
        return DropZone("소리", Below(head, Columns("4*,5*", Pane(Scroll(sections)), Pane(Scroll(_soundDetail)))), Take);
    }

    private Control BuildSoundSection(string title, IReadOnlyList<Sound> sounds, IReadOnlyList<string> stories, string empty)
    {
        StackPanel section = new() { Spacing = 6 };
        section.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85 },
                new TextBlock { Text = $"{AssetProject.AssetsFolder}/{AssetProject.AudioFolder}/", FontSize = 11, Opacity = 0.5, VerticalAlignment = VerticalAlignment.Bottom },
            },
        });

        if (sounds.Count == 0)
        {
            section.Children.Add(Hint(empty));
            return section;
        }

        for (int i = 0; i < sounds.Count; i++)
        {
            Control row = BuildSoundRow(sounds[i], stories[i]);
            Removable(row, "소리", sounds[i].Key, AssetRemoval.ForSound(sounds[i]));
            section.Children.Add(row);
        }

        return section;
    }

    // 소리 한 줄 — 이름(· 쓰는 이야기) · 길이 · 형식.
    private Control BuildSoundRow(Sound sound, string stories)
    {
        Grid row = new() { ColumnDefinitions = new ColumnDefinitions("*,72") };

        StackPanel name = new() { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        name.Children.Add(new TextBlock { Text = sound.Key, FontSize = 13, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });

        if (stories.Length > 0)
        {
            name.Children.Add(new TextBlock { Text = stories, FontSize = 11, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis });
        }

        TextBlock length = new() { Text = sound.Info.LengthText, FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        TextBlock format = new() { Text = sound.Info.FormatText, FontSize = 11, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };

        Grid.SetColumn(length, 1);
        name.Children.Add(format);
        row.Children.Add(name);
        row.Children.Add(length);
        var choose = ActionButton(sound.Key, () => SelectSound(sound.Key));
        choose.Content = row;
        choose.HorizontalAlignment = choose.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        _soundRows.Add((choose, sound));
        return choose;
    }
}
