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
    private int _pending;
    public bool Playing { get; private set; }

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
        _pending = 0;
        _cursor = 0;
    }

    public void Tick()
    {
        if (!Playing) return;
        var info = source.Info;
        _output ??= open(info);
        while (_pending > 0 && _output.TryFinish()) _pending--;
        while (_pending < 4 && _cursor < info.Frames)
        {
            int count = (int)Math.Min(info.Frames - _cursor, Math.Max(1, info.SampleRate / 20));
            _output.Enqueue(source.ReadPcm(_cursor, count, 0.7));
            _cursor += count;
            _pending++;
        }
        if (_pending == 0) Stop();
    }

    public void Dispose()
    {
        Stop();
        source.Dispose();
    }
}
