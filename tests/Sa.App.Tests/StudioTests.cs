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

public sealed class StudioTests
{
    private static void Run(Action<MainWindow, string> test)
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        foreach (var outfit in new[] { "a", "b" })
            for (int i = 1; i <= (outfit == "a" ? 6 : 3); i++)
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
            try { HeadlessUi.Pump(w.Matching); test(w, project); }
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
        w.ChooseStand("a", "03");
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
        w.ChooseStand("a", "03");
        w.ChooseStand("b");
        Layout(w);
        Assert.Equal("03", w.Stand!.Expression);
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "maru   /   의상 b");
        RenderShots.Save(w, "03-Outfit");
        Click(w, "표정");
        w.SetExpressionName("03", "놀람");
        var search = Find<TextBox>(w).Single(t => t.PlaceholderText == "표정 번호 · 이름");
        search.Text = "놀람";
        Layout(w);
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "03  놀람");
        Assert.DoesNotContain(Find<TextBlock>(w), t => t.Text == "01");
        Assert.Contains(Find<TextBlock>(w), t => t.Text == "놀람");
        Click(w, "격자");
        search.Text = "";
        Layout(w);
        w.FlushCharacterEdit();
        Layout(w);
        RenderShots.Save(w, "04-Expressions");
        w.ChooseStand("a", "05");
        w.ChooseStand("b");
        Assert.Equal("01", w.Stand!.Expression);
    });

    [Fact]
    public void 누락된_이미지와_오디오에_다른_파일을_표시하지_않는다() => Run((w, _) =>
    {
        foreach (string path in new[] { "backgrounds/river.png", "audio/steps.wav" })
        {
            w.SelectTab(3);
            Layout(w);
            bool audio = path.EndsWith(".wav");
            if (!audio) RenderShots.Save(w, "05-Check");
            int i = w.FindingViews.ToList().FindIndex(f => f.Title.Contains(audio ? "steps" : "river"));
            Assert.True(i >= 0);
            Assert.DoesNotContain(audio ? "오디오 보기" : "이미지 보기", w.FindingViews[i].Actions);
            w.Act(i, MainWindow.MissingAction);
            Layout(w);
            Assert.Equal(audio ? 2 : 1, w.SelectedTab);
            Assert.Null(audio ? w.SoundKey : w.CurrentPicture);
            Assert.Contains(Find<SelectableTextBlock>(w), t => t.Text == "assets/" + path);
            Assert.Contains(Find<Button>(w), b => Equals(b.Content, "누락 파일 가져오기…"));
            RenderShots.Save(w, audio ? "07-Missing-Audio" : "06-Missing-Image");
        }
    });

    [Fact]
    public void 하위_폴더와_이력_필터_가져오기() => Run((w, project) =>
    {
        w.SelectTab(1);
        Layout(w);
        Click(w, "배경   8");
        RenderShots.Save(w, "08-Browser");
        Click(w, "market");
        string stall = Path.Combine(project, "assets", "backgrounds", "market", "stall.png");
        Assert.Equal(stall, w.CurrentPicture);
        Click(w, "☆ 즐겨찾기");
        Click(w, "←");
        Assert.EndsWith("dune_day.png", w.CurrentPicture);
        Click(w, "→");
        Assert.Equal(stall, w.CurrentPicture);
        RenderShots.Save(w, "09-Folder");
        Click(w, "↑");
        var filter = Find<ComboBox>(w).Single(c => c.Name == "PictureFilter");
        filter.SelectedIndex = 1;
        Assert.Equal(stall, w.CurrentPicture);
        filter.SelectedIndex = 4;
        Assert.NotEqual(stall, w.CurrentPicture);
        filter.SelectedIndex = 3;
        Assert.Equal(stall, w.CurrentPicture);
        w.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        Layout(w);
        Click(w, "← 목록");
        w.DropFiles("그림 배경/market", [Path.Combine(project, "assets", "backgrounds", "tower.png")]);
        Assert.Equal(1, w.IntakeSheet!.PlaceCount);
        RenderShots.Save(w, "10-Import");
        w.ConfirmIntake();
        HeadlessUi.Pump(w.Matching);
        Assert.Equal(Path.Combine(Path.GetDirectoryName(stall)!, "tower.png"), w.CurrentPicture);
        Assert.True(File.Exists(w.CurrentPicture));
    });

    [Fact]
    public void 의상에서_배율과_이모지_조절점은_기본값을_유지한다() => Run((w, project) =>
    {
        w.ChooseStand("b", background: "dune_dusk");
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
        w.TraverseHistory(false);
        Assert.Empty(w.CharacterEditor!.Values.OutfitEmoji);
        Assert.True(w.CharacterEditor.Values.OutfitAnchors["b"].Scale > 0.5);
    });

    [Fact]
    public void 배치_드래그는_좌표로_저장하고_한번에_취소한다() => Run((w, project) =>
    {
        w.ChooseStand(background: "dune_day");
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
        w.FlushCharacterEdit();
        string file = Path.Combine(project, "assets", "portraits", "maru", "character.json");
        var offset = CharacterFile.Read(file).Values.Offset;
        Assert.Equal(38 / pixel, offset.X, 2);
        Assert.Equal(200 + 24 / pixel, offset.Y, 2);
        w.TraverseHistory(false);
        Assert.Equal(new Point2(0, 200), CharacterFile.Read(file).Values.Offset);
        w.PressFit();
        Layout(w);
        RenderShots.Save(w, "11-Placement");
    });
}
