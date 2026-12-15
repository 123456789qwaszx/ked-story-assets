using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace Sa.App.Tests;

public sealed class SilverThemeTests
{
    private static ResourceInclude Read(string name)
    {
        var source = new Uri($"avares://KedStoryAssets/Themes/Silver/{name}.axaml");
        return new ResourceInclude(source) { Source = source };
    }

    [Fact]
    public void 두_색상의_그림_키와_크기가_같고_리소스를_따로_읽을_수_있다() => HeadlessUi.Run(() =>
    {
        var light = (ResourceDictionary)Read("Light").Loaded;
        var dark = (ResourceDictionary)Read("Dark").Loaded;
        Assert.Equal(light.Count, dark.Count);
        Assert.NotEmpty(light.Keys);
        foreach (var key in light.Keys.Cast<string>())
        {
            var a = Assert.IsType<DrawingImage>(light[key]);
            var b = Assert.IsType<DrawingImage>(dark[key.Replace("Silver.Light.", "Silver.Dark.")]);
            Assert.True(a.Size.Width > 0 && a.Size.Height > 0, key);
            Assert.Equal(a.Size, b.Size);
        }
        Assert.Equal(new Size(24, 24), Assert.IsType<DrawingImage>(light["Silver.Light.Music"]).Size);
    });
}
