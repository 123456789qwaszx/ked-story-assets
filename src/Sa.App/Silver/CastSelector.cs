using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;
using static Sa.App.Silver.SilverUi;

namespace Sa.App.Silver;

internal sealed class CastSelector : Grid
{
    private readonly TextBlock _name = Label("", 64), _number = Label("", 13, Slate, false);
    private readonly TextBlock _count = Label("", 13, Slate, false);
    private readonly StackPanel _tiles = Line();
    private readonly Button _scene;
    private readonly IReadOnlyList<Character> _characters;
    private readonly IReadOnlyList<Picture> _pictures;
    private int _selected, _background = -1;
    public event Action<int>? Selected;
    public event Action<Picture?>? SceneChanged;

    public CastSelector(IReadOnlyList<Character> characters, IReadOnlyList<Picture> pictures)
    {
        _characters = characters;
        _pictures = pictures;
        Width = 238;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        _scene = Press("배경 선택", Label("배경 없음"), () => PickScene(null));
        _scene.Height = 98;
        _scene.Clip = Mask("Scene");
        _scene.IsEnabled = pictures.Count > 0;
        _tiles.Spacing = 14;
        _count.HorizontalAlignment = HorizontalAlignment.Right;
        _name.Height = 90;
        var line = Layer("NameRule");
        line.Width = 50;
        line.Height = 8;
        line.HorizontalAlignment = HorizontalAlignment.Left;
        var cast = Press("등장인물 목록", Row("*,Auto,22", Label("등장인물", 16), _count, Icon("Expand", 16)), () => PickCharacter(null));
        cast.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        cast.Height = 34;
        var sceneLabel = Row("*,Auto", Label("배경", 16), Label("SCENE", 13, Slate, false));
        sceneLabel.Margin = new Thickness(0, 0, 0, 12);
        var body = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,*,Auto") };
        var profile = new StackPanel { Children = { Line(Icon("Diamond", 12), _number), _name, line } };
        var roster = new StackPanel { Spacing = 6, Children = { cast, _tiles } };
        var scene = new StackPanel { Children = { sceneLabel, _scene } };
        SetRow(roster, 2);
        SetRow(scene, 4);
        body.Children.AddRange([profile, roster, scene]);
        Children.Add(body);
    }

    internal void PickCharacter(Control? anchor) => Choose(anchor ?? _tiles, _characters.Select(c => c.Key), _selected, i => Selected?.Invoke(i));
    internal void PickScene(Control? anchor) => Choose(anchor ?? _scene, _pictures.Select(p => p.Key).Append("배경 없음"),
        _background < 0 ? _pictures.Count : _background, i => SelectScene(i));

    public void SelectScene(int index)
    {
        var picture = _pictures.ElementAtOrDefault(index);
        _background = picture == null ? -1 : index;
        var panel = new Grid { Width = 238, Height = 98, Background = Paint("Slate") };
        if (picture != null)
        {
            var view = Thumbnails.Create(picture.File, 238, 98, 480);
            view.Stretch = Stretch.UniformToFill;
            panel.Children.Add(view);
        }
        var caption = Row("*,24", Label(picture?.Key ?? "배경 없음", 15, Paper), Icon("Next", 16, true));
        caption.Margin = new Thickness(14, 0, 10, 15);
        caption.VerticalAlignment = VerticalAlignment.Bottom;
        panel.Children.Add(new Border { Background = Fade("#001D2125", "#DB1D2125", true) });
        panel.Children.Add(caption);
        _scene.Content = panel;
        SceneChanged?.Invoke(picture);
    }

    public void Select(int index, Expression face)
    {
        _selected = index;
        _number.Text = $"CHARACTER     /     {index + 1:00}";
        _name.Text = _characters[index].Key;
        _name.FontSize = Math.Clamp(225d / _name.Text.Length, 24, 68);
        ToolTip.SetTip(_name, _name.Text);
        _count.Text = $"{index + 1:00}   /   {_characters.Count:00}";
        _tiles.Children.Clear();
        int first = index / 2 * 2;
        for (int i = first; i < Math.Min(first + 2, _characters.Count); i++)
        {
            int id = i;
            var entry = _characters[i];
            bool active = index == i;
            var tile = Crop(active ? face : entry.Outfits.SelectMany(o => o.Expressions).First(), 112, 76);
            tile.Clip = Mask("Cast");
            tile.Children.Add(Layer(active ? "CastSelected" : "CastFrame"));
            var desc = Row("*,16", Label(entry.Key, 14, active ? Ink : Slate), active ? Icon("Diamond", 10) : new Border());
            var group = new StackPanel { Width = 112, Spacing = 6, Children = { tile, desc } };
            _tiles.Children.Add(Press(entry.Key, group, () => Selected?.Invoke(id)));
        }
    }
}
