using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

/// <summary>그림 화면의 종류 하나("배경 5")와 그 그림의 이름들 — 시험이 본다.</summary>
internal sealed record PictureSectionView(string Title, IReadOnlyList<string> Keys);

// 그림 탭 — 종류마다 작은 그림과 이름(대본이 부르는 그 이름).
// 종류의 폴더가 비어 있어도 칸은 보인다 — 어디에 넣으면 되는지를 그 자리에서 알린다.
public sealed partial class MainWindow
{
    private const double PictureTileWidth = 150;
    private const double PictureTileHeight = 84;
    private const double ExpressionTileWidth = 84;
    private const double ExpressionTileHeight = 94;

    /// <summary>그림 탭의 종류들 — 시험이 본다.</summary>
    internal IReadOnlyList<PictureSectionView> PictureSections { get; private set; } = [];

    private Control BuildPicturesTab(AssetLibrary library)
    {
        List<PictureSectionView> views = [];
        StackPanel sections = new() { Spacing = 18, Margin = new Thickness(16, 12, 12, 16) };

        (string Label, string Folder, IReadOnlyList<Picture> Pictures)[] kinds =
        [
            ("배경", AssetProject.BackgroundsFolder, library.Backgrounds),
            ("컷인 판", AssetProject.CutInPanelsFolder, library.CutInPanels),
            ("팝업", AssetProject.PopupsFolder, library.Popups),
            ("이모지", AssetProject.EmojisFolder, library.Emojis),
        ];

        foreach ((string label, string folder, IReadOnlyList<Picture> pictures) in kinds)
        {
            string title = $"{label} {pictures.Count}";
            views.Add(new PictureSectionView(title, pictures.Select(picture => picture.Key).ToList()));

            StackPanel section = new() { Spacing = 6 };
            section.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Opacity = 0.85 },
                    new TextBlock { Text = $"{AssetProject.AssetsFolder}/{folder}/", FontSize = 11, Opacity = 0.5, VerticalAlignment = VerticalAlignment.Bottom },
                },
            });

            if (pictures.Count == 0)
            {
                section.Children.Add(Hint("없다 — 이 폴더에 PNG를 넣으면 보인다. 파일의 이름이 대본이 부르는 이름이다."));
            }
            else
            {
                WrapPanel tiles = new();

                foreach (Picture picture in pictures)
                {
                    tiles.Children.Add(BuildTile(picture.File, picture.Key, $"{picture.Width}×{picture.Height}", PictureTileWidth, PictureTileHeight));
                }

                section.Children.Add(tiles);
            }

            sections.Children.Add(section);
        }

        PictureSections = views;
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = sections };
    }

    // 작은 그림 하나 — 그림 · 이름 · 크기. 인물의 표정도 이 꼴을 쓴다.
    private static Control BuildTile(string file, string name, string size, double width, double height) => new Border
    {
        Background = CardBrush,
        CornerRadius = new CornerRadius(6),
        Padding = new Thickness(6),
        Margin = new Thickness(0, 0, 8, 8),
        Child = new StackPanel
        {
            Width = width,
            Spacing = 2,
            Children =
            {
                Thumbnails.Create(file, width, height),
                new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = size, FontSize = 10, Opacity = 0.55 },
            },
        },
    };
}
