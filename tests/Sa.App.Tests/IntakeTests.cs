using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 넣기와 빼기의 화면(N2 — docs/PLAN.md §8.9) — 탭의 칸에 끌어 놓으면(시험은 <see cref="AssetsView.DropFiles"/>로 흉내 낸다) 넣기 전의 확인이 뜨고,
/// 「새 인물…」이 인물을 만들고, 오른쪽 클릭의 빼기가 대본에게 새로 물어 부르는 곳을 보인 뒤 휴지통으로 보낸다.
/// 휴지통은 가짜(<see cref="FakeBin"/>), 대본은 가짜 <c>st</c>다. 프로젝트 · 그림 · 소리는 지어낸 것이다.
/// </summary>
public sealed class IntakeTests
{
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "a", "02");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddPicture(project, "backgrounds", "field");
        FakeProject.AddPicture(project, "backgrounds", "town/gate");
        FakeProject.AddSound(project, "step");
        return project;
    }

    // 바깥의 원본 — 프로젝트 밖의 "내려받은 폴더".
    private static string Source(string work, string name, byte[] bytes)
    {
        string folder = Path.Combine(work, "내려받기");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        File.WriteAllBytes(file, bytes);
        return file;
    }

    [Fact]
    public void WorkspaceKeepsSharedKeysCreditsAndSelectionAcrossReplacement()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string credits = Path.Combine(project,"ked-sources.json");
        string source = System.Text.Json.JsonSerializer.Serialize(new
        {
            format = "ked-sources/1",
            credits = new[] { "assets/backgrounds/field.png", "assets/portraits/mina" }
                .Select(target => new { target, id = new string('a',64),
                    source = new { title = "예제",creator = "작가",terms = "출처 표시" } })
        });
        File.WriteAllText(credits,source);
        FakeBin bin = new(bench.Work);
        HeadlessUi.Run(() =>
        {
            var w = Open(project,new FakeOutside { Bin = bin });
            try
            {
                var session = Ked.Workspace.WorkspaceWire.NewId();
                w.ChangeMode(true);
                w.ConnectWorkspace(session,project);
                var wire = new Ked.Workspace.WorkspaceWire(session,"assets",project);
                void Focus()
                {
                    var task = wire.Send(wire.Create("focus"));
                    HeadlessUi.Pump(task);
                    Assert.Equal("completed",task.GetAwaiter().GetResult()?.Result);
                }
                Focus();
                Assert.True(w.Editor.OpenAsset("assets/backgrounds/field.png"));
                w.ChangeMode(false);
                w.Editor.DropFiles("그림 배경",[Source(bench.Work,"Field.png",FakePng.Make(400,250))]);
                w.Editor.SetIntakeReplace(0,true);
                w.Editor.ConfirmIntake();
                HeadlessUi.Pump(w.Editor.Matching);
                var field = AssetLibrary.Read(project).Backgrounds.Single(b => b.Key == "field");
                Assert.Equal(400,field.Width);
                Assert.Contains("출처 표시",AssetOrigin.Describe(project,field.File));
                Assert.True(w.Editor.OpenAsset("assets/portraits/mina/a/02.png"));
                w.Editor.DropFiles("옷 a",[Source(bench.Work,"02.png",FakePng.Make(270,540))]);
                w.Editor.SetIntakeReplace(0,true);
                w.Editor.ConfirmIntake();
                HeadlessUi.Pump(w.Editor.Matching);
                w.ChangeMode(true);
                Focus();
                Assert.Equal("02",w.Editor.Stand!.Expression);
                Assert.Equal(2,bin.Trashed.Count);
                Assert.Contains("작가",AssetOrigin.Describe(project,bin.Trashed.Last()));
                Assert.Equal(source,File.ReadAllText(credits));
                RenderShots.Save(w,"W09-expressions");
            }
            finally { w.Close(); }
        });
    }

    private static MainWindow Open(string project, FakeOutside outside, FakeScripts? scripts = null)
    {
        MainWindow window = new(project, scripts ?? FakeScripts.None, outside);
        window.Show();
        HeadlessUi.Pump(window.Editor.Matching);
        return window;
    }

    [Fact]
    public void 그림의_칸에_놓으면_확인이_뜨고_넣으면_다시_훑는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string good = Source(bench.Work, "market night.png", FakePng.Make(192, 108));
        string jpg = Source(bench.Work, "old_well.jpg", [1, 2, 3]);
        string same = Source(bench.Work, "Field.png", FakePng.Make(384, 216));

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside { Bin = new FakeBin(bench.Work) });

            try
            {
                window.Editor.SelectTab(1);
                Assert.Contains("그림 배경", window.Editor.DropZones);
                window.Editor.DropFiles("그림 배경", [good, jpg, same]);

                IntakeSheetView sheet = window.Editor.IntakeSheet!;
                Assert.Equal("배경 가져오기 · 3개 중 1개", sheet.Title);
                Assert.Equal(
                    [("Field", IntakeState.Exists), ("market_night", IntakeState.Add), ("old_well", IntakeState.Blocked)],
                    sheet.Rows.Select(r => (r.Name, r.State)));
                Assert.Equal("PNG가 아니다 — 플레이어는 PNG만 읽는다", sheet.Rows[2].Why);
                RenderShots.Save(window, "intake-sheet");

                // 이름은 그 자리에서 고친다.
                window.Editor.SetIntakeName(1, "bazaar/night");
                Assert.Equal("bazaar/night", window.Editor.IntakeSheet!.Rows[1].Name);

                window.Editor.ConfirmIntake();

                Assert.Null(window.Editor.IntakeSheet);
                Assert.Equal(["bazaar/night", "field", "town/gate"], window.Editor.PictureSections[0].Keys);
                Assert.Equal("배경 1개 가져옴 · 1개 건너뜀 · 1개 실패 (old_well.jpg — PNG가 아니다 — 플레이어는 PNG만 읽는다)", window.Editor.StatusText);
                Assert.True(File.Exists(good));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 같은_이름을_바꿔_넣으면_옛_그림은_휴지통으로_간다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string old = Path.Combine(project, "assets", "backgrounds", "field.png");
        FakeBin bin = new(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside { Bin = bin });

            try
            {
                window.Editor.DropFiles("그림 배경", [Source(bench.Work, "Field.png", FakePng.Make(384, 216))]);
                Assert.Equal(0, window.Editor.IntakeSheet!.PlaceCount);

                window.Editor.SetIntakeReplace(0, true);
                Assert.Equal(1, window.Editor.IntakeSheet!.PlaceCount);
                window.Editor.ConfirmIntake();

                Assert.Equal([old], bin.Trashed);
                Assert.Equal(384, AssetLibrary.Read(project).Backgrounds.Single(p => p.Key == "field").Width);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 소리_탭에_놓으면_audio에_넣는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside());

            try
            {
                window.Editor.SelectTab(2);
                window.Editor.DropFiles("소리", [Source(bench.Work, "door.wav", FakeWav.Make()), Source(bench.Work, "theme.mp3", [1])]);
                Assert.Equal("오디오 가져오기 · 2개 중 1개", window.Editor.IntakeSheet!.Title);

                window.Editor.ConfirmIntake();
                Assert.Equal(["audio/door", "audio/step"], window.Editor.SoundSections[0].Keys);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 옷의_칸에_놓으면_그_옷의_표정이고_새_옷은_이름을_묻는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside());

            try
            {
                Assert.Contains("옷 a", window.Editor.DropZones);
                window.Editor.DropFiles("옷 a", [Source(bench.Work, "smile.png", FakePng.Make(166, 184))]);
                Assert.Equal("mina의 의상 a 가져오기 · 1개 중 1개", window.Editor.IntakeSheet!.Title);
                Assert.Equal("03", window.Editor.IntakeSheet.Rows[0].Name);
                window.Editor.ConfirmIntake();
                Assert.Equal(["01", "02", "03"], window.Editor.CharacterDetail!.Outfits[0].Codes);

                // 새 옷 — 다음 알파벳을 권하고, 고칠 수 있다.
                window.Editor.DropFiles("새 옷", [Source(bench.Work, "1.png", FakePng.Make(166, 184))]);
                Assert.Equal("b", window.Editor.IntakeSheet!.OutfitName);
                window.Editor.SetIntakeOutfit("Winter");
                Assert.Equal("mina의 의상 winter 가져오기 · 1개 중 1개", window.Editor.IntakeSheet!.Title);
                RenderShots.Save(window, "intake-new-outfit");
                window.Editor.ConfirmIntake();

                Assert.Equal("mina", window.Editor.CharacterDetail!.Key);
                Assert.Equal(["옷 a · 표정 3", "옷 winter · 표정 1"], window.Editor.CharacterDetail.Outfits.Select(o => o.Title));

                // 옷의 칸까지 보이게 창을 길게 해서 뽑는다.
                window.Height = 1400;
                RenderShots.Save(window, "characters-intake");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 새_인물을_만들면_인물_파일을_화면_높이에_맞춰_쓰고_그_인물을_고른다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string[] faces = [Source(bench.Work, "01.png", FakePng.Make(166, 1845)), Source(bench.Work, "02.png", FakePng.Make(166, 1845))];

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside());

            try
            {
                window.Editor.StartNewCharacter();
                Assert.False(window.Editor.NewCharacterSheet!.CanCreate);
                Assert.Equal("인물의 이름을 적는다", window.Editor.NewCharacterSheet.Problem);

                window.Editor.SetNewCharacter("Kasha", "a");
                Assert.Equal("넣을 표정 그림이 없다 — PNG를 끌어 놓거나 고른다", window.Editor.NewCharacterSheet!.Problem);

                window.Editor.DropFiles("새 인물", faces);
                Assert.True(window.Editor.NewCharacterSheet!.CanCreate);
                Assert.Equal(["01", "02"], window.Editor.NewCharacterSheet.Rows.Select(r => r.Name));
                RenderShots.Save(window, "intake-new-character");

                // 같은 이름의 인물은 막는다.
                window.Editor.SetNewCharacter("MINA", "a");
                Assert.Equal("같은 이름의 인물이 있다 — mina", window.Editor.NewCharacterSheet!.Problem);
                window.Editor.SetNewCharacter("kasha", "a");

                window.Editor.ConfirmNewCharacter();

                Assert.Null(window.Editor.NewCharacterSheet);
                Assert.Equal(["kasha", "mina"], window.Editor.CharacterKeys);
                Assert.Equal("kasha", window.Editor.CharacterDetail!.Key);
                Assert.StartsWith("인물 생성 · kasha · 표정 2개 가져옴 · 높이 맞춤 완료", window.Editor.StatusText);
                Assert.Equal(0.585366, AssetLibrary.Read(project).Characters[0].File.Values.Scale);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 대본이_부르는_것을_빼려_하면_새로_묻고_어디서_몇_곳인지_보인다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string field = Path.Combine(project, "assets", "backgrounds", "field.png");
        FakeBin bin = new(bench.Work);
        FakeScripts scripts = FakeScripts.Uses();

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside { Bin = bin }, scripts);

            try
            {
                window.Editor.SelectTab(1);
                Assert.Contains(("그림 배경", "field"), window.Editor.Removables);

                // 창을 연 뒤에 대본이 field를 부르게 됐다 — 쥐고 있던 결과가 아니라 새로 물어야 보인다.
                scripts.Answer = ScriptMatch.Of(
                [
                    new ScriptUse("background", "Field", "moon", "game/story/moon/a.yarn", "l1", "bg_spawn"),
                    new ScriptUse("background", "field", "moon", "game/story/moon/b.yarn", "l9", "bg_swap"),
                ], []);
                int asked = scripts.Asked;

                window.Editor.RemoveItem("그림 배경", "field");
                Assert.True(window.Editor.RemovalSheet!.Asking);
                HeadlessUi.Pump(window.Editor.Asking);

                Assert.Equal(asked + 1, scripts.Asked);
                RemovalSheetView sheet = window.Editor.RemovalSheet!;
                Assert.Equal("휴지통으로 — 배경 field", sheet.Title);
                Assert.Equal("assets/backgrounds/field.png", sheet.Place);
                Assert.Equal("대본이 아직 부른다 — 2곳", sheet.Line);
                Assert.Equal(["moon · game/story/moon/a.yarn · 줄 l1 (bg_spawn)", "moon · game/story/moon/b.yarn · 줄 l9 (bg_swap)"], sheet.Uses);
                Assert.Equal("그래도 휴지통으로", sheet.ConfirmText);
                RenderShots.Save(window, "removal-used");

                window.Editor.ConfirmRemoval();

                Assert.Equal([field], bin.Trashed);
                Assert.Equal(["town/gate"], window.Editor.PictureSections[0].Keys);
                Assert.Equal("휴지통으로 보냈다 — assets/backgrounds/field.png", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 확인하는_사이에_파일이_바뀌면_휴지통으로_보내지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string step = FakeProject.AddSound(project, "step");
        FakeBin bin = new(bench.Work);
        HeadlessUi.Run(() =>
        {
            var window = Open(project, new FakeOutside { Bin = bin }, FakeScripts.Uses());
            try
            {
                window.Editor.RemoveItem("소리", "audio/step");
                HeadlessUi.Pump(window.Editor.Asking);
                File.WriteAllBytes(step, FakeWav.Make(frames: 8000));
                window.Editor.ConfirmRemoval();
                Assert.True(File.Exists(step));
                Assert.Empty(bin.Trashed);
                Assert.Contains("다시 확인", window.Editor.StatusText);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void 조회한_뒤에도_휴지통에_보내지_못하면_그대로_둔다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string step = Path.Combine(project, "assets", "audio", "step.wav");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside(), FakeScripts.Uses());   // 휴지통이 없는 바깥

            try
            {
                window.Editor.RemoveItem("소리", "audio/step");
                HeadlessUi.Pump(window.Editor.Asking);

                Assert.Equal("대본이 부르지 않는다", window.Editor.RemovalSheet!.Line);
                Assert.Equal("휴지통으로", window.Editor.RemovalSheet.ConfirmText);

                window.Editor.ConfirmRemoval();

                Assert.True(File.Exists(step));
                Assert.Equal("휴지통으로 보내지 못해 그대로 두었다 — assets/audio/step.wav: 가짜 바깥에 휴지통이 없다", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 표정_옷_인물도_뺀다_옷과_인물은_폴더째()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddExpression(project, "mina", "b", "01");
        FakeProject.AddExpression(project, "sora", "a", "01");
        FakeBin bin = new(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project, new FakeOutside { Bin = bin }, FakeScripts.Uses(new ScriptUse("face", "2", "moon", "game/story/moon/a.yarn", "l3", "face", "mina", "a")));

            try
            {
                Assert.Contains(("표정", "a/02"), window.Editor.Removables);
                Assert.Contains(("옷", "b"), window.Editor.Removables);
                Assert.Contains(("인물", "mina"), window.Editor.Removables);

                window.Editor.RemoveItem("표정", "a/02");
                HeadlessUi.Pump(window.Editor.Asking);
                Assert.Equal("대본이 아직 부른다 — 1곳", window.Editor.RemovalSheet!.Line);
                window.Editor.CloseSheet();

                window.Editor.RemoveItem("옷", "b");
                HeadlessUi.Pump(window.Editor.Asking);
                Assert.Equal("휴지통으로 — 옷 mina/b — 표정 1개", window.Editor.RemovalSheet!.Title);
                window.Editor.ConfirmRemoval();
                Assert.Equal(["옷 a · 표정 2"], window.Editor.CharacterDetail!.Outfits.Select(o => o.Title));

                window.Editor.RemoveItem("인물", "mina");
                HeadlessUi.Pump(window.Editor.Asking);
                Assert.Equal("대본이 아직 부른다 — 1곳", window.Editor.RemovalSheet!.Line);
                window.Editor.ConfirmRemoval();

                Assert.Equal(["sora"], window.Editor.CharacterKeys);
                Assert.Equal(2, bin.Trashed.Count);
                Assert.False(Directory.Exists(Path.Combine(project, "assets", "portraits", "mina")));
            }
            finally
            {
                window.Close();
            }
        });
    }
}
