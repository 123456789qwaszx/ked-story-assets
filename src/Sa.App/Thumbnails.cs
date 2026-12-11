using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Sa.App;

/// <summary>
/// 작은 그림 — 이 툴이 그리는 그림은 이것뿐이다. 무대(인물이 어떻게 서는가)는 그리지 않는다 — 그것은 플레이어가 보인다.
///
/// 그림은 뒤에서 읽는다. 큰 초상(높이 2000px쯤)이 수십 장인 인물을 골라도 창이 멈추지 않는다.
/// 읽지 못한 그림은 빈 칸으로 남는다 — 까닭은 점검이 말한다.
/// </summary>
internal static class Thumbnails
{
    private static readonly Lock Gate = new();
    private static Task _pending = Task.CompletedTask;

    /// <summary>뒤에서 읽고 있는 그림이 모두 끝나는 때 — 화면을 그림으로 뽑는 시험이 기다린다.</summary>
    public static Task Pending
    {
        get
        {
            lock (Gate)
            {
                return _pending;
            }
        }
    }

    /// <summary>그 파일의 작은 그림이 들어갈 칸. 칸은 바로 돌려주고, 그림은 읽히는 대로 채운다.</summary>
    public static Image Create(string file, double width, double height)
    {
        Image image = new() { Width = width, Height = height, Stretch = Stretch.Uniform };

        // 선명하게 보이도록 칸의 두 배로 읽는다.
        int pixels = (int)Math.Max(width, height) * 2;

        Task load = Task.Run(() =>
        {
            try
            {
                using FileStream stream = File.OpenRead(file);
                Bitmap bitmap = Bitmap.DecodeToWidth(stream, pixels);
                Dispatcher.UIThread.Post(() => image.Source = bitmap);
            }
            catch (Exception)
            {
                // 그림으로 읽지 못했다 — 빈 칸으로 둔다.
            }
        });

        lock (Gate)
        {
            // 다 끝난 것은 잇지 않는다 — 창을 오래 써도 사슬이 길어지지 않게.
            _pending = _pending.IsCompleted ? load : Task.WhenAll(_pending, load);
        }

        return image;
    }
}
