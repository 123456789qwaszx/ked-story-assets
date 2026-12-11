using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>그림 화면의 종류 하나("배경 5")와 그 그림의 이름들 · 이름마다 쓰는 이야기의 글(맞대지 못했거나 이모지면 빈 글) — 시험이 본다.</summary>
internal sealed record PictureSectionView(string Title, IReadOnlyList<string> Keys, IReadOnlyList<string> Stories);

// 그림 탭 — 종류마다 작은 그림과 이름(대본이 부르는 그 이름). 대본과 맞댔으면 그림마다 쓰는 이야기를 적는다.
// 종류의 폴더가 비어 있어도 칸은 보인다 — 종류의 칸이 끌어 놓는 자리이고, 머리에 「넣기…」와 그 폴더로 가는 단추(§8.4 F3 · N2).
// 그림을 오른쪽 클릭하면 「휴지통으로 보내기…」(N2).
// 이모지 그림은 대본이 부르지 않는다(대본은 이모지의 이름을 부르고, 그림은 움직임 파일이 부른다) — 쓰는 이야기를 적지 않는다.
public sealed partial class MainWindow
{
    private const double PictureTileWidth = 150;
    private const double PictureTileHeight = 84;
    private const double ExpressionTileWidth = 84;
    private const double ExpressionTileHeight = 94;

    /// <summary>그림 탭의 종류들 — 시험이 본다.</summary>
    internal IReadOnlyList<PictureSectionView> PictureSections { get; private set; } = [];

    private Control BuildPicturesTab(AssetLibrary library, AssetUsage? usage)
    {
        List<PictureSectionView> views = [];
        StackPanel sections = new() { Spacing = 18, Margin = new Thickness(16, 12, 12, 16) };
        sections.Children.Add(Guide(
            "그림을 넣으려면 종류의 칸에 PNG를 끌어 놓거나 「넣기…」를 누른다 — 넣기 전에 갈 자리와 이름을 한 번 보인다. 파일의 이름이 대본이 부르는 이름이고, " +
            "같은 이름이면 바꿔 넣을지 고른다. 빼려면 그림을 오른쪽 클릭한다 — 휴지통으로 간다."));
        sections.Children[0].Margin = new Thickness(0);

        (string Label, string Folder, IReadOnlyList<Picture> Pictures, UseKind? Kind, IntakeKind Intake)[] kinds =
        [
            ("배경", AssetProject.BackgroundsFolder, library.Backgrounds, UseKind.Background, IntakeKind.Background),
            ("컷인 판", AssetProject.CutInPanelsFolder, library.CutInPanels, UseKind.CutInPanel, IntakeKind.CutInPanel),
            ("팝업", AssetProject.PopupsFolder, library.Popups, UseKind.Popup, IntakeKind.Popup),
            ("이모지", AssetProject.EmojisFolder, library.Emojis, null, IntakeKind.Emoji),
        ];

        foreach ((string label, string folder, IReadOnlyList<Picture> pictures, UseKind? kind, IntakeKind intake) in kinds)
        {
            string zone = $"그림 {label}";
            void Take(IReadOnlyList<string> files) => OpenIntake(IntakeTarget.Pictures(library, intake), files);

            string title = $"{label} {pictures.Count}";
            List<string> stories = pictures.Select(picture => usage is not null && kind is { } k ? usage.StoriesText(k, picture.Key) : string.Empty).ToList();
            views.Add(new PictureSectionView(title, pictures.Select(picture => picture.Key).ToList(), stories));

            StackPanel section = new() { Spacing = 6 };
            section.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85 },
                    new TextBlock { Text = $"{AssetProject.AssetsFolder}/{folder}/", FontSize = 11, Opacity = 0.5, VerticalAlignment = VerticalAlignment.Bottom },
                    PlaceButton(zone, AssetsPath(folder)),
                    PickButton($"{label}으로 넣을 PNG", sounds: false, Take),
                },
            });

            if (pictures.Count == 0)
            {
                section.Children.Add(Hint("없다 — 여기에 PNG를 끌어 놓거나 「넣기…」로 넣는다. 파일의 이름이 대본이 부르는 이름이다."));
            }
            else
            {
                WrapPanel tiles = new();

                for (int i = 0; i < pictures.Count; i++)
                {
                    Picture picture = pictures[i];
                    Control tile = BuildTile(picture.File, picture.Key, $"{picture.Width}×{picture.Height}", PictureTileWidth, PictureTileHeight, stories[i]);
                    Removable(tile, zone, picture.Key, AssetRemoval.ForPicture(library, label, kind, picture));
                    tiles.Children.Add(tile);
                }

                section.Children.Add(tiles);
            }

            sections.Children.Add(DropZone(zone, section, Take));
        }

        PictureSections = views;
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = sections };
    }

    // 작은 그림 하나 — 그림 · 이름 · 크기(· 쓰는 이야기). 인물의 표정도 이 꼴을 쓴다.
    private static Control BuildTile(string file, string name, string size, double width, double height, string note = "")
    {
        StackPanel text = new()
        {
            Width = width,
            Spacing = 2,
            Children =
            {
                Thumbnails.Create(file, width, height),
                new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = size, FontSize = 10, Opacity = 0.55 },
            },
        };

        if (note.Length > 0)
        {
            text.Children.Add(new TextBlock { Text = note, FontSize = 10, Opacity = 0.75, TextTrimming = TextTrimming.CharacterEllipsis });
        }

        return new Border
        {
            Background = CardBrush,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6),
            Margin = new Thickness(0, 0, 8, 8),
            Child = text,
        };
    }
}
