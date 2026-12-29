using Avalonia.Threading;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private readonly DispatcherTimer _soundTimer = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private AudioPreview? _audio;
    internal Func<WavInfo, IAudioOutput> OpenAudio { get; set; } = format => new WaveOutput(format);

    public void StopPreview() => Listen(player => player.Stop());

    private void ReleaseSound()
    {
        _soundTimer.Stop();
        _audio?.Dispose();
        _audio = null;
    }

    private void PrepareSound(string file)
    {
        try { _audio = new AudioPreview(new WavPreview(file), OpenAudio); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            SetStatus(e.Message);
        }
    }

    private void Listen(Action<AudioPreview> action)
    {
        if (_audio == null) return;
        try
        {
            action(_audio);
            if (_audio.Playing) _soundTimer.Start();
            else _soundTimer.Stop();
            _browser?.UpdateAudio();
        }
        catch (Exception e) when (e is IOException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            _audio.Stop();
            _soundTimer.Stop();
            _browser?.UpdateAudio();
            SetStatus(e.Message);
        }
    }

}