using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 창이 대본과 맞댄다 — 뒤에서 <c>st</c>에게 묻고(가짜), 답이 오면 점검과 그림 · 소리 탭을 다시 짓는다. 맞대지 못하면 그 까닭을 점검 탭에 한 줄로.
/// 프로젝트 · 대본이 부르는 것은 지어낸 것이다.
/// </summary>
public sealed class ScriptMatchWindowTests
{
    private const string Scene = "game/story/moon/moon_01.yarn";

    [Fact]
    public void 맞대는_동안은_그렇다고_말하고_답이_오면_점검을_다시_짓는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeScripts scripts = FakeScripts.Uses([.. Uses(), Use("background", "dune_day", "mn01_007")]).Hold();

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, scripts);
            window.Show();

            try
            {
                // 창은 막히지 않는다 — 폴더만 보는 점검으로 먼저 선다.
                Assert.Equal(ScriptMatch.MatchingText, window.Editor.MatchText);
                Assert.Equal("오류 0 · 경고 0 · 정보 0", window.Editor.CheckSummary);

                scripts.Release();
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.StartsWith("대본 참조", window.Editor.MatchText);
                Assert.Equal("오류 1 · 경고 0 · 정보 1", window.Editor.CheckSummary);
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "배경 dune_day" && view.Where == $"{Scene} · 줄 mn01_007");
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "오디오 audio/spare_theme" && view.Why == "대본 사용처 없음");
                Assert.Equal(new[] { "인물 1", "그림 2", "오디오 2", "점검 1" }, window.Editor.TabTitles.ToArray());

                window.Editor.SelectTab(3);
                RenderShots.Save(window, "check-matched");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 맞댄_뒤의_그림_소리_탭은_쓰는_이야기를_보이고_소리를_부르는_커맨드로_묶는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeScripts scripts = FakeScripts.Uses(Uses());

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, scripts);
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.Equal(new[] { "사용처 · moon" }, window.Editor.PictureSections[0].Stories.ToArray());
                Assert.Equal(new[] { "사용처 · moon" }, window.Editor.PictureSections[1].Stories.ToArray());   // 줄에 딸리지 않은 부름도 센다

                Assert.Equal(
                    new[] { "배경 음악 1", "효과음 0", "목소리 0", "미사용 오디오 1" },
                    window.Editor.SoundSections.Select(section => section.Title).ToArray());
                Assert.Equal(new[] { "audio/night_theme" }, window.Editor.SoundSections[0].Keys.ToArray());
                Assert.Equal(new[] { "사용처 · moon" }, window.Editor.SoundSections[0].Stories.ToArray());

                window.Editor.SelectTab(2);
                RenderShots.Save(window, "sounds-matched");
                window.Editor.SelectTab(1);
                RenderShots.Save(window, "pictures-matched");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 맞대지_못하면_까닭을_한_줄로_보이고_폴더만_보는_점검은_그대로다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg");
        FakeScripts scripts = new(ScriptMatch.Failed("st가 assets를 모른다 — Story Tools 0.2.4 이상이 있어야 한다(런처에서 새 판을 받는다)"));

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, scripts);
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.Equal("대본 검사 실패 · st가 assets를 모른다 — Story Tools 0.2.4 이상이 있어야 한다(런처에서 새 판을 받는다). 프로젝트 폴더만 검사했습니다.", window.Editor.MatchText);
                Assert.Equal("오류 1 · 경고 0 · 정보 0", window.Editor.CheckSummary);
                Assert.Equal("파일 harbor.jpg", Assert.Single(window.Editor.FindingViews).Title);

                // 쓰는 이야기는 보이지 않고, 소리는 한 묶음이다.
                Assert.All(window.Editor.PictureSections[0].Stories, story => Assert.Equal(string.Empty, story));
                Assert.Equal("오디오 2", Assert.Single(window.Editor.SoundSections).Title);

                window.Editor.SelectTab(3);
                RenderShots.Save(window, "check-no-st");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 배경의_이름을_바꾸면_두_줄이_뜨고_되돌리면_사라진다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeScripts scripts = FakeScripts.Uses(Uses());
        string named = Path.Combine(project, "assets", "backgrounds", "night_lane.png");
        string renamed = Path.Combine(project, "assets", "backgrounds", "night_lane_old.png");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, scripts);
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);
                Assert.DoesNotContain(window.Editor.FindingViews, view => view.Title.StartsWith("배경", StringComparison.Ordinal));

                // 창으로 돌아온다 — 바뀐 것을 보고 다시 훑고 다시 맞댄다.
                File.Move(named, renamed);
                window.Editor.ReloadIfChanged();
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.Contains(window.Editor.FindingViews, view => view.Title == "배경 night_lane" && view.Severity == "오류" && view.Why.Contains("이미지 파일 누락"));
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "배경 night_lane_old" && view.Severity == "정보" && view.Why == "대본 사용처 없음");

                File.Move(renamed, named);
                window.Editor.ReloadIfChanged();
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.DoesNotContain(window.Editor.FindingViews, view => view.Title.StartsWith("배경", StringComparison.Ordinal));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 대본이_바뀌면_다시_묻고_바뀐_것이_없으면_묻지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeScripts scripts = FakeScripts.Uses(Uses());

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, scripts);
            window.Show();

            try
            {
                HeadlessUi.Pump(window.Editor.Matching);
                Assert.Equal(1, scripts.Asked);

                window.Editor.ReloadIfChanged();
                HeadlessUi.Pump(window.Editor.Matching);
                Assert.Equal(1, scripts.Asked);

                // 대본이 새 배경을 부른다 — 이 툴은 대본을 읽지 않고, 바뀌었으니 st에게 다시 묻는다.
                scripts.Answer = ScriptMatch.Of([.. Uses(), Use("background", "harbor", "mn02_001")], []);
                FakeProject.AddFile(project, "game/story/moon/moon_02.yarn", "title: Moon_02\n---\n===\n");
                window.Editor.ReloadIfChanged();
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.Equal(2, scripts.Asked);
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "배경 harbor");
            }
            finally
            {
                window.Close();
            }
        });
    }

    // 지어낸 작품 — 인물 하나 · 배경 하나 · 컷인 판 하나 · 소리 둘(하나는 대본이 부르지 않는다). 대본 파일은 표식을 보려고 둔 것이다.
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "hana", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "hana");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "night_lane");
        FakeProject.AddPicture(project, AssetProject.CutInPanelsFolder, "panel_rain");
        FakeProject.AddSound(project, "night_theme", FakeWav.Make(bits: 16, channels: 2, sampleRate: 44100, frames: 44100 * 24));
        FakeProject.AddSound(project, "spare_theme");
        FakeProject.AddFile(project, Scene, "title: Moon_01\n---\n===\n");
        return project;
    }

    // 이 작품의 대본이 부르는 것 — spare_theme만 빠졌다. 컷인 판은 줄에 딸리지 않은 커맨드가 부른다.
    private static ScriptUse[] Uses() =>
    [
        Use("background", "night_lane", "mn01_001"),
        Use("character", "hana", "mn01_001"),
        Use("face", "01", "mn01_002", character: "hana", pose: "a"),
        Use("bgm", "audio/night_theme", "mn01_001"),
        Use("cutin_panel", "panel_rain", null),
    ];

    private static ScriptUse Use(string catalog, string name, string? line, string? character = null, string? pose = null)
        => new(catalog, name, "moon", Scene, line, catalog, character, pose);
}
