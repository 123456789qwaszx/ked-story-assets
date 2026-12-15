using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Sa.Core;
using static Sa.App.Silver.SilverUi;

namespace Sa.App.Silver;

internal sealed class MusicBar : Border, IDisposable
{
    private readonly IReadOnlyList<Sound> _tracks;
    private readonly Func<WavInfo, IAudioOutput> _open;
    private readonly TextBlock _title = Label("등록된 음악 없음"), _number = Label("BGM", 12, Slate, false);
    private readonly TextBlock _elapsed = Label("00:00", 13, Ink, false), _length = Label("00:00", 13, Slate, false);
    private readonly Waveform _wave = new() { Studio = true, Height = 44, VerticalAlignment = VerticalAlignment.Center };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Button _play, _repeat, _mute, _pick;
    private readonly SilverSlider _volume = new() { Maximum = 100, Value = 60, Height = 34, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _message = Label("", 13, Slate);
    private CancellationTokenSource? _scan;
    private AudioPreview? _player;
    private WavInfo? _info;
    private bool _loop, _muted;
    private int _index;
    internal Task Scanning { get; private set; } = Task.CompletedTask;
    internal AudioPreview? Player => _player;

    public MusicBar(IReadOnlyList<Sound> tracks, Func<WavInfo, IAudioOutput>? open = null)
    {
        _tracks = tracks;
        _open = open ?? (format => new WaveOutput(format));
        Height = 74;
        Background = Paper;
        Padding = new Thickness(28, 0);
        _play = Press("재생", Icon("PlayRest", 42), () => Run(p => p.Toggle()));
        _pick = Press("음악 선택", Row("*,30", new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
            Children = { _number, _title } }, Icon("Expand", 16)), PickTrack);
        _pick.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        var previous = Press("이전 곡", Icon("PreviousTrack"), () => Select(_index - 1));
        var next = Press("다음 곡", Icon("NextTrack"), () => Select(_index + 1));
        previous.IsEnabled = next.IsEnabled = tracks.Count > 1;
        _repeat = Press("한 곡 반복", Icon("Repeat"), () => { _loop = !_loop; Run(p => p.Loop = _loop); });
        _mute = Press("음소거", Icon("Volume"), () => { _muted = !_muted; SetVolume(); });
        _volume.ValueChanged += (_, _) => { _muted = false; SetVolume(); };
        Describe(_volume, "음량");
        _wave.PointerPressed += (_, e) =>
        {
            if (_wave.Bounds.Width > 0 && e.GetCurrentPoint(_wave).Properties.IsLeftButtonPressed)
                Seek(e.GetPosition(_wave).X / _wave.Bounds.Width);
        };
        _repeat.BorderThickness = new Thickness(0, 0, 0, 3);
        _timer.Tick += (_, _) => Run(p => p.Tick());
        _wave.Margin = new Thickness(8, 0, 16, 0);
        _elapsed.HorizontalAlignment = HorizontalAlignment.Center;
        Child = Row("58,200,40,58,40,62,*,56,46,46,116", Icon("Record", 42), _pick, previous, _play, next,
            _elapsed, new Grid { Children = { _wave, _message } }, _length, _repeat, _mute, _volume);
        if (tracks.Count == 0) Child.IsEnabled = false;
        else Select(0);
    }

    internal void PickTrack()
    {
        if (_tracks.Count > 0) Choose(_pick, _tracks.Select(t => Path.GetFileName(t.Key)), _index, Select);
    }

    internal void Seek(double fraction)
    {
        if (_info != null) Run(p => p.Seek((long)(_info.Frames * Math.Clamp(fraction, 0, 1))));
    }

    private void SetVolume()
    {
        Run(p => p.Volume = _muted ? 0 : _volume.Value / 100);
        _mute.Content = Icon(_muted || _volume.Value == 0 ? "Mute" : "Volume");
        Describe(_mute, _muted ? "음소거 해제" : "음소거");
    }

    private static string Clock(double seconds) => $"{(int)(seconds / 60):00}:{(int)(seconds % 60):00}";

    internal void Select(int index)
    {
        if (_tracks.Count == 0) return;
        bool resume = _player?.Playing == true;
        Release();
        _index = (index + _tracks.Count) % _tracks.Count;
        var track = _tracks[_index];
        _title.Text = Path.GetFileName(track.Key);
        _number.Text = $"BGM    /    {_index + 1:00}";
        _wave.Peaks = [];
        _wave.InvalidateVisual();
        _message.Text = "";
        _message.IsHitTestVisible = false;
        _elapsed.Text = _length.Text = "00:00";
        try
        {
            var wav = new WavPreview(track.File);
            _info = wav.Info;
            _player = new AudioPreview(wav, _open) { Loop = _loop, Volume = _muted ? 0 : _volume.Value / 100 };
            _play.IsEnabled = true;
            _length.Text = Clock(_info.Seconds);
            _scan = new CancellationTokenSource();
            Scanning = Scan(track.File, _scan.Token);
            Run(p => { if (resume) p.Toggle(); });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            _message.Text = e.Message;
            _play.IsEnabled = false;
            _play.Content = Icon("PlayDisabled", 42);
        }
    }

    private async Task Scan(string path, CancellationToken token)
    {
        var status = new TextBlock();
        await MainWindow.DrawPeaks(path, _wave, status, token);
        if (!token.IsCancellationRequested && _wave.Peaks.Length == 0) _message.Text = status.Text;
    }

    private void Run(Action<AudioPreview> action)
    {
        if (_player == null || _info == null) return;
        bool playing = _timer.IsEnabled;
        try { action(_player); }
        catch (Exception e) when (e is IOException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            _player.Stop();
            _message.Text = e.Message;
        }
        if (playing != _player.Playing || !_timer.IsEnabled)
        {
            _timer.IsEnabled = _player.Playing;
            _play.Content = Icon(_player.Playing ? "PauseRest" : "PlayRest", 42);
            Describe(_play, _player.Playing ? "일시 정지" : "재생");
        }
        _repeat.BorderBrush = _loop ? Paint("Yellow") : Paper;
        _wave.Progress = _player.Position / (double)Math.Max(1, _info.Frames);
        _wave.InvalidateVisual();
        _elapsed.Text = Clock(_player.Position / (double)_info.SampleRate);
    }

    public void Dispose() => Release();

    private void Release()
    {
        _timer.Stop();
        _scan?.Cancel();
        _scan?.Dispose();
        _scan = null;
        _player?.Dispose();
        _player = null;
        _info = null;
    }
}
