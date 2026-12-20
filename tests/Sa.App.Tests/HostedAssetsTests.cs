using Avalonia.Controls;
using Avalonia.VisualTree;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class HostedAssetsTests
{
    [Fact]
    public void 탭의_표정_교체는_붙은_창에서_확인하고_취소한_파일은_건드리지_않는다()
    {
        using Bench bench = new();
        string project = FakeProject.Make(bench.Work);
        FakeProject.AddExpression(project, "mina", "a", "12");
        FakeProject.AddTunedCharacterFile(project, "mina");
        string old = Path.Combine(project, "assets", "portraits", "mina", "a", "12.png");
        var before = File.ReadAllBytes(old);
        var source = Path.Combine(bench.Work, "12.png");
        File.WriteAllBytes(source, FakePng.Make(250, 490));
        var bin = new FakeBin(bench.Work);
        HeadlessUi.Run(() =>
        {
            using var view = AssetsView.ForProject(project, FakeScripts.None, new FakeOutside { Bin = bin });
            var owner = new Window { Content = view, Width = 1280, Height = 720 };
            owner.Show();
            try
            {
                HeadlessUi.Pump(view.Matching);
                view.DropFiles("옷 a", [source]);
                view.SetIntakeReplace(0, true);
                owner.UpdateLayout();
                var cancel = view.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "취소");
                Assert.Same(owner, TopLevel.GetTopLevel(cancel));
                cancel.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                Assert.Null(view.IntakeSheet);
                Assert.Equal(before, File.ReadAllBytes(old));
                Assert.Empty(bin.Trashed);
                view.DropFiles("옷 a", [source]);
                view.SetIntakeReplace(0, true);
                view.ConfirmIntake();
                HeadlessUi.Pump(view.Matching);
                Assert.Equal([old], bin.Trashed);
                Assert.Equal(File.ReadAllBytes(source), File.ReadAllBytes(old));
                Assert.Equal("12", view.Stand!.Expression);
                owner.Content = null;
                File.WriteAllBytes(old, before);
                owner.Content = view;
                HeadlessUi.Pump(view.Matching);
                Assert.Equal("12", view.Stand!.Expression);
                Assert.Equal("mina", view.CharacterDetail!.Key);
            }
            finally { owner.Close(); }
        });
    }
}
