using Sa.Core;

namespace Sa.App;

internal interface IAudioOutput : IDisposable
{
    void Enqueue(short[] samples);
    bool TryFinish();
    void Pause(bool paused);
}

/// <summary>화면 타이머가 끝난 블록을 회수한다. 장치로 넘긴 위치와 실제로 끝난 위치를 따로 둔다.</summary>
internal sealed class AudioPreview(WavPreview source, Func<WavInfo, IAudioOutput> open) : IDisposable
{
    private IAudioOutput? _output;
    private long _cursor;
    private readonly Queue<long> _ends = new();
    public long Position { get; private set; }
    public bool Playing { get; private set; }
    public double Volume { get; set; } = 0.7;
    public bool Loop { get; set; }

    public void Toggle()
    {
        if (Position >= source.Info.Frames) Seek(0);
        if (_output != null) _output.Pause(Playing);
        Playing = !Playing;
        Tick();
    }

    public void Seek(long frame)
    {
        _output?.Dispose();
        _output = null;
        _ends.Clear();
        Position = _cursor = Math.Clamp(frame, 0, source.Info.Frames);
        Tick();
    }

    public void Stop()
    {
        Playing = false;
        Seek(0);
    }

    public void Tick()
    {
        if (!Playing) return;
        var info = source.Info;
        _output ??= open(info);
        while (_ends.Count > 0 && _output.TryFinish()) Position = _ends.Dequeue();
        while (_ends.Count < 4)
        {
            if (_cursor >= info.Frames)
            {
                if (!Loop) break;
                _cursor = 0;
            }
            int count = (int)Math.Min(info.Frames - _cursor, Math.Max(1, info.SampleRate / 20));
            _output.Enqueue(source.ReadPcm(_cursor, count, Volume));
            _cursor += count;
            _ends.Enqueue(_cursor);
        }
        if (_ends.Count == 0) Stop();
    }

    public void Dispose()
    {
        Stop();
        source.Dispose();
    }
}
