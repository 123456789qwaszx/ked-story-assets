using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Sa.Core;

namespace Sa.App;

/// <summary>화면에 붙은 그림만 읽는다. 파일 교체와 요청 크기를 구분하고 같은 요청은 디코딩을 공유한다.</summary>
internal static class Thumbnails
{
    private readonly record struct Key(string File, long Size, long Modified, int Pixels, string? Digest);
    private sealed class Entry
    {
        public Task<Bitmap?> Task { get; set; } = System.Threading.Tasks.Task.FromResult<Bitmap?>(null);
        public volatile int Users;
        public long Access;
        public long Bytes;
    }

    // 캐시와 참조 수는 UI 스레드에서만 만진다. 대기 중 화면에서 사라진 항목은 건너뛴다.
    private static readonly Dictionary<Key, Entry> Cache = [];
    private static readonly SemaphoreSlim Workers = new(3);
    private static long _clock;
    private static long _bytes;
    internal static Task Pending => Task.WhenAll(Cache.Values.Where(e => e.Users > 0).Select(e => e.Task));


    // Every mounted copy (tile, detail, viewer) switches to the inspected bytes together.
    private sealed class ImageGroup
    {
        internal readonly HashSet<Action<string?>> Images = [];
        internal string? Digest;
        internal bool Inspected;
    }

    private static readonly Dictionary<string, ImageGroup> Mounted = new();
    internal static void Verify(string file, string? digest)
    {
        if (!Mounted.TryGetValue(file, out var group)) return;
        group.Inspected = true;
        group.Digest = digest;
        foreach (var update in group.Images.ToArray()) update(digest);
    }

    public static Image Create(string file, double width, double height, int? pixels = null, Action<bool>? ready = null, string? expectedDigest = null)
    {
        Image image = new() { Width = width, Height = height, Stretch = Stretch.Uniform };
        Entry? held = null;
        void Release()
        {
            image.Source = null;
            if (held != null) held.Users--;
            held = null;
        }
        async void Load(string? digest)
        {
            Release();
            FileInfo info = new(file);
            Key key;
            try
            {
                key = new(file, info.Length, info.LastWriteTimeUtc.Ticks, pixels ?? (int)Math.Max(width, height) * 2, digest);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                ready?.Invoke(false);
                return;
            }

            if (!Cache.TryGetValue(key, out Entry? entry))
            {
                entry = new Entry { Users = 1 };
                Cache[key] = entry;
                entry.Task = Decode(key, entry);
            }
            else entry.Users++;
            held = entry;
            entry.Access = ++_clock;
            Bitmap? bitmap = await entry.Task;
            if (bitmap == null && Cache.GetValueOrDefault(key) == entry) Cache.Remove(key);
            if (bitmap != null && entry.Bytes == 0)
            {
                entry.Bytes = 4L * bitmap.PixelSize.Width * bitmap.PixelSize.Height;
                _bytes += entry.Bytes;
            }
            if (held == entry)
            {
                image.Source = bitmap;
                ready?.Invoke(bitmap != null);
            }
            Trim();
        }
        void VerifyImage(string? digest)
        {
            if (expectedDigest != null) return;
            if (digest == null) Release();
            else Load(digest);
        }
        image.AttachedToVisualTree += (_, _) =>
        {
            if (!Mounted.TryGetValue(file, out var group)) Mounted[file] = group = new();
            group.Images.Add(VerifyImage);
            if (expectedDigest != null) Load(expectedDigest);
            else if (group.Inspected) VerifyImage(group.Digest);
            else Load(null);
        };
        image.DetachedFromVisualTree += (_, _) =>
        {
            if (Mounted.TryGetValue(file, out var group) && group.Images.Remove(VerifyImage) && group.Images.Count == 0)
                Mounted.Remove(file);
            Release();
            Trim();
        };
        return image;
    }

    private static void Trim()
    {
        while (_bytes > 64 * 1024 * 1024 || Cache.Count > 192)
        {
            var victim = Cache.Where(p => p.Value.Users == 0 && p.Value.Bytes > 0)
                .MinBy(p => p.Value.Access);
            if (victim.Value is null) break;
            Cache.Remove(victim.Key);
            _bytes -= victim.Value.Bytes;
            victim.Value.Task.Result?.Dispose();
        }
    }

    private static async Task<Bitmap?> Decode(Key key, Entry entry)
    {
        await Workers.WaitAsync().ConfigureAwait(false);
        try
        {
            if (entry.Users == 0) return null;
            return await Task.Run(() =>
            {
                if (!PngHeader.TryReadSize(key.File, out int w, out int h)) return null;
                using FileStream stream = new(key.File, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (key.Digest != null)
                {
                    if (Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(stream)) != key.Digest)
                        return null;
                    stream.Position = 0;
                }
                if (Math.Max(w, h) <= key.Pixels) return new Bitmap(stream);
                return w >= h ? Bitmap.DecodeToWidth(stream, key.Pixels) : Bitmap.DecodeToHeight(stream, key.Pixels);
            }).ConfigureAwait(false);
        }
        catch (Exception) { return null; } // 이미지 디코더별 오류는 뷰어에서 표시한다.
        finally { Workers.Release(); }
    }
}
