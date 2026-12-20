using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class EditorTests
{
    private static void Run(Action<MainWindow, string> test, int expressions = 6)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        foreach (var outfit in new[] { "a", "b" })
            for (int i = 1; i <= (outfit == "a" ? expressions : 3); i++)
                FakeProject.AddExpression(project, "maru", outfit, $"{i:00}", 166, 184);
        FakeProject.AddExpression(project, "sera", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "maru");
        foreach (string key in new[] { "dune_day", "dune_dusk", "dune_night", "market/stall", "inn_room", "oasis", "tower", "ruins" })
            FakeProject.AddPicture(project, "backgrounds", key);
        FakeProject.AddSound(project, "waves");
        Directory.CreateDirectory(Path.Combine(project, "stories", "morning", "staging"));
        var scripts = FakeScripts.Uses(
            new("face", "03", "morning", "arrival.yarn", "m_003", "face", "maru", "b"),
            new("background", "market/stall", "morning", "arrival.yarn", "m_002", "bg_spawn"),
            new("background", "river", "morning", "arrival.yarn", "m_004", "bg_spawn"),
            new("sfx", "audio/steps", "morning", "arrival.yarn", "m_005", "sfx"));
        HeadlessUi.Run(() =>
        {
            MainWindow w = new(project, scripts, new FakeOutside());
            w.Show();
            try { HeadlessUi.Pump(w.Editor.Matching); test(w, project); }
            finally { w.Close(); }
        });
    }

    private static IEnumerable<T> Find<T>(MainWindow w) where T : Control =>
        w.GetVisualDescendants().OfType<T>().Where(c => c.IsEffectivelyVisible);

    private static void Layout(MainWindow w)
    {
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
    }

    private static void Click(MainWindow w, string text)
    {
        Find<Button>(w).First(b => Equals(b.Content, text)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Layout(w);
    }

    [Fact]
    public void 인물과_의상은_같은_행과_열에서_배율과_위치를_편집한다() => Run((w, _) =>
    {
        Point[] Positions() => Find<NumericUpDown>(w)
            .Where(b => b.Tag is string field && !field.Contains("이모지"))
            .Select(b => b.TranslatePoint(default, w)!.Value).ToArray();
        Layout(w);
        var positions = Positions();
        Assert.Equal(3, positions.Length);
        Assert.All(positions, p => Assert.Equal(positions[0].X, p.X));
        w.Editor.ChooseStand("b");
        Layout(w);
        Assert.Equal(positions, Positions());
    });

    [Fact]
    public void 격자는_표정이_많으면_스크롤하고_검색하면_캔버스에_공간을_돌려준다() => Run((w, _) =>
    {
        double Height() => Find<ImageViewer>(w).Single().GetVisualDescendants().OfType<Canvas>().First().Bounds.Height;
        w.Editor.ChooseStand("b", "03");
        Layout(w);
        double row = Height();
        Click(w, "격자");
        Assert.InRange(Height(), row - 8, row + 8);
        w.Editor.ChooseStand("a");
        Layout(w);
        var full = Height();
        Assert.True(full > 120 && full < row - 40);
        var search = Find<TextBox>(w).Single(t => t.PlaceholderText == "표정 번호 · 이름");
        search.Text = "03";
        Layout(w);
        Assert.InRange(Height(), row - 8, row + 8);
        search.Text = "없음";
        Layout(w);
        Assert.True(Height() > row);
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "일치하는 표정이 없습니다.");
        Assert.Equal("03", w.Editor.Stand!.Expression);
    }, expressions: 30);

    [Fact]
    public void 작은_창에서도_비교와_속성_편집_공간이_남는다() => Run((w, _) =>
    {
        Size Area() => Find<ImageViewer>(w).Single().GetVisualDescendants().OfType<Canvas>().First().Bounds.Size;
        Assert.Contains(Find<TextBox>(w), t => t.PlaceholderText == "인물 검색");
        Assert.Contains(Find<Button>(w), b => Equals(b.Content, "실행 취소"));
        RenderShots.Save(w, "01-Characters");
        w.Width = 780;
        w.Height = 540;
        Layout(w);
        Click(w, "기준 지정");
        w.Editor.ChooseStand("a", "03");
        Layout(w);
        Assert.True(Area().Width >= 480 && Area().Height >= 120, Area().ToString());
        RenderShots.Save(w, "02-Compare-780");
        Click(w, "속성");
        Assert.True(Area().Width >= 390 && Area().Height >= 120, Area().ToString());
        Assert.Contains(Find<Button>(w), b => Equals(b.Content, "이름 편집"));
        w.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
        Layout(w);
        Assert.True(Area().Width > 680);
        w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Layout(w);
        Assert.True(Area().Width < 480);
    });

    [Fact]
    public void 의상_전환과_표정_검색은_선택한_번호를_유지한다() => Run((w, _) =>
    {
        w.Editor.ChooseStand("a", "03");
        w.Editor.ChooseStand("b");
        Layout(w);
        Assert.Equal("03", w.Editor.Stand!.Expression);
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "maru   /   의상 b");
        RenderShots.Save(w, "03-Outfit");
        Click(w, "표정");
        w.Editor.SetExpressionName("03", "놀람");
        var search = Find<TextBox>(w).Single(t => t.PlaceholderText == "표정 번호 · 이름");
        search.Text = "놀람";
        Layout(w);
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "03  놀람");
        Assert.DoesNotContain(Find<TextBlock>(w), t => t.Text == "01");
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "놀람");
        Click(w, "격자");
        search.Text = "";
        Layout(w);
        w.Editor.FlushCharacterEdit();
        Layout(w);
        RenderShots.Save(w, "04-Expressions");
        w.Editor.ChooseStand("a", "05");
        w.Editor.ChooseStand("b");
        Assert.Equal("01", w.Editor.Stand!.Expression);
    });

    [Fact]
    public void 누락된_이미지와_오디오에_다른_파일을_표시하지_않는다() => Run((w, _) =>
    {
        foreach (string path in new[] { "backgrounds/river.png", "audio/steps.wav" })
        {
            w.Editor.SelectTab(3);
            Layout(w);
            bool audio = path.EndsWith(".wav");
            if (!audio) RenderShots.Save(w, "05-Check");
            int i = w.Editor.FindingViews.ToList().FindIndex(f => f.Title.Contains(audio ? "steps" : "river"));
            Assert.True(i >= 0);
            Assert.DoesNotContain(audio ? "오디오 보기" : "이미지 보기", w.Editor.FindingViews[i].Actions);
            w.Editor.Act(i, AssetsView.MissingAction);
            Layout(w);
            Assert.Equal(audio ? 2 : 1, w.Editor.SelectedTab);
            Assert.Null(audio ? w.Editor.SoundKey : w.Editor.CurrentPicture);
            Assert.Contains(Find<SelectableTextBlock>(w), t => t.Text == "assets/" + path);
            Assert.Contains(Find<Button>(w), b => Equals(b.Content, "누락 파일 가져오기…"));
            RenderShots.Save(w, audio ? "07-Missing-Audio" : "06-Missing-Image");
        }
    });

    [Fact]
    public void 하위_폴더와_이력_필터_가져오기() => Run((w, project) =>
    {
        w.Editor.SelectTab(1);
        Layout(w);
        Click(w, "배경   8");
        RenderShots.Save(w, "08-Browser");
        Click(w, "market");
        string stall = Path.Combine(project, "assets", "backgrounds", "market", "stall.png");
        Assert.Equal(stall, w.Editor.CurrentPicture);
        Click(w, "☆ 즐겨찾기");
        Click(w, "←");
        Assert.EndsWith("dune_day.png", w.Editor.CurrentPicture);
        Click(w, "→");
        Assert.Equal(stall, w.Editor.CurrentPicture);
        RenderShots.Save(w, "09-Folder");
        Click(w, "↑");
        var filter = Find<ComboBox>(w).Single(c => c.Name == "PictureFilter");
        filter.SelectedIndex = 1;
        Assert.Equal(stall, w.Editor.CurrentPicture);
        filter.SelectedIndex = 4;
        Assert.NotEqual(stall, w.Editor.CurrentPicture);
        filter.SelectedIndex = 3;
        Assert.Equal(stall, w.Editor.CurrentPicture);
        w.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        Layout(w);
        Click(w, "← 목록");
        w.Editor.DropFiles("그림 배경/market", [Path.Combine(project, "assets", "backgrounds", "tower.png")]);
        Assert.Equal(1, w.Editor.IntakeSheet!.PlaceCount);
        RenderShots.Save(w, "10-Import");
        w.Editor.ConfirmIntake();
        HeadlessUi.Pump(w.Editor.Matching);
        Assert.Equal(Path.Combine(Path.GetDirectoryName(stall)!, "tower.png"), w.Editor.CurrentPicture);
        Assert.True(File.Exists(w.Editor.CurrentPicture));
    });

    [Fact]
    public void 의상에서_배율과_이모지_조절점은_기본값을_유지한다() => Run((w, project) =>
    {
        w.Editor.ChooseStand("b", background: "dune_dusk");
        Find<ComboBox>(w).Single(c => c.Name == "ViewMode").SelectedIndex = 1;
        Layout(w);
        void Drag(string name, Vector delta)
        {
            var grip = Find<Border>(w).Single(c => c.Name == name);
            var from = grip.TranslatePoint(new Point(8, 8), w)!.Value;
            w.MouseDown(from, MouseButton.Left);
            w.MouseMove(from + delta);
            w.MouseUp(from + delta, MouseButton.Left);
            Layout(w);
        }
        Drag("ScaleGrip", new Vector(0, -18));
        Drag("EmojiGrip", new Vector(26, -12));
        var values = CharacterFile.Read(Path.Combine(project, "assets", "portraits", "maru", "character.json")).Values;
        Assert.Equal(0.5, values.Scale);
        Assert.Null(values.Emoji);
        Assert.True(values.OutfitAnchors["b"].Scale > 0.5);
        Assert.True(values.OutfitEmoji["b"].X > 0);
        w.Editor.TraverseHistory(false);
        Assert.Empty(w.Editor.CharacterEditor!.Values.OutfitEmoji);
        Assert.True(w.Editor.CharacterEditor.Values.OutfitAnchors["b"].Scale > 0.5);
    });

    [Fact]
    public void 배치_드래그는_좌표로_저장하고_한번에_취소한다() => Run((w, project) =>
    {
        w.Editor.ChooseStand(background: "dune_day");
        Find<ComboBox>(w).Single(c => c.Items.Contains("배치 보기")).SelectedIndex = 1;
        Layout(w);
        var stage = Find<Canvas>(w).Single(c => c.Name == "PlacementStage");
        Assert.True(stage.Bounds.Width > 400);
        double pixel = stage.Width / 1920;
        var from = stage.TranslatePoint(new Point(stage.Width / 2, stage.Height / 2), w)!.Value;
        var to = from + new Vector(38, -24);
        w.MouseDown(from, MouseButton.Left);
        w.MouseMove(to);
        w.MouseUp(to, MouseButton.Left);
        w.Editor.FlushCharacterEdit();
        string file = Path.Combine(project, "assets", "portraits", "maru", "character.json");
        var offset = CharacterFile.Read(file).Values.Offset;
        Assert.Equal(38 / pixel, offset.X, 2);
        Assert.Equal(200 + 24 / pixel, offset.Y, 2);
        w.Editor.TraverseHistory(false);
        Assert.Equal(new Point2(0, 200), CharacterFile.Read(file).Values.Offset);
        w.Editor.PressFit();
        Layout(w);
        RenderShots.Save(w, "11-Placement");
    });

    [Fact]
    public void 높이_맞춤_뒤_기준점을_켜도_표시와_저장값이_같다() => Run((w, project) =>
    {
        Find<ComboBox>(w).Single(c => c.Name == "ViewMode").SelectedIndex = 1;
        Layout(w);
        var stage = Find<Canvas>(w).Single(c => c.Name == "PlacementStage");
        var grip = Find<Border>(w).Single(c => c.Name == "EmojiGrip");
        double Y() => 1080 - (Canvas.GetTop(grip) + grip.Height / 2) * 1920 / stage.Width;
        w.Editor.PressFit();
        Layout(w);
        Assert.Equal(810, Y(), 3);
        w.Editor.SetEditorToggle("이모지", true);
        Layout(w);
        Assert.Equal(810, Y(), 3);
        w.Editor.FlushCharacterEdit();
        var file = Path.Combine(project, "assets", "portraits", "maru", "character.json");
        Assert.Equal(new Point2(0, 810), CharacterFile.Read(file).Values.Emoji);
        w.Editor.SetEditorNumber("이모지 x", 51);
        w.Editor.SetEditorNumber("배율", 0.75);
        w.Editor.ChooseStand("b");
        w.Editor.SetEditorToggle("옷 b 이모지", true);
        w.Editor.FlushCharacterEdit();
        Assert.Equal(new Point2(51, 810), CharacterFile.Read(file).Values.OutfitEmoji["b"]);
        w.Editor.SetEditorToggle("옷 b 이모지", false);
        w.Editor.SetEditorToggle("이모지", false);
        w.Editor.SetEditorNumber("옷 b 배율", 2);
        Assert.Equal(276, Y(), 3);
        w.Editor.SetEditorToggle("옷 b 이모지", true);
        w.Editor.FlushCharacterEdit();
        var values = CharacterFile.Read(file).Values;
        Assert.Null(values.Emoji);
        Assert.Equal(new Point2(0, 276), values.OutfitEmoji["b"]);
    });
}
