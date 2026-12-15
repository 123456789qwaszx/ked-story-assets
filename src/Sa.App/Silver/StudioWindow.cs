using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Media;
using Avalonia.Styling;
using Sa.Core;
using static Sa.App.Silver.SilverUi;

namespace Sa.App.Silver;

internal sealed class StudioWindow : Window
{
    private readonly Character[] _people;
    private readonly CastSelector _cast;
    private readonly PropertyPanel _panel = new();
    private readonly CharacterStage _stage = new();
    private readonly Viewbox _side, _left;
    private readonly Grid _main = new();
    private readonly Control _header;
    private readonly Button _return;
    private readonly TextBlock _status = Label("", 14, Slate, false);
    private readonly Func<Character, CharacterValues, string?> _apply;
    private readonly Dictionary<(string, string), Placement> _drafts = [];
    private readonly Dictionary<string, (int Outfit, int Pose)> _choice = [];
    private int _index, _outfit, _pose;
    private bool _guides, _focused;
    internal MusicBar Music { get; }
    internal Character Person => _people[_index];
    internal Outfit Outfit => Person.Outfits[_outfit];
    internal Expression Face => Outfit.Expressions[_pose];
    internal Framing Mode => _stage.Mode;
    private CharacterValues Values => Person.File.Values;
    private bool Scoped => Values.AnchorOf(Outfit.Key) != null;
    private (string, string) Target => (Person.Key, Scoped ? Outfit.Key : "");
    private Placement Saved => new(Values.ScaleFor(Outfit.Key), Values.OffsetFor(Outfit.Key));
    internal Placement Current => _drafts.GetValueOrDefault(Target, Saved);

    public StudioWindow(AssetLibrary library, string? person, StandView? stand, IReadOnlyList<Sound> tracks,
        Func<Character, CharacterValues, string?> apply)
    {
        _apply = apply;
        _people = library.Characters.Where(c => c.ExpressionCount > 0).ToArray();
        Title = "Story Assets   ·   Silver Studio";
        Width = 1440;
        Height = 840;
        MinWidth = 980;
        MinHeight = 620;
        Background = Paper;
        RequestedThemeVariant = ThemeVariant.Light;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _cast = new CastSelector(_people, library.Backgrounds);
        _left = new Viewbox { Child = _cast, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        _side = new Viewbox { Child = _panel, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        Music = new MusicBar(tracks);
        Closed += (_, _) => Music.Dispose();
        _header = Header(library.Name, library.Backgrounds.Count > 0, tracks.Count > 0);
        _return = Press("편집 도구 표시 (Esc)", Icon("Visibility", 22, true), ToggleFocus);
        _return.Width = _return.Height = 42;
        _return.Background = Ink;
        _return.Margin = new Thickness(18);
        _return.HorizontalAlignment = HorizontalAlignment.Right;
        _return.VerticalAlignment = VerticalAlignment.Top;
        _return.IsVisible = false;
        _main.Children.AddRange([_stage, _left, _side, _return]);
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(_main, 1);
        Grid.SetRow(Music, 2);
        root.Children.AddRange([_header, _main, Music]);
        Content = root;
        _main.SizeChanged += (_, _) => LayoutPanels();
        KeyDown += (_, e) => { if (e.Key == Key.Escape && _focused) ToggleFocus(); };
        _cast.SceneChanged += _stage.Scene;
        _cast.Selected += Pick;
        _panel.PoseSelected += Pose;
        _panel.OutfitSelected += i => { _outfit = i; Pose(0); };
        _panel.Edited += Edit;
        _panel.Apply += Apply;
        _panel.Reset += () => Edit(Saved);
        _panel.ChangeView += View;
        _panel.ToggleGuides += () => { _guides = !_guides; View(Framing.Placement); };
        _stage.Moved += p => Edit(Current with { Offset = p });
        int start = Math.Max(0, Array.FindIndex(_people, c => c.Key == person));
        int outfit = Math.Max(0, _people[start].Outfits.ToList().FindIndex(o => o.Key == stand?.Outfit));
        int pose = Math.Max(0, _people[start].Outfits[outfit].Expressions.ToList().FindIndex(e => e.Code == stand?.Expression));
        _choice[_people[start].Key] = (outfit, pose);
        Pick(start);
        int bg = library.Backgrounds.ToList().FindIndex(b => b.Key == stand?.Background);
        _cast.SelectScene(Math.Max(0, bg));
        View(Framing.Portrait);
    }

    private Control Header(string project, bool backgrounds, bool music)
    {
        var logo = Line(Icon("Brand", 38), Label("Story Assets", 19));
        var name = Label(project, 14, Slate);
        name.Margin = new Thickness(14, 0, 0, 0);
        var divider = new Border { Height = 20, Background = Paint("Line") };
        var title = Row("184,1,*", logo, divider, name);
        title.SizeChanged += (_, _) => name.IsVisible = divider.IsVisible = title.Bounds.Width >= 278;
        var castLabel = Line(Icon("Character"), Label("인물", 16));
        var person = Press("인물 선택", castLabel, () => _cast.PickCharacter(castLabel));
        person.BorderThickness = new Thickness(0, 0, 0, 4);
        person.BorderBrush = Paint("Yellow");
        var sceneLabel = Line(Icon("Background"), Label("배경", 16, Slate));
        var scene = Press("배경 선택", sceneLabel, () => _cast.PickScene(sceneLabel));
        scene.IsEnabled = backgrounds;
        var sound = Press("음악 선택", Line(Icon("Music"), Label("음악", 16, Slate)), Music.PickTrack);
        sound.IsEnabled = music;
        var focus = Press("집중 보기", Icon("Focus", 22), ToggleFocus);
        var close = Press("편집기로 돌아가기", Icon("Close", 20), Close);
        _status.TextAlignment = TextAlignment.Right;
        var row = Row("*,104,104,104,*,46,42", title, person, scene, sound, _status, focus, close);
        row.Margin = new Thickness(30, 0, 18, 0);
        return new Border { Height = 66, Child = row, BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Paint("Line") };
    }

    private void LayoutPanels()
    {
        double w = _main.Bounds.Width, h = _main.Bounds.Height;
        double pad = Math.Clamp((w - 950) / 12, 16, 54);
        _left.Width = Math.Clamp(w * .19, 180, 238);
        _left.Margin = new Thickness(pad, 0, 0, 0);
        _cast.Height = Math.Clamp((h - 80) * 238 / _left.Width, 426, 625);
        _side.Width = Math.Clamp(w * .27, 265, 350);
        _side.Margin = new Thickness(0, 14, pad, 14);
        _left.IsVisible = !_focused && Mode != Framing.Placement;
        _stage.Margin = !_focused && Mode == Framing.Placement ? new Thickness(0, 0, _side.Width + 2 * pad, 0) : new Thickness(0);
    }

    internal void ToggleFocus()
    {
        _focused = !_focused;
        _header.IsVisible = _side.IsVisible = Music.IsVisible = !_focused;
        _return.IsVisible = _focused;
        View(Mode);
    }

    internal void Pick(int index)
    {
        _index = index;
        var selected = _choice.GetValueOrDefault(Person.Key);
        _outfit = selected.Outfit;
        Pose(selected.Pose);
    }

    internal void Pose(int index)
    {
        _pose = index;
        _choice[Person.Key] = (_outfit, _pose);
        _cast.Select(_index, Face);
        _stage.ShowFace(Face);
        _panel.Populate(Person, Outfit, _pose);
        Sync();
    }

    internal void View(Framing mode)
    {
        _stage.View(mode, _guides, _focused);
        _panel.FramingChanged(mode, _guides);
        LayoutPanels();
    }

    internal void Edit(Placement value)
    {
        if (Person.File.Problem != null) return;
        if (value == Saved) _drafts.Remove(Target);
        else _drafts[Target] = value;
        if (Mode != Framing.Placement) View(Framing.Placement);
        Sync();
    }

    private void Sync()
    {
        _stage.Position(Current);
        _panel.Sync(Current, Current != Saved, Scoped);
        _status.Text = Person.File.Problem != null ? "인물 파일 오류 · 읽기 전용" :
            _drafts.Count > 0 ? "현재 배치만 적용 후 닫기" : "미리보기";
        Describe(_status, Person.File.Problem ?? "배치 적용 시 현재 선택만 저장합니다. 창을 닫으면 나머지 시안은 사라집니다.");
    }

    internal void Apply()
    {
        if (Current == Saved || Person.File.Problem != null) return;
        var values = Values;
        if (Scoped)
        {
            var entries = new Dictionary<string, OutfitAnchor>(values.OutfitAnchors);
            string key = entries.Keys.Last(k => string.Equals(k.Trim(), Outfit.Key, StringComparison.OrdinalIgnoreCase));
            var anchor = entries[key];
            entries[key] = new OutfitAnchor(Current.Scale == Saved.Scale ? anchor.Scale : Current.Scale,
                Current.Offset == Saved.Offset ? anchor.Offset : Current.Offset);
            values = values with { OutfitAnchors = entries };
        }
        else values = values with { Scale = Current.Scale, Offset = Current.Offset };
        var error = _apply(Person, values);
        if (error == null) Close();
        else
        {
            _status.Text = "적용 실패 · " + error;
            Describe(_status, error);
        }
    }
}
