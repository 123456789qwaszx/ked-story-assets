using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

/// <summary>
/// 인물 탭에서 값 고치기(docs/PLAN.md §6.3 · M2a) — 칸을 고치면 잠깐 뒤 인물 파일에 쓰고, 칸은 다시 짓지 않는다.
/// 프로젝트 · 인물 · 값은 지어낸 것이다(그림 높이 1845는 견본의 그림과 같은 높이일 뿐이다).
/// </summary>
public sealed class CharacterEditTests
{
    [Fact]
    public void 값을_고치면_기다렸다가_인물_파일에_쓴다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SetEditorNumber("배율", 0.6);

                // 잠깐 멈추기 전에는 쓰지 않는다.
                Assert.True(window.Editor.HasPendingEdit);
                Assert.Contains("\"scale\": 0.5,", File.ReadAllText(file));

                window.Editor.FlushCharacterEdit();

                Assert.False(window.Editor.HasPendingEdit);
                Assert.Equal(0.6, CharacterFile.Read(file).Values.Scale);
                Assert.Equal(new Point2(0, 200), CharacterFile.Read(file).Values.Offset);
                Assert.Equal("저장했다 — assets/portraits/mina/character.json", window.Editor.StatusText);
                Assert.Equal(0.6, window.Editor.CharacterEditor!.Values.Scale);

                // 다시 쓴 뒤에도 이어서 고친다(읽은 글이 새것으로 바뀌어 있다 — 바깥의 변경으로 보지 않는다).
                window.Editor.SetEditorNumber("자리 y", 150);
                window.Editor.FlushCharacterEdit();
                Assert.Equal(new Point2(0, 150), CharacterFile.Read(file).Values.Offset);
                Assert.Equal("저장했다 — assets/portraits/mina/character.json", window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 파일이_없던_인물은_새로_만들고_목록과_점검이_따라온다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "sora", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SelectCharacter("sora");
                string before = window.Editor.TabTitles[3];
                Assert.Equal(Severity.Look, window.Editor.CharacterDetail!.Sheet.FileSeverity);

                window.Editor.SetEditorNumber("배율", 0.7);
                window.Editor.FlushCharacterEdit();

                Assert.True(File.Exists(file));
                Assert.Equal(0.7, CharacterFile.Read(file).Values.Scale);
                Assert.Null(window.Editor.CharacterDetail!.Sheet.FileSeverity);
                Assert.Equal("assets/portraits/sora/character.json", window.Editor.CharacterDetail.Sheet.FileLine);
                Assert.NotEqual(before, window.Editor.TabTitles[3]);
                Assert.Equal("sora", window.Editor.CharacterEditor!.Key);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 화면_높이에_맞추기는_배율과_자리_y를_채워_곧_쓴다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "sora", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SelectCharacter("sora");
                Assert.True(window.Editor.CharacterEditor!.CanFit);

                window.Editor.PressFit();

                Assert.False(window.Editor.HasPendingEdit);
                Assert.Equal("{\n  \"format\": \"ked-character/1\",\n  \"scale\": 0.585366,\n  \"offset\": [0, 223.9024]\n}\n", File.ReadAllText(file));
                Assert.Equal("높이 맞춤 · 의상 a · 표정 01 (1845px) · 배율 0.585366 · 위치 Y 223.9024", window.Editor.StatusText);

                RenderShots.Save(window, "character-edit");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 이모지의_자리는_따로_정하면_쓰고_끄면_칸을_걷는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                // 옷이 둘이라 옷마다의 칸도 선다.
                Assert.Contains("옷 b 이모지", window.Editor.CharacterEditor!.Fields);

                window.Editor.SetEditorToggle("이모지", true);
                window.Editor.SetEditorNumber("이모지 y", 810);
                window.Editor.SetEditorToggle("옷 b 이모지", true);
                window.Editor.SetEditorNumber("옷 b 이모지 y", 760);
                window.Editor.FlushCharacterEdit();

                CharacterValues values = CharacterFile.Read(file).Values;
                Assert.Equal(810, values.Emoji!.Value.Y);
                Assert.Equal(760, values.OutfitEmoji["b"].Y);

                window.Editor.SetEditorToggle("이모지", false);
                window.Editor.SetEditorToggle("옷 b 이모지", false);
                window.Editor.FlushCharacterEdit();

                string text = File.ReadAllText(file);
                Assert.DoesNotContain("emoji", text);
                Assert.DoesNotContain("outfits", text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 표정의_이름은_옷이_달라도_같은_번호가_함께_바뀌고_인물_파일에_쓴다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                // mina의 01은 옷 a와 옷 b에 다 있다 — 칸이 둘이다.
                Assert.Equal(new[] { string.Empty, string.Empty }, window.Editor.ExpressionNameTexts("01").ToArray());

                window.Editor.SetExpressionName("01", "웃음");
                Assert.Equal(new[] { "웃음", "웃음" }, window.Editor.ExpressionNameTexts("01").ToArray());

                window.Editor.FlushCharacterEdit();
                Assert.Equal("웃음", CharacterFile.Read(file).Values.ExpressionNames["01"]);
                Assert.Contains("\"expressions\": {\n    \"01\": \"웃음\"\n  }", File.ReadAllText(file));

                window.Editor.SetExpressionName("01", string.Empty);
                window.Editor.FlushCharacterEdit();
                Assert.DoesNotContain("expressions", File.ReadAllText(file));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 맞대기가_끝나_다시_지어도_넣던_값을_잃지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");

        HeadlessUi.Run(() =>
        {
            // 맞대기의 답을 붙잡아 두고 고친다 — 사람이 창을 열자마자(맞대기가 끝나기 전에) 고치는 것처럼.
            // 답을 붙잡지 않으면 가짜는 곧 답해, 고치기 전에 다시 짓기가 끝날 수 있다(CI에서 그렇게 됐다).
            FakeScripts scripts = FakeScripts.None.Hold();
            MainWindow window = new(project, scripts, new FakeOutside());
            window.Show();

            try
            {
                window.Editor.SetEditorNumber("배율", 0.66);
                Assert.True(window.Editor.HasPendingEdit);

                scripts.Release();
                HeadlessUi.Pump(window.Editor.Matching);

                Assert.Equal(0.66, CharacterFile.Read(file).Values.Scale);
                Assert.Equal(0.66, window.Editor.CharacterEditor!.Values.Scale);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 고른_인물을_바꾸면_앞_인물의_고침을_마저_쓴다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SetEditorNumber("자리 x", 12);
                window.Editor.SelectCharacter("sora");

                Assert.False(window.Editor.HasPendingEdit);
                Assert.Equal(new Point2(12, 200), CharacterFile.Read(file).Values.Offset);
                Assert.Equal("sora", window.Editor.CharacterEditor!.Key);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 같은_값으로_돌려놓으면_쓰지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");
        string before = File.ReadAllText(file);

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                string status = window.Editor.StatusText;
                window.Editor.SetEditorNumber("배율", 0.9);
                window.Editor.SetEditorNumber("배율", 0.5);
                window.Editor.FlushCharacterEdit();

                Assert.Equal(before, File.ReadAllText(file));
                Assert.Equal(status, window.Editor.StatusText);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 바깥에서_바뀐_파일은_덮어쓰지_않고_다시_읽는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        string file = Path.Combine(project, "assets", "portraits", "mina", "character.json");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                window.Editor.SetEditorNumber("배율", 0.6);
                File.WriteAllText(file, "{ \"format\": \"ked-character/1\", \"scale\": 0.8 }");
                window.Editor.FlushCharacterEdit();

                Assert.Equal("{ \"format\": \"ked-character/1\", \"scale\": 0.8 }", File.ReadAllText(file));
                Assert.StartsWith("assets/portraits/mina/character.json이 읽은 뒤 바깥에서 바뀌어 쓰지 않았다", window.Editor.StatusText);
                Assert.Equal(0.8, window.Editor.CharacterEditor!.Values.Scale);
                Assert.False(window.Editor.HasPendingEdit);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 깨진_인물_파일은_화면에서_고치지_않는다()
    {
        using Bench bench = new();
        string project = Project(bench.Work);
        FakeProject.AddCharacterFile(project, "mina", "{ 깨진 글");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                CharacterEditorView editor = window.Editor.CharacterEditor!;
                Assert.False(editor.Editable);
                Assert.False(editor.CanFit);
                Assert.Equal(Severity.Wrong, window.Editor.CharacterDetail!.Sheet.FileSeverity);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 표정이_없으면_맞추기를_누를_수_없고_까닭을_적는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddCharacterFile(project, "zeno", "{ \"format\": \"ked-character/1\" }");

        HeadlessUi.Run(() =>
        {
            MainWindow window = Open(project);

            try
            {
                CharacterEditorView editor = window.Editor.CharacterEditor!;
                Assert.Equal("zeno", editor.Key);
                Assert.True(editor.Editable);
                Assert.False(editor.CanFit);
                Assert.StartsWith("표정 PNG를 먼저 가져오세요.", editor.FitTip);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // 창을 띄우고 뒤에서 맞대기가 끝나기를 기다린다 — 끝나면 화면을 다시 짓는다.
    private static MainWindow Open(string project)
    {
        MainWindow window = new(project, FakeScripts.None, new FakeOutside());
        window.Show();
        HeadlessUi.Pump(window.Editor.Matching);
        return window;
    }

    // mina — 옷 둘 · 값을 맞춘 인물(배율 0.5 · 자리 (0, 200)), sora — 옷 하나 · 그림 높이 1845 · 인물 파일이 없다.
    private static string Project(string work)
    {
        string project = FakeProject.Make(work);
        FakeProject.AddExpression(project, "mina", "a", "01");
        FakeProject.AddExpression(project, "mina", "b", "01");
        FakeProject.AddTunedCharacterFile(project, "mina");
        FakeProject.AddExpression(project, "sora", "a", "01", width: 1000, height: 1845);
        return project;
    }
}
