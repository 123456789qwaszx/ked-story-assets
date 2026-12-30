using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;
using static Sa.Core.Tests.OriginFixture;

namespace Sa.App.Tests;

public sealed partial class OriginWindowTests
{
    [Fact]
    public void ShelfConfirmsOnlyTheSelectedFileWithoutCreatingASecondBrowser()
    {
        using Bench bench = new();
        var root = Copy(bench, "original");
        string file = Path.GetFullPath(Night, root);
        string external = FakeProject.AddBytes(bench.Work, "new.png", File.ReadAllBytes(Fixture("Blue.png")));
        var bin = new FakeBin(bench.Work);
        HeadlessUi.Run(() =>
        {
            using var view = AssetsView.ForShelf(root, FakeScripts.Uses(), new FakeOutside { Bin = bin });
            List<string> changes = [];
            view.ShelfChanged += changes.Add;
            var window = new Window { Width = 900, Height = 640, Content = view };
            window.Show();
            void ClickSheet(string name)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                HeadlessUi.Pump(Thumbnails.Pending);
                var button = view.GetVisualDescendants().OfType<Button>().Single(b => b.Name == name);
                Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            try
            {
                HeadlessUi.Pump(view.Matching);
                Assert.False(view.IsVisible);
                Assert.Empty(view.GetVisualDescendants().OfType<ListBox>());
                view.IntakeLocked = true;
                HeadlessUi.Pump(view.ReplaceFromShelf(file, [external]));
                Assert.False(view.HasPendingAction);
                view.InspectShelf(file);
                Assert.True(view.HasPendingAction);
                view.RefreshProject();
                ClickSheet("CloseInspection");
                view.IntakeLocked = false;
                HeadlessUi.Pump(view.ReplaceFromShelf(external, [file]));
                Assert.False(view.IsVisible);
                HeadlessUi.Pump(view.ReplaceFromShelf(file, [external]));
                ClickSheet("CancelReplacement");
                Assert.Empty(changes);
                Assert.Empty(bin.Trashed);
                HeadlessUi.Pump(view.ReplaceFromShelf(file, [external]));
                ClickSheet("ConfirmReplacement");
                Assert.False(view.IsVisible);
                Assert.Equal(file, Assert.Single(changes));
                Assert.Equal(file, Assert.Single(bin.Trashed));
                Assert.Equal(File.ReadAllBytes(external), File.ReadAllBytes(file));
                HeadlessUi.Pump(view.AddFromShelf(IntakeKind.Background, [external]));
                ClickSheet("ConfirmAdd");
                Assert.Equal(2, changes.Count);
                Assert.Equal(2, AssetLibrary.Read(root).Backgrounds.Count);
                Assert.False(view.HasPendingAction);
            }
            finally { window.Close(); }
        });
    }
}
