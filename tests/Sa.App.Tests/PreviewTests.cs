using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class PreviewTests
{
    private sealed class Output : IAudioOutput
    {
        public bool Paused, Disposed;
        public int Finished;
        public List<short[]> Blocks { get; } = [];
        public void Enqueue(short[] samples) => Blocks.Add(samples);
        public bool TryFinish() { if (Finished <= 0) return false; Finished--; return true; }
        public void Pause(bool paused) => Paused = paused;
        public void Dispose() => Disposed = true;
    }

    [Fact]
    public void 재생_일시정지_다시재생_종료()
    {
        using Bench bench = new();
        string file = FakeProject.AddSound(FakeProject.Make(bench.Work), "test", FakeWav.Make(frames: 300, sampleRate: 1000));
        Output device = new();
        using var player = new AudioPreview(new WavPreview(file), _ => device = new Output());
        player.Toggle();
        Assert.Equal(4, device.Blocks.Count);
        player.Toggle();
        Assert.True(device.Paused);
        device.Finished = 4;
        player.Tick();
        Assert.Equal(4, device.Blocks.Count);
        player.Toggle();
        Assert.False(device.Paused);
        Assert.Equal(6, device.Blocks.Count);
        device.Finished = 2;
        player.Tick();
        Assert.False(player.Playing);
        Assert.True(device.Disposed);
        player.Toggle();
        Assert.Equal(4, device.Blocks.Count);
    }
}