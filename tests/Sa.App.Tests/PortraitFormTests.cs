using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    private static void SaveFaces(MainWindow w)
    {
        Click(w, "SaveFaces");
        HeadlessUi.Pump(w.Editor.Matching);
        Text(w);
        Assert.Null(w.Editor.IntakeSheet);
        Assert.Null(w.Editor.NewCharacterSheet);
    }

    [Fact]
    public void R07_RegisterMatchAndPosition()
    {
        using var bench = new Bench();
        var project = FakeProject.Make(bench.Work);
        var bin = new FakeBin(bench.Work);
        string Input(string name, uint color) =>
            FakeProject.AddBytes(bench.Work, name + ".png", FakePng.Make(300, 600, color));
        var neutral = Input("01", 0x334477FF);
        var smile = Input("02", 0x772266FF);
        var surprise = Input("unknown", 0x339966FF);
        var second = Input("alpha", 0x885566FF);
        var first = Input("zulu", 0x445566FF);
        var dir = Path.Combine(project, "assets/portraits/r07_actor");
        var settings = Path.Combine(dir, "character.json");
        CharacterValues Read() => CharacterFile.Read(settings).Values;
        Show(project, bin, (w, _, _) =>
        {
            w.ChangeMode(true);
            Text(w);
            Click(w, "CompactSection2");
            Click(w, "CompactNewCharacter");
            Assert.False(w.Editor.IsCompact);
            Click(w, "CancelFaces");
            Assert.True(w.Editor.IsCompact);
            Click(w, "CompactNewCharacter");
            Visible<TextBox>(w, "ActorKey").Text = "r07_actor";
            w.Editor.IntakePicker = options =>
            {
                Assert.True(options.AllowMultiple);
                return Task.FromResult<IReadOnlyList<string>>([neutral, smile, surprise]);
            };
            Click(w, "PickFaces");
            Assert.Equal("03", Visible<TextBox>(w, "FaceCode2").Text);
            string[] names = ["기본", "웃음", "놀람"];
            for (int i = 0; i < 3; i++) Visible<TextBox>(w, $"FaceName{i}").Text = names[i];
            SaveFaces(w);
            Assert.Equal("01", w.Editor.Stand!.Expression);
            Assert.Equal(1, Visible<ComboBox>(w, "ViewMode").SelectedIndex);
            Assert.Equal(names, Read().ExpressionNames.OrderBy(p => p.Key).Select(p => p.Value));
            w.ChangeMode(true);
            Text(w);
            Click(w, "CompactOutfit");
            Drop(w, "FaceDropZone", second, first);
            Assert.False(Visible<Button>(w, "SaveFaces").IsEnabled);
            Click(w, "Match03");
            Visible<TextBox>(w, "FaceCode1").Focus();
            Click(w, "Match01");
            Assert.Equal("놀람", Visible<TextBox>(w, "FaceName0").Text);
            SaveFaces(w);
            Assert.Equal("03", w.Editor.Stand!.Expression);
            Assert.Equal("b", w.Editor.Stand.Outfit);
            Assert.Equal(File.ReadAllBytes(second), File.ReadAllBytes(Path.Combine(dir, "b/03.png")));
            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(Path.Combine(dir, "b/01.png")));
            Assert.False(File.Exists(Path.Combine(dir, "b/02.png")));
            w.Editor.ChooseStand("a");
            Assert.Equal("03", w.Editor.Stand.Expression);
            w.Editor.ChooseStand("b");
            Assert.Equal("03", w.Editor.Stand.Expression);
            var common = Read().Offset;
            Click(w, "PlacementFit");
            w.Editor.PressOutfitFollow("b");
            w.Editor.FlushCharacterEdit();
            Text(w);
            var stage = Visible<Canvas>(w, "PlacementStage");
            var from = stage.TranslatePoint(new Point(stage.Width / 2, stage.Height / 2), w)!.Value;
            var to = from + new Vector(35, 10);
            w.MouseDown(from, MouseButton.Left);
            w.MouseMove(to);
            w.MouseUp(to, MouseButton.Left);
            w.Editor.FlushCharacterEdit();
            var anchor = Read().OutfitAnchors["b"];
            Assert.NotEqual(common, anchor.Offset);
            Assert.Equal(common, Read().Offset);
            w.Editor.TraverseHistory(false);
            Assert.Empty(Read().OutfitAnchors);
            w.Editor.TraverseHistory(true);
            Assert.Equal(anchor, Read().OutfitAnchors["b"]);
            w.Editor.SetEditorNumber("자리 x", 32);
            w.Editor.FlushCharacterEdit();
            w.Editor.PressFit();
            Assert.Equal(anchor, Read().OutfitAnchors["b"]);
            Assert.Equal(32, Read().Offset.X);
        });
        Show(project, bin, (w, _, _) =>
        {
            w.Editor.ChooseStand("a", "02");
            w.Editor.ChooseStand("b");
            Assert.Equal("01", w.Editor.Stand!.Expression);
            Assert.Contains("02번이 없습니다", w.Editor.StatusText);
            Assert.Equal(new[] { "놀람", "놀람" }, w.Editor.ExpressionNameTexts("03"));
            Assert.Equal(Read().OutfitAnchors["b"].Offset!.Value.X, w.Editor.OutfitShown("b").X);
        });
    }

    [Fact]
    public void R07_ExcludeDuplicateInvalidAndChangedSource() => Run((w, root, bin) =>
    {
        Select(w, Two);
        var work = Path.GetDirectoryName(root)!;
        var bad = FakeProject.AddBytes(work, "bad.png", [1, 2, 3]);
        var changed = FakeProject.AddBytes(work, "04.png", File.ReadAllBytes(Fixture("Blue.png")));
        var good = FakeProject.AddBytes(work, "03.png", File.ReadAllBytes(Fixture("Red.png")));
        var ledger = File.ReadAllBytes(Path.Combine(root, "ked-sources.json"));
        w.ChangeMode(true);
        Text(w);
        Click(w, "CompactFaces");
        Click(w, "CancelFaces");
        Assert.True(w.Editor.IsCompact);
        Assert.Equal("02", w.Editor.Stand!.Expression);
        Click(w, "CompactFaces");
        Drop(w, "FaceDropZone", good, changed, bad, Fixture("Blue.png"));
        Assert.Equal(IntakeState.Blocked, w.Editor.IntakeSheet!.Rows[2].State);
        Visible<TextBox>(w, "FaceCode3").Text = "03";
        Assert.Equal(IntakeState.Blocked, w.Editor.IntakeSheet.Rows[3].State);
        Visible<TextBox>(w, "FaceCode3").Text = "999";
        Assert.Equal(IntakeState.Blocked, w.Editor.IntakeSheet.Rows[3].State);
        Visible<CheckBox>(w, "Include3").IsChecked = false;
        Visible<TextBox>(w, "FaceName0").Text = "공통 이름";
        Visible<TextBox>(w, "FaceName1").Text = "저장하지 않음";
        File.Copy(good, changed, true);
        SaveFaces(w);
        Assert.Contains("2개 실패", w.Editor.StatusText);
        var actor = AssetLibrary.Read(root).Characters.Single();
        Assert.Equal("공통 이름", actor.File.Values.ExpressionNames["03"]);
        Assert.False(actor.File.Values.ExpressionNames.ContainsKey("04"));
        Assert.Equal(3, actor.ExpressionCount);
        Assert.Equal(ledger, File.ReadAllBytes(Path.Combine(root, "ked-sources.json")));
        Assert.Empty(bin.Trashed);
    }, prepare: root => FakeProject.AddTunedCharacterFile(root, "mina"));

    [Fact]
    public void R07_StaleFormAndLatePicker() => Run((w, root, bin) =>
    {
        var other = FakeProject.Make(Path.GetDirectoryName(root)!, "other");
        w.Editor.StartNewCharacter([Fixture("Red.png")]);
        w.Editor.SetNewCharacter("actor", "a");
        Text(w);
        var stale = Visible<Button>(w, "SaveFaces");
        var pending = new TaskCompletionSource<IReadOnlyList<string>>();
        w.Editor.IntakePicker = _ => pending.Task;
        Click(w, "PickFaces");
        w.Editor.OpenProject(other);
        pending.SetResult([Fixture("Blue.png")]);
        Text(w);
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Null(w.Editor.NewCharacterSheet);
        Assert.Empty(AssetLibrary.Read(other).Characters);
        Assert.Single(AssetLibrary.Read(root).Characters);
        Assert.Empty(bin.Trashed);
    });

    [Fact]
    public void R07_SettingsFailureIsVisible() => Run((w, root, _) =>
    {
        Select(w, Two);
        var actor = AssetLibrary.Read(root).Characters.Single();
        string settings = Path.Combine(actor.Folder, "character.json");
        var before = File.ReadAllBytes(settings);
        var attributes = File.GetAttributes(settings);
        try
        {
            File.SetAttributes(settings, attributes | FileAttributes.ReadOnly);
            w.Editor.DropFiles("옷 a", [Fixture("Blue.png")]);
            Text(w);
            Visible<TextBox>(w, "FaceName0").Text = "저장 실패 시험";
            SaveFaces(w);
            Assert.Contains("설정 저장 실패", w.Editor.StatusText);
            Assert.Equal(before, File.ReadAllBytes(settings));
        }
        finally { File.SetAttributes(settings, attributes); }
    }, prepare: root => FakeProject.AddTunedCharacterFile(root, "mina"));
}
