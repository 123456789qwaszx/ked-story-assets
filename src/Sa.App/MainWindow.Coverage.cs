using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow
{
    // 의상마다 의도적으로 다른 표정 구성을 허용한다. 점검 결과에는 합산하지 않는다.
    private Expander Coverage(Character character)
    {
        var codes = character.Outfits.SelectMany(o => o.Expressions).Select(e => e.Code)
            .Distinct().Order(StringComparer.Ordinal).ToList();
        var available = character.Outfits.SelectMany(o => o.Expressions.Select(e => (o.Key, Face: e))).ToDictionary(p => (p.Key, p.Face.Code), p => p.Face);
        int gaps = codes.Count * character.Outfits.Count - available.Count;
        var expander = new Expander
        {
            Header = $"의상별 표정   ·   빈칸 {gaps}", HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(0)
        };
        expander.Expanding += (_, _) =>
        {
            if (expander.Content != null) return;
            var table = new Grid { ColumnSpacing = 4, RowSpacing = 3 };
            void Cell(int col, int row, Control control)
            {
                Grid.SetColumn(control, col);
                Grid.SetRow(control, row);
                table.Children.Add(control);
            }
            table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            table.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(44)));
            Cell(0, 0, Caption("표정"));
            for (int i = 0; i < codes.Count; i++)
            {
                table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                Cell(0, i + 1, Caption(codes[i]));
            }
            for (int j = 0; j < character.Outfits.Count; j++)
            {
                string outfit = character.Outfits[j].Key;
                table.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
                Cell(j + 1, 0, Caption(outfit));
                for (int i = 0; i < codes.Count; i++)
                {
                    string code = codes[i];
                    bool exists = available.TryGetValue((outfit, code), out var face);
                    var cell = ActionButton(exists ? "보기" : "—", () => ChooseStand(outfit, code));
                    cell.IsEnabled = exists;
                    cell.Background = exists ? Active : CardBrush;
                    if (face != null)
                    {
                        cell.Content = FaceImage(face, 44, 44, true);
                        cell.Padding = new Thickness(3);
                    }
                    ToolTip.SetTip(cell, $"의상 {outfit} · 표정 {code}");
                    cell.Tag = (outfit, code);
                    Cell(j + 1, i + 1, cell);
                }
            }
            expander.Content = Below(Hint("—  이 의상에 없는 표정입니다. 필요한 경우에만 추가하세요."),
                new ScrollViewer { Content = table, MaxHeight = 210, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
        };
        return expander;
    }
}
