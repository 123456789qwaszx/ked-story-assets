using Sa.Core;

namespace Sa.App;

internal interface IAudioOutput : IDisposable
{
    void Enqueue(short[] samples);
    bool TryFinish();
    void Pause(bool paused);
}

/// <summary>화면 타이머가 끝난 블록을 회수한다. 장치로 넘긴 위치와 실제로 끝난 위치를 따로 둔다.</summary>
public sealed class AudioPreview : IDisposable
{
    private readonly WavPreview source;
    private readonly Func<WavInfo, IAudioOutput> open;
    public AudioPreview(string path) : this(new WavPreview(path), info => new WaveOutput(info)) { }
    internal AudioPreview(WavPreview source, Func<WavInfo, IAudioOutput> open)
    {
        this.source = source;
        this.open = open;
    }

    private IAudioOutput? _output;
    private long _cursor;
    private readonly Queue<long> _pending = new();
    private long _finished;
    private double _volume = 0.7;
    public bool Playing { get; private set; }
    public double Duration => source.Info.Seconds;
    public double Position => _finished / (double)source.Info.SampleRate;
    public bool Repeat { get; set; }
    public double Volume
    {
        get => _volume;
        set => _volume = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0;
    }

    // Drop already queued PCM when seeking. A paused preview stays silent.
    public void Seek(double seconds)
    {
        if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        bool resume = Playing;
        Stop();
        var info = source.Info;
        _finished = _cursor = Math.Min(info.Frames - 1,
            (long)Math.Round(Math.Clamp(seconds, 0, Duration) * info.SampleRate));
        if (resume) Toggle();
    }

    public void Toggle()
    {
        _output?.Pause(Playing);
        Playing = !Playing;
        Tick();
    }

    public void Stop()
    {
        Playing = false;
        _output?.Dispose();
        _output = null;
        _pending.Clear();
        _finished = _cursor = 0;
    }

    public void Tick()
    {
        if (!Playing) return;
        var info = source.Info;
        _output ??= open(info);
        while (_pending.Count > 0 && _output.TryFinish()) _finished = _pending.Dequeue();
        while (_pending.Count < 4)
        {
            if (_cursor == info.Frames)
            {
                if (!Repeat) break;
                _cursor = 0;
            }
            int count = (int)Math.Min(info.Frames - _cursor, Math.Max(1, info.SampleRate / 20));
            _output.Enqueue(source.ReadPcm(_cursor, count, Volume));
            _cursor += count;
            _pending.Enqueue(_cursor);
        }
        if (_pending.Count == 0) Stop();
    }

    public void Dispose()
    {
        Stop();
        source.Dispose();
    }
}
