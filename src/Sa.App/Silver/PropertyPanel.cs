using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;
using static Sa.App.Silver.SilverUi;

namespace Sa.App.Silver;

internal sealed class PropertyPanel : StackPanel
{
    private readonly TextBlock _counter = Label("", 13, Slate, false), _expression = Label("");
    private readonly TextBlock _scope = Label("", 14, Slate);
    private readonly StackPanel _poses = Line();
    private readonly Button _outfit, _guide, _apply;
    private readonly Button[] _views;
    private readonly StackPanel _fields = new() { Spacing = 10 };
    private readonly Action<double>[] _sync;
    private readonly Button _prev, _next;
    private Outfit? _current;
    private Character? _person;
    private int _pose;
    private bool _updating;
    private Placement _value;

    public event Action<int>? PoseSelected, OutfitSelected;
    public event Action<Framing>? ChangeView;
    public event Action? Reset, Apply, ToggleGuides;
    public event Action<Placement>? Edited;

    public PropertyPanel()
    {
        Width = 350;
        Spacing = 18;
        var title = Row("48,*,24", Icon("Stripes", 28), Label("인물 편집", 19, Paper), Icon("Adjust", 21, true));
        title.Margin = new Thickness(20, 0);
        Children.Add(new Grid { Height = 54, Children = { Layer("PanelTitle"), title } });
        var body = new StackPanel { Spacing = 16, Margin = new Thickness(20, 17, 20, 18) };
        var pane = new Border { Margin = new Thickness(0, -18, 0, 0), Background = Paint("Glass"), Child = body };
        Children.Add(pane);
        _outfit = Press("의상 선택", _scope, PickOutfit);
        _outfit.HorizontalContentAlignment = HorizontalAlignment.Left;
        _prev = Press("이전 표정", Icon("Previous", 16), () => Step(-1));
        _next = Press("다음 표정", Icon("Next", 16), () => Step(1));
        _counter.TextAlignment = TextAlignment.Center;
        body.Children.Add(Row("*,26,65,26", _outfit, _prev, _counter, _next));
        _poses.Height = 112;
        _poses.Spacing = 2;
        body.Children.Add(_poses);
        body.Children.Add(_expression);
        body.Children.Add(Rule());
        var reset = Press("저장된 배치 복원", Line(Icon("Reset", 16), Label("초기화", 13, Slate)), () => Reset?.Invoke());
        body.Children.Add(Row("*,Auto", Label("크기와 위치", 16), reset));
        _sync = [Field("배율 %", 1, 1000, n => _value with { Scale = CharacterFile.RoundScale(n / 100) }),
            Field("위치 X", -5000, 5000, n => _value with { Offset = _value.Offset with { X = n } }),
            Field("위치 Y", -5000, 5000, n => _value with { Offset = _value.Offset with { Y = n } })];
        body.Children.Add(_fields);
        body.Children.Add(Rule());
        _guide = Press("배치 안내선", Label("안내선"), () => ToggleGuides?.Invoke());
        _apply = Press("배치를 인물 파일에 적용하고 닫기", Label("배치 적용", 14, Paper), () => Apply?.Invoke());
        _apply.Background = Ink;
        _apply.Height = 34;
        _apply.Name = "SilverApply";
        body.Children.Add(Row("Auto,*,112", _guide, new Border(), _apply));
        _views = Enum.GetValues<Framing>().Select(mode =>
            Press(mode.ToString(), new Border(), () => ChangeView?.Invoke(mode))).ToArray();
        var bar = Row("*,*,*", _views);
        bar.Margin = new Thickness(5);
        Children.Add(new Grid { Height = 48, Children = { Layer("ViewBar"), bar } });
    }

    private static Border Rule() => new() { Height = 1, Background = Paint("Line") };

    private Action<double> Field(string name, double min, double max, Func<double, Placement> set)
    {
        var slider = new SilverSlider { Minimum = min, Maximum = max, SmallChange = 1,
            LargeChange = 10, Height = 34, VerticalAlignment = VerticalAlignment.Center };
        Describe(slider, name);
        var box = new TextBox { Padding = new Thickness(4, 2), FontSize = 14, Foreground = Ink,
            Background = Paint("Mist"), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Paint("Line"),
            CornerRadius = new CornerRadius(0), TextAlignment = TextAlignment.Right, VerticalContentAlignment = VerticalAlignment.Center };
        Describe(box, name);
        string last = "";
        void Commit()
        {
            if (box.Text == last) return;
            if (double.TryParse(box.Text, out double n) && double.IsFinite(n) && n >= min && n <= max)
                Edited?.Invoke(set(CharacterFile.RoundPoint(n)));
            box.Text = last;
        }
        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
            if (e.Key == Key.Escape) { box.Text = last; e.Handled = true; }
        };
        slider.ValueChanged += (_, _) => { if (!_updating) Edited?.Invoke(set(Math.Round(slider.Value))); };
        _fields.Children.Add(Row("70,*,14,80", Label(name, 14), slider, new Border(), box));
        return n =>
        {
            slider.Value = n;
            last = n.ToString("0.####");
            if (box.Text != last) box.Text = last;
        };
    }

    private void Step(int delta)
    {
        if (_current is { } o) PoseSelected?.Invoke((_pose + delta + o.Expressions.Count) % o.Expressions.Count);
    }

    private void PickOutfit()
    {
        if (_person == null) return;
        var items = _person.Outfits.Where(o => o.Expressions.Count > 0).ToList();
        Choose(_outfit, items.Select(o => o.Key), items.FindIndex(o => o == _current), i => OutfitSelected?.Invoke(i));
    }

    public void Populate(Character person, Outfit outfit, int pose)
    {
        _person = person;
        _current = outfit;
        _pose = pose;
        var entries = outfit.Expressions;
        var face = entries[pose];
        _scope.Text = $"의상  {outfit.Key}   ▾";
        _counter.Text = $"{pose + 1:00} / {entries.Count:00}";
        _prev.IsEnabled = _next.IsEnabled = entries.Count > 1;
        _expression.Text = $"{face.Code}    " + person.File.Values.ExpressionNames.GetValueOrDefault(face.Code, "표정");
        _poses.Children.Clear();
        for (int i = pose / 3 * 3; i < Math.Min(entries.Count, pose / 3 * 3 + 3); i++)
        {
            int id = i;
            bool chosen = pose == i;
            var tile = Crop(entries[i], 96, 104);
            var badge = new Grid { Width = 36, Height = 26, VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Left };
            badge.Children.Add(Layer(chosen ? "BadgeSelected" : "Badge"));
            var code = Label(entries[i].Code, 13, chosen ? Ink : Paper);
            code.HorizontalAlignment = HorizontalAlignment.Center;
            badge.Children.Add(code);
            tile.Children.Add(badge);
            var frame = new Grid { Width = 102, Height = 112, Children = { tile } };
            if (chosen) frame.Children.Add(Layer("PoseSelected"));
            _poses.Children.Add(Press("표정 " + entries[i].Code, frame, () => PoseSelected?.Invoke(id)));
        }
        _fields.IsEnabled = person.File.Problem == null;
    }

    public void Sync(Placement value, bool changed, bool scoped)
    {
        _value = value;
        _updating = true;
        try { _sync[0](value.Scale * 100); _sync[1](value.Offset.X); _sync[2](value.Offset.Y); }
        finally { _updating = false; }
        _apply.IsEnabled = changed && _fields.IsEnabled;
        _apply.Content = Label(!_fields.IsEnabled ? "읽기 전용" : scoped ? "의상에 적용" : "기본값 적용", 14, _apply.IsEnabled ? Paper : Slate);
    }

    public void FramingChanged(Framing mode, bool guides)
    {
        _guide.Content = Line(Icon(guides ? "CheckOn" : "CheckRest", 17), Label("안내선", 14));
        string[] names = ["크게 보기", "전신", "배치"];
        string[] icons = ["Portrait", "FullBody", "Move"];
        for (int i = 0; i < 3; i++)
        {
            bool chosen = i == (int)mode;
            _views[i].Content = Line(Icon(icons[i], 18, !chosen), Label(names[i], 14, chosen ? Ink : Paper));
            _views[i].Background = chosen ? Paper : Brushes.Transparent;
            Describe(_views[i], names[i]);
        }
    }
}
