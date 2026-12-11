using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>소리 화면의 한 묶음("배경 음악 1")과 그 소리의 이름들 — 시험이 본다.</summary>
internal sealed record SoundSectionView(string Title, IReadOnlyList<string> Keys);

// 소리 탭 — 소리마다 이름(대본이 부르는 그 이름) · 길이 · 형식. 소리를 틀지 않는다(무대와 소리는 플레이어가 낸다 — docs/PLAN.md §2).
// 폴더는 배경 음악 · 효과음 · 목소리를 가르지 않는다 — 어느 커맨드로 부르는지는 대본이 안다.
public sealed partial class MainWindow
{
    /// <summary>소리 탭의 묶음들 — 시험이 본다.</summary>
    internal IReadOnlyList<SoundSectionView> SoundSections { get; private set; } = [];

    private Control BuildSoundsTab(AssetLibrary library)
    {
        StackPanel sections = new() { Spacing = 18, Margin = new Thickness(16, 12, 12, 16) };
        List<SoundSectionView> views = [];

        string title = $"소리 {library.Sounds.Count}";
        views.Add(new SoundSectionView(title, library.Sounds.Select(sound => sound.Key).ToList()));
        sections.Children.Add(BuildSoundSection(title, library.Sounds));

        SoundSections = views;
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = sections };
    }

    private static Control BuildSoundSection(string title, IReadOnlyList<Sound> sounds)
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
            section.Children.Add(Hint($"없다 — {AssetProject.AssetsFolder}/{AssetProject.AudioFolder}/에 WAV를 넣으면 보인다. 대본에는 {AssetProject.AudioFolder}/<이름>으로 적는다."));
            return section;
        }

        foreach (Sound sound in sounds)
        {
            section.Children.Add(BuildSoundRow(sound));
        }

        return section;
    }

    // 소리 한 줄 — 이름 · 길이 · 형식.
    private static Control BuildSoundRow(Sound sound)
    {
        Grid row = new() { ColumnDefinitions = new ColumnDefinitions("*,90,260") };

        TextBlock name = new() { Text = sound.Key, FontSize = 13, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        TextBlock length = new() { Text = sound.Info.LengthText, FontSize = 12, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center };
        TextBlock format = new() { Text = sound.Info.FormatText, FontSize = 11, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Center };

        Grid.SetColumn(length, 1);
        Grid.SetColumn(format, 2);
        row.Children.Add(name);
        row.Children.Add(length);
        row.Children.Add(format);
        return Card(row);
    }
}
