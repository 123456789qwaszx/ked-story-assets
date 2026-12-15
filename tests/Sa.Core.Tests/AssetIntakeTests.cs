namespace Sa.Core.Tests;

/// <summary>
/// 재료 넣기(N2) — 무엇을 어디에 어떤 이름으로 넣는가 · 막는 것 · 같은 이름 · 표정 번호 · 새 인물.
/// 넣은 뒤 다시 훑어 <see cref="AssetLibrary"/>가 읽는지가 끝이다(넣었다고 하면 플레이어도 읽는다). 프로젝트 · 그림 · 소리는 지어낸 것이다.
/// </summary>
public sealed class AssetIntakeTests
{
    // 바깥의 원본 — 프로젝트 밖의 "내려받은 폴더".
    private static string Source(string work, string name, byte[] bytes)
    {
        string folder = Path.Combine(work, "내려받기");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        File.WriteAllBytes(file, bytes);
        return file;
    }

    private static string Png(string work, string name, int width = 192, int height = 108) => Source(work, name, FakePng.Make(width, height));

    [Fact]
    public void 교체_확인_중_원본이_사라지면_기존_파일을_보존한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string old = FakeProject.AddPicture(project, "backgrounds", "dawn");
        string source = Png(bench.Work, "dawn.png");
        var target = IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Background);
        var plan = AssetIntake.Plan(target, [source]).WithReplace(0, true);
        File.Delete(source);
        var bin = new FakeBin(bench.Work);
        Assert.Single(AssetIntake.Apply(plan, bin.AsOutside()).Failed);
        Assert.True(File.Exists(old));
        Assert.Empty(bin.Trashed);
    }

    [Fact]
    public void 배경을_넣으면_그_폴더에_복사되고_다시_훑으면_읽힌다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string source = Png(bench.Work, "market_night.png");

        AssetLibrary library = AssetLibrary.Read(project);
        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(library, IntakeKind.Background), [source]);

        IntakeItem item = Assert.Single(plan.Items);
        Assert.Equal(IntakeState.Add, item.State);
        Assert.Equal("market_night", item.Name);
        Assert.Equal(Path.Combine(project, "assets", "backgrounds", "market_night.png"), item.Destination);
        Assert.Equal("배경으로 넣기 — 1개 중 1개", plan.Title);

        IntakeResult result = AssetIntake.Apply(plan, new FakeBin(bench.Work).AsOutside());

        Assert.Single(result.Placed);
        Assert.Equal("배경 1개를 넣었다", result.Describe("배경"));
        Assert.True(File.Exists(source));   // 원본은 그대로다
        Assert.Equal(["market_night"], AssetLibrary.Read(project).Backgrounds.Select(p => p.Key));
        Assert.Empty(Directory.GetFiles(Path.Combine(project, "assets", "backgrounds"), "*.tmp"));
    }

    [Fact]
    public void PNG가_아니거나_깨졌거나_폴더면_막고_나머지는_넣는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string[] sources =
        [
            Png(bench.Work, "good.png"),
            Source(bench.Work, "photo.jpg", [1, 2, 3]),
            Source(bench.Work, "broken.png", [1, 2, 3]),
            Source(bench.Work, "notes.txt", [1]),
            Path.Combine(bench.Work, "내려받기"),
        ];

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Popup), sources);

        Assert.Equal(
            ["PNG로 읽히지 않는다 — 깨졌다", null, "그림이 아니다 — PNG만 넣는다", "PNG가 아니다 — 플레이어는 PNG만 읽는다", "폴더다 — 파일을 넣는다"],
            plan.Items.Select(i => i.Why));
        Assert.Equal(1, plan.PlaceCount);

        IntakeResult result = AssetIntake.Apply(plan, new FakeBin(bench.Work).AsOutside());
        Assert.Single(result.Placed);
        Assert.Equal(4, result.Failed.Count);
        Assert.StartsWith("팝업 1개를 넣었다 · 4개는 막혔다(broken.png — PNG로 읽히지 않는다", result.Describe("팝업"));
    }

    [Fact]
    public void 빈칸_따옴표는_바꾼_이름을_권하고_고친_이름은_다시_셈한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        // 원본의 이름은 Windows에서도 지을 수 있는 것이어야 한다 — 큰따옴표는 Windows의 파일 이름에 들지 못한다(작은따옴표는 든다).
        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Background), [Png(bench.Work, "old  'well'.png")]);

        Assert.Equal("old_well", plan.Items[0].Name);
        Assert.Equal(IntakeState.Add, plan.Items[0].State);
        Assert.NotNull(plan.Items[0].Note);

        // 사람이 고친 이름 — 빈칸은 막고, 하위 폴더는 이름의 일부, 밖은 막는다.
        Assert.Equal("빈칸 · 따옴표는 대본에 적을 수 없다 — _로 바꾼다", plan.WithName(0, "old well").Items[0].Why);
        Assert.Equal("빈칸 · 따옴표는 대본에 적을 수 없다 — _로 바꾼다", plan.WithName(0, "old\"well").Items[0].Why);
        Assert.EndsWith(Path.Combine("backgrounds", "ep1", "well.png"), plan.WithName(0, "ep1/well").Items[0].Destination);
        Assert.Equal("폴더를 거슬러 오르거나 빈 폴더를 쓸 수 없다", plan.WithName(0, "../escape").Items[0].Why);
        Assert.Equal("이름은 /로 시작하거나 끝나지 않는다", plan.WithName(0, "/abs").Items[0].Why);
        Assert.Equal("파일 이름에 쓸 수 없는 글자가 있다(< > : | ? * \\)", plan.WithName(0, "c:x").Items[0].Why);
        Assert.Equal("이름이 비었다", plan.WithName(0, "").Items[0].Why);
    }

    [Fact]
    public void 같은_이름은_대소문자를_가리지_않고_고르면_옛_것을_휴지통으로_보낸_뒤_바꿔_넣는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string old = FakeProject.AddPicture(project, "backgrounds", "dune_day", 192, 108);
        FakeBin bin = new(bench.Work);

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Background), [Png(bench.Work, "Dune_Day.png", 384, 216)]);

        Assert.Equal(IntakeState.Exists, plan.Items[0].State);
        Assert.Equal(old, plan.Items[0].Existing);
        Assert.Equal(0, plan.PlaceCount);

        // 기본은 건너뛴다.
        IntakeResult skipped = AssetIntake.Apply(plan, bin.AsOutside());
        Assert.Single(skipped.Skipped);
        Assert.Empty(bin.Trashed);

        // 바꿔 넣기 — 옛 것은 휴지통, 새 것이 그 자리에.
        IntakeResult replaced = AssetIntake.Apply(plan.WithReplace(0, true), bin.AsOutside());
        Assert.Single(replaced.Placed);
        Assert.Equal([old], bin.Trashed);
        Picture now = Assert.Single(AssetLibrary.Read(project).Backgrounds);
        Assert.Equal((384, 216), (now.Width, now.Height));
    }

    [Fact]
    public void 휴지통으로_보내지_못하면_바꿔_넣지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string old = FakeProject.AddPicture(project, "backgrounds", "hall", 10, 10);
        FakeBin bin = new(bench.Work) { Problem = "휴지통이 막혔다" };

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Background), [Png(bench.Work, "hall.png", 20, 20)]).WithReplace(0, true);
        IntakeResult result = AssetIntake.Apply(plan, bin.AsOutside());

        Assert.Equal("옛 파일을 휴지통으로 보내지 못해 넣지 않았다 — 휴지통이 막혔다", Assert.Single(result.Failed).Why);
        Assert.Equal(10, AssetLibrary.Read(project).Backgrounds[0].Width);
        Assert.True(File.Exists(old));
    }

    [Fact]
    public void 이_묶음에_같은_이름이_또_있으면_뒤의_것을_막는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        string a = Png(bench.Work, "Hall.png");
        string folder = Path.Combine(bench.Work, "다른 곳");
        Directory.CreateDirectory(folder);
        string b = Path.Combine(folder, "hall.png");
        File.WriteAllBytes(b, FakePng.Make(4, 4));

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Background), [a, b]);

        Assert.Equal(1, plan.PlaceCount);
        Assert.Contains(plan.Items, i => i.Why == "이 묶음에 같은 이름이 또 있다 — 이름을 고친다");
    }

    [Fact]
    public void 소리는_audio_바로_아래에_넣고_플레이어가_못_읽는_WAV는_까닭과_함께_막는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddSound(project, "step");
        string[] sources =
        [
            Source(bench.Work, "door.wav", FakeWav.Make()),
            Source(bench.Work, "Step.wav", FakeWav.Make()),
            Source(bench.Work, "packed.wav", FakeWav.Make(format: 2)),
            Source(bench.Work, "theme.mp3", [1]),
        ];

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Sounds(AssetLibrary.Read(project)), sources);

        Assert.Equal(["door", "packed", "Step", "theme"], plan.Items.Select(i => i.Name));
        Assert.Equal(IntakeState.Add, plan.Items[0].State);
        Assert.Equal(Path.Combine(project, "assets", "audio", "door.wav"), plan.Items[0].Destination);
        Assert.StartsWith("플레이어가 읽지 못하는 WAV다 — ", plan.Items[1].Why);
        Assert.Equal(IntakeState.Exists, plan.Items[2].State);
        Assert.Equal("WAV가 아니다 — 플레이어는 WAV만 읽는다", plan.Items[3].Why);
        Assert.Equal("소리로 넣기 — 4개 중 1개", plan.Title);

        AssetIntake.Apply(plan, new FakeBin(bench.Work).AsOutside());
        Assert.Equal(["audio/door", "audio/step"], AssetLibrary.Read(project).Sounds.Select(s => s.Key));
    }

    [Fact]
    public void 표정은_숫자_이름이면_그_번호_아니면_마지막_번호_다음부터_파일_이름_차례로()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "maru", "a", "01");
        FakeProject.AddExpression(project, "maru", "a", "05");
        Character maru = AssetLibrary.Read(project).Characters[0];

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Outfit(maru, "a"),
            [Png(bench.Work, "smile.png", 166, 184), Png(bench.Work, "7.png", 166, 184), Png(bench.Work, "angry.png", 166, 184), Png(bench.Work, "1.png", 166, 184)]);

        // 파일 이름 차례 — 1 · 7 · angry · smile. 숫자는 그 번호(01은 이미 있다), 아닌 것은 07 다음부터.
        Assert.Equal(["01", "07", "08", "09"], plan.Items.Select(i => i.Name));
        Assert.Equal([IntakeState.Exists, IntakeState.Add, IntakeState.Add, IntakeState.Add], plan.Items.Select(i => i.State));
        Assert.Equal("이름이 번호가 아니라 08번으로", plan.Items[2].Note);
        Assert.Equal("maru의 옷 a로 넣기 — 4개 중 3개", plan.Title);
        Assert.Equal("표정의 이름은 한두 자리 숫자다(01)", plan.WithName(2, "big").Items[2].Why);

        AssetIntake.Apply(plan, new FakeBin(bench.Work).AsOutside());
        Assert.Equal(["01", "05", "07", "08", "09"], AssetLibrary.Read(project).Characters[0].Outfits[0].Expressions.Select(e => e.Code));
    }

    [Fact]
    public void 새_옷은_소문자_폴더로_만들고_다음_옷의_이름은_알파벳_차례다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "maru", "a", "01");
        FakeProject.AddExpression(project, "maru", "c", "01");
        Character maru = AssetLibrary.Read(project).Characters[0];

        Assert.Equal("b", AssetIntake.NextOutfit(maru));

        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Outfit(maru, "B"), [Png(bench.Work, "x.png", 166, 184)]);
        Assert.Equal("01", plan.Items[0].Name);
        Assert.Equal(Path.Combine(maru.Folder, "b", "01.png"), plan.Items[0].Destination);

        AssetIntake.Apply(plan, new FakeBin(bench.Work).AsOutside());
        Assert.Equal(["a", "b", "c"], AssetLibrary.Read(project).Characters[0].Outfits.Select(o => o.Key));
    }

    [Fact]
    public void 이모지_그림을_넣으면_움직임은_Character_Rig에서_붙인다고_적는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        IntakePlan plan = AssetIntake.Plan(IntakeTarget.Pictures(AssetLibrary.Read(project), IntakeKind.Emoji), [Png(bench.Work, "sweat.png", 64, 64)]);

        Assert.Contains("Character Rig", plan.Notice);
        Assert.Null(AssetIntake.Plan(IntakeTarget.Sounds(AssetLibrary.Read(project)), []).Notice);
    }

    [Fact]
    public void 새_인물은_소문자_폴더와_화면_높이에_맞춘_인물_파일로_만든다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        AssetLibrary library = AssetLibrary.Read(project);

        NewCharacterPlan plan = AssetIntake.PlanCharacter(library, "  Kasha ", "a", [Png(bench.Work, "02.png", 1660, 1845), Png(bench.Work, "happy.png", 1660, 1845)]);

        Assert.True(plan.CanCreate);
        Assert.Equal("kasha", plan.Name);
        Assert.Equal(["02", "03"], plan.Pictures.Items.Select(i => i.Name));

        (IntakeResult? pictures, CharacterWrite? file, string? problem) = AssetIntake.CreateCharacter(plan, new FakeBin(bench.Work).AsOutside());

        Assert.Null(problem);
        Assert.Equal(2, pictures!.Placed.Count);
        Assert.Equal(CharacterWriteOutcome.Written, file!.Outcome);

        Character kasha = Assert.Single(AssetLibrary.Read(project).Characters);
        Assert.Equal("kasha", kasha.Key);
        Assert.Equal(["02", "03"], kasha.Outfits[0].Expressions.Select(e => e.Code));
        Assert.True(kasha.File.Exists);
        Assert.Null(kasha.File.Problem);
        Assert.Equal(0.585366, kasha.File.Values.Scale);
        Assert.Equal(new Point2(0, 223.9024), kasha.File.Values.Offset);
        Assert.Null(kasha.File.Values.Emoji);
    }

    [Fact]
    public void 같은_이름의_인물이나_그림이_없으면_새_인물을_만들지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "maru", "a", "01");
        AssetLibrary library = AssetLibrary.Read(project);
        string png = Png(bench.Work, "01.png", 166, 184);

        Assert.Equal("같은 이름의 인물이 있다 — maru", AssetIntake.PlanCharacter(library, "MARU", "a", [png]).Problem);
        Assert.Equal("넣을 표정 그림이 없다 — PNG를 끌어 놓거나 고른다", AssetIntake.PlanCharacter(library, "dain", "a", []).Problem);
        Assert.Equal("인물의 이름이 비었다", AssetIntake.PlanCharacter(library, " ", "a", [png]).Problem);
        Assert.Equal("인물의 이름에 /를 쓸 수 없다", AssetIntake.PlanCharacter(library, "a/b", "a", [png]).Problem);
        Assert.Equal("옷의 이름 — 빈칸 · 따옴표는 대본에 적을 수 없다 — _로 바꾼다", AssetIntake.PlanCharacter(library, "dain", "a b", [png]).Problem);

        (_, _, string? problem) = AssetIntake.CreateCharacter(AssetIntake.PlanCharacter(library, "maru", "a", [png]), new FakeBin(bench.Work).AsOutside());
        Assert.NotNull(problem);
        Assert.Single(AssetLibrary.Read(project).Characters);
    }
}
