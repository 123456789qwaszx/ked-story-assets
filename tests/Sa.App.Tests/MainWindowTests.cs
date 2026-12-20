using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 창은 프로젝트의 재료를 보이고 점검한다 — 인물 · 그림 · 점검 세 탭. 읽기만 한다.
/// 프로젝트는 지어낸 폴더다(인물과 그림의 이름도 지어낸 것이다). <c>SA_RENDER_DIR</c>이 있으면 장면을 그림으로 낸다.
/// </summary>
public sealed class MainWindowTests
{
    [Fact]
    public void 연_프로젝트가_없으면_무엇을_할지_말한다()
    {
        HeadlessUi.Run(() =>
        {
            MainWindow window = new(null);
            window.Show();

            try
            {
                Assert.Equal("Story Assets", window.Title);
                Assert.Empty(window.Editor.TabTitles);
                Assert.Empty(window.Editor.CharacterKeys);
                Assert.Null(window.Editor.CharacterDetail);

                RenderShots.Save(window, "no-project");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 프로젝트가_아닌_폴더를_열면_까닭을_말하고_그대로다()
    {
        using Bench bench = new();
        string project = Sample(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                window.Editor.OpenProject(bench.Work);

                Assert.Contains("프로젝트가 아니다", window.Editor.StatusText);
                Assert.Equal("Story Assets — 지어낸 작품", window.Title);
                Assert.Equal(new[] { "mina", "sora" }, window.Editor.CharacterKeys.ToArray());
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 프로젝트_안의_아무_자리를_넘겨도_그_프로젝트가_열리고_인물이_보인다()
    {
        using Bench bench = new();
        string project = Sample(bench.Work);

        HeadlessUi.Run(() =>
        {
            // 런처는 프로젝트 폴더를 넘기지만, 그 안의 파일을 넘겨도 열린다.
            MainWindow window = new(Path.Combine(project, "assets", "portraits", "mina", "a", "01.png"), FakeScripts.None);
            window.Show();

            try
            {
                Assert.Equal("Story Assets — 지어낸 작품", window.Title);
                Assert.Equal(new[] { "인물 2", "그림 4", "오디오 1", "점검 5" }, window.Editor.TabTitles.ToArray());
                Assert.Contains("인물 2", window.Editor.StatusText);

                // 첫 인물이 골라져 있다.
                CharacterDetailView mina = Assert.IsType<CharacterDetailView>(window.Editor.CharacterDetail);
                Assert.Equal("mina", mina.Key);
                Assert.Equal("옷 2 · 표정 4", mina.Sheet.Summary);
                CharacterEditorView editor = Assert.IsType<CharacterEditorView>(window.Editor.CharacterEditor);
                Assert.Equal(0.5, editor.Values.Scale);
                Assert.Equal(new Point2(0, 200), editor.Values.Offset);
                Assert.Null(mina.Sheet.FileSeverity);
                Assert.Equal(new[] { "옷 a · 표정 3", "옷 b · 표정 1" }, mina.Outfits.Select(outfit => outfit.Title).ToArray());
                Assert.Equal(new[] { "01", "02", "05" }, mina.Outfits[0].Codes.ToArray());

                RenderShots.Save(window, "characters");

                // 값을 맞추지 않은 인물을 고르면 그 형편이 보인다.
                window.Editor.SelectCharacter("sora");
                CharacterDetailView sora = Assert.IsType<CharacterDetailView>(window.Editor.CharacterDetail);
                Assert.Equal("sora", sora.Key);
                Assert.Equal(Severity.Look, sora.Sheet.FileSeverity);
                Assert.Contains("인물 파일이 없다", sora.Sheet.FileLine);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 그림_탭은_종류마다_이름을_보이고_빈_종류도_칸이_있다()
    {
        using Bench bench = new();
        string project = Sample(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                window.Editor.SelectTab(1);

                Assert.Equal(new[] { "배경 2", "컷인 판 1", "팝업 0", "이모지 1" }, window.Editor.PictureSections.Select(section => section.Title).ToArray());
                Assert.Equal(new[] { "harbor_day", "town/night" }, window.Editor.PictureSections[0].Keys.ToArray());
                Assert.Empty(window.Editor.PictureSections[2].Keys);

                RenderShots.Save(window, "pictures");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 소리_탭은_소리마다_이름_길이_형식을_보인다()
    {
        using Bench bench = new();
        string project = Sample(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                window.Editor.SelectTab(2);

                SoundSectionView section = Assert.Single(window.Editor.SoundSections);
                Assert.Equal("오디오 1", section.Title);
                Assert.Equal(new[] { "audio/harbor_theme" }, section.Keys.ToArray());

                RenderShots.Save(window, "sounds");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 점검_탭은_걸린_것을_무게와_함께_적는다()
    {
        using Bench bench = new();
        string project = Sample(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                window.Editor.SelectTab(3);

                Assert.Equal("오류 3 · 경고 2 · 정보 0", window.Editor.CheckSummary);
                Assert.Equal(new[] { "오류", "오류", "오류", "경고", "경고" }, window.Editor.FindingViews.Select(view => view.Severity).ToArray());
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "오디오 wind.wav" && view.Why.Contains("받지 않는 형식이다"));
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "파일 harbor.jpg" && view.Where == "assets/backgrounds/harbor.jpg");
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "이모지 이미지 drop");
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "인물 mina · 옷 a" && view.Where == "대부분 166×184 · 05는 166×190");
                Assert.Contains(window.Editor.FindingViews, view => view.Title == "인물 sora" && view.Why.Contains("인물 설정 파일 없음"));

                RenderShots.Save(window, "check");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 걸린_것이_없으면_그렇다고_말한다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddTunedCharacterFile(project, "mina");

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                Assert.Equal(new[] { "인물 1", "그림 0", "오디오 0", "점검" }, window.Editor.TabTitles.ToArray());
                Assert.Equal("오류 0 · 경고 0 · 정보 0", window.Editor.CheckSummary);
                Assert.Empty(window.Editor.FindingViews);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 폴더가_바뀐_뒤_다시_읽으면_새_재료가_보이고_고른_탭과_인물은_그대로다()
    {
        using Bench bench = new();
        string project = Sample(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                window.Editor.SelectCharacter("sora");
                FakeProject.AddExpression(project, "zeno", "a", "01");
                FakeProject.AddTunedCharacterFile(project, "sora");

                window.Editor.Reload();

                Assert.Equal(new[] { "mina", "sora", "zeno" }, window.Editor.CharacterKeys.ToArray());
                Assert.Equal("sora", window.Editor.CharacterDetail?.Key);
                Assert.Null(window.Editor.CharacterDetail?.Sheet.FileSeverity);
                Assert.Equal("인물 3", window.Editor.TabTitles[0]);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 재료_폴더가_없는_프로젝트는_그렇다고_알린다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);

        HeadlessUi.Run(() =>
        {
            MainWindow window = new(project, FakeScripts.None);
            window.Show();

            try
            {
                Assert.Contains("assets/ 폴더가 없다", window.Editor.StatusText);
                Assert.Empty(window.Editor.CharacterKeys);
                Assert.Null(window.Editor.CharacterDetail);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // 지어낸 작품 — 값을 맞춘 인물 하나(표정 하나의 크기가 다르다) · 맞추지 않은 인물 하나 · 그림 넷 · 읽지 못하는 파일 하나 · 그림이 없는 이모지 하나 ·
    // 소리 하나 · 플레이어가 받지 않는 WAV 하나.
    private static string Sample(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "a", "02");
        FakeProject.AddExpression(project, "mina", "a", "05", width: 166, height: 190);
        FakeProject.AddExpression(project, "mina", "b", "01");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddExpression(project, "sora", "a", "01");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "harbor_day");
        FakeProject.AddPicture(project, AssetProject.BackgroundsFolder, "town/night");
        FakeProject.AddPicture(project, AssetProject.CutInPanelsFolder, "panel_wave", width: 120, height: 200);
        FakeProject.AddPicture(project, AssetProject.EmojisFolder, "spark", width: 64, height: 64);
        FakeProject.AddEmojiMotions(project, "spark", "drop");
        FakeProject.AddFile(project, "assets/backgrounds/harbor.jpg", "jpg인 척");
        FakeProject.AddSound(project, "harbor_theme", FakeWav.Make(bits: 16, channels: 2, sampleRate: 44100, frames: 44100 * 3));
        FakeProject.AddSound(project, "wind", FakeWav.Make(format: 2, bits: 4));
        return project;
    }
}
