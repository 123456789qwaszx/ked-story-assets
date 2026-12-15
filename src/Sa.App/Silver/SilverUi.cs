using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Sa.Core;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System.Runtime.InteropServices;

namespace Sa.App.Silver;

internal static class SilverUi
{
    private static ResourceDictionary Read(string key)
    {
        var uri = new Uri($"avares://KedStoryAssets/Themes/Silver/{key}.axaml");
        return (ResourceDictionary)new ResourceInclude(uri) { Source = uri }.Loaded;
    }

    private static readonly ResourceDictionary Light = Read("Light"), Dark = Read("Dark");
    public static IImage Art(string key, bool dark = false) =>
        (IImage)(dark ? Dark["Silver.Dark." + key] : Light["Silver.Light." + key])!;

    public static Image Icon(string key, double size = 20, bool dark = false) => new()
    {
        Source = Art(key, dark), Width = size, Height = size,
        VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false
    };
    public static TextBlock Label(string text, double size = 15, IBrush? color = null, bool bold = true) => new()
    {
        Text = text, FontSize = size, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
        Foreground = color ?? SilverStyle.Text, VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1
    };

    public static Grid Row(string widths, params Control[] parts)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions(widths) };
        for (int i = 0; i < parts.Length; ++i)
        {
            Grid.SetColumn(parts[i], i);
            row.Children.Add(parts[i]);
        }
        return row;
    }

    public static StackPanel Line(params Control[] parts)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in parts) line.Children.Add(part);
        return line;
    }

    public static Button Press(string title, Control child, Action run)
    {
        var button = new Button
        {
            Content = child, Padding = new Thickness(0), BorderThickness = new Thickness(0),
            MinHeight = 0, MinWidth = 0, CornerRadius = new CornerRadius(0), Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        Describe(button, title);
        button.Click += (_, _) => run();
        return button;
    }

    public static void Describe(Control control, string title)
    {
        ToolTip.SetTip(control, title);
        AutomationProperties.SetName(control, title);
    }

    // 상단 실루엣의 무게중심을 찾는다. 제한된 줄만 읽고 실제 배치와 저장값에는 관여하지 않는다.
    internal static double Center(Image image)
    {
        if (image.Source is not Bitmap bitmap ||
            (bitmap.Format != PixelFormat.Rgba8888 && bitmap.Format != PixelFormat.Bgra8888)) return .5;
        int width = bitmap.PixelSize.Width, height = Math.Max(1, bitmap.PixelSize.Height / 5);
        byte[] row = new byte[width * 4];
        var pin = GCHandle.Alloc(row, GCHandleType.Pinned);
        try
        {
            double sum = 0, n = 0;
            for (int y = 0; y < height; y += Math.Max(1, height / 32))
            {
                bitmap.CopyPixels(new PixelRect(0, y, width, 1), pin.AddrOfPinnedObject(), row.Length, row.Length);
                for (int x = 0; x < width; x++)
                {
                    if (row[x * 4 + 3] < 128) continue;
                    sum += x + .5;
                    ++n;
                }
            }
            return n > 0 ? sum / (width * n) : .5;
        }
        catch (NotSupportedException) { return .5; }
        finally { pin.Free(); }
    }

    public static Grid Crop(Expression face, int w, int h)
    {
        Image? photo = null;
        photo = Thumbnails.Create(face.File, w, h, 640, ok =>
        {
            if (ok && photo != null)
                Canvas.SetLeft(photo, Math.Clamp(w * .50 - photo.Width * Center(photo), Math.Min(0, w - photo.Width), 0));
        });
        double scale = Math.Max((double)w / face.Width, h * 3.7 / face.Height);
        photo.Width = scale * face.Width;
        photo.Height = scale * face.Height;
        var tile = new Canvas { Width = w, Height = h, Background = SilverStyle.PortraitTile, ClipToBounds = true };
        Canvas.SetLeft(photo, (w - photo.Width) / 2);
        Canvas.SetTop(photo, -photo.Height * 0.015);
        tile.Children.Add(photo);
        return new Grid { Width = w, Height = h, Children = { tile } };
    }
}
