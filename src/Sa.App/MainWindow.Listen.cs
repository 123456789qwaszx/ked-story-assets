using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private readonly DispatcherTimer _soundTimer = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private AudioPreview? _audio;
    internal Func<WavInfo, IAudioOutput> OpenAudio { get; set; } = format => new WaveOutput(format);
    private CancellationTokenSource? _scan;
    private Action? _updateTime, _refreshSounds;
    private double _volume = 0.7;
    private bool _loop;
    private ContentControl _soundDetail = new(), _soundUses = new();
    private Action<bool>? _highlightSound;
    internal string? SoundKey { get; private set; }
    internal Task Scanning { get; private set; } = Task.CompletedTask;

    private void ReleaseSound()
    {
        _soundTimer.Stop();
        _scan?.Cancel();
        _scan?.Dispose();
        _scan = null;
        _audio?.Dispose();
        _audio = null;
        _updateTime = null;
    }

    private void Listen(Action<AudioPreview> action)
    {
        if (_audio == null) return;
        try
        {
            action(_audio);
            if (_audio.Playing) _soundTimer.Start();
            else _soundTimer.Stop();
            _updateTime?.Invoke();
        }
        catch (Exception e) when (e is IOException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            _audio.Stop();
            _soundTimer.Stop();
            _updateTime?.Invoke();
            SetStatus(e.Message);
        }
    }

    private void HighlightSound(bool reveal = true) => _highlightSound?.Invoke(reveal);

    private ContentControl? _soundOrigin;

    internal void SelectSound(string? key, bool reveal = true)
    {
        if (_library?.Sounds.FirstOrDefault(s => s.Key == key) is not { } sound) return;
        if (SoundKey == key && _audio != null)
        {
            if (_soundOrigin != null) _soundOrigin.Content = OriginInfo(sound.File);
            HighlightSound(reveal);
            return;
        }
        ReleaseSound();
        SoundKey = key;
        HighlightSound(reveal);
        WavPreview source;
        try { source = new WavPreview(sound.File); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _soundDetail.Content = Hint(e.Message);
            return;
        }
        var info = source.Info;
        _audio = new AudioPreview(source, OpenAudio) { Volume = _volume, Loop = _loop };
        var wave = new Waveform { Height = 148 };
        var message = Hint("파형을 읽고 있습니다…");
        var time = Caption("");
        var play = ActionButton("재생", () => Listen(p => p.Toggle()));
        play.Width = 84;
        play.Background = Active;
        var stop = ActionButton("정지", () => Listen(p => p.Stop()));
        var loop = new CheckBox { Content = "반복", IsChecked = _loop };
        loop.IsCheckedChanged += (_, _) => Listen(p => p.Loop = _loop = loop.IsChecked == true);
        var volume = new Slider { Minimum = 0, Maximum = 100, Value = _volume * 100, Width = 114 };
        var percent = Hint($"{_volume:P0}");
        percent.VerticalAlignment = VerticalAlignment.Center;
        loop.MinWidth = 70;
        volume.ValueChanged += (_, _) =>
        {
            Listen(p => p.Volume = _volume = volume.Value / 100);
            percent.Text = $"{_volume:P0}";
        };
        var seek = new Slider { Minimum = 0, Maximum = info.Frames };
        bool setting = false;
        seek.ValueChanged += (_, _) => { if (!setting) Listen(p => p.Seek((long)seek.Value)); };
        wave.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(wave).Properties.IsLeftButtonPressed && wave.Bounds.Width > 0)
                seek.Value = e.GetPosition(wave).X / wave.Bounds.Width * info.Frames;
        };
        static string Clock(double seconds) => $"{(int)(seconds / 60):00}:{seconds % 60:00.0}";
        _updateTime = () =>
        {
            if (_audio == null) return;
            setting = true;
            seek.Value = _audio.Position;
            setting = false;
            wave.Progress = _audio.Position / (double)info.Frames;
            wave.InvalidateVisual();
            time.Text = $"{Clock(_audio.Position / (double)info.SampleRate)}   /   {Clock(info.Seconds)}";
            if (IsCompact) _browser?.UpdateAudio();
            play.Content = _audio.Playing ? "일시 정지" : "재생";
        };
        _updateTime();
        var replace = ReplaceButton("음원 교체…", "ReplaceSound");
        replace.IsEnabled = CanReplace(sound.File);
        wave.Name = "SoundDrop";
        ReplacementDrop(wave, sound.File);
        _soundOrigin = new ContentControl { Content = OriginInfo(sound.File) };
        _soundUses = new ContentControl { Content = ReferenceList(AssetRemoval.ForSound(sound)) };
        _soundDetail.Content = new StackPanel { Spacing = 8, Children =
        {
            Columns("*,Auto", Caption(sound.Key, 18), replace), Hint($"{info.FormatText}   ·   {FileSize(sound.File)}"),
            _soundOrigin, wave, seek, Columns("*,Auto", message, time),
            Tools(play, stop, loop, Caption("음량"), volume, percent),
            Caption("대본 사용처"), _soundUses, Hint(AssetProject.Relative(_library.Project, sound.File))
        }};
        _scan = new CancellationTokenSource();
        Scanning = DrawPeaks(sound.File, wave, message, _scan.Token);
    }

    internal static async Task DrawPeaks(string file, Waveform wave, TextBlock message, CancellationToken token)
    {
        try
        {
            var peaks = await Task.Run(() =>
            {
                using var source = new WavPreview(file);
                return source.Peaks(token);
            }, token);
            if (token.IsCancellationRequested) return;
            wave.Peaks = peaks;
            wave.InvalidateVisual();
            message.Text = "파형을 클릭해 이동";
        }
        catch (OperationCanceledException) { }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            if (!token.IsCancellationRequested) message.Text = e.Message;
        }
    }
}
