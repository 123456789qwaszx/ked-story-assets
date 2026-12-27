using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;

namespace Sa.App.Silver;

internal static class SilverUi
{
    private static readonly Uri Source = new("avares://KedStoryAssets/Themes/Silver/Light.axaml");
    private static readonly ResourceDictionary Icons = (ResourceDictionary)new ResourceInclude(Source) { Source = Source }.Loaded;

    public static Image Icon(string key, double size) => new()
    {
        Source = (IImage)Icons["Silver.Light." + key]!, Width = size, Height = size,
        VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };
}
