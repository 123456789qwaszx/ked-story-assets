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
    public void SeekVolumeAndLoopRespectConsumedFramesAndPause()
    {
        using Bench bench = new();
        var wave = FakeWav.Make(frames: 310, sampleRate: 1000);
        for (int i = 0; i < 310; i++)
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(wave.Length - 620 + i * 2), (short)(i * 4));
        string file = FakeProject.AddSound(FakeProject.Make(bench.Work), "move", wave);
        Output device = new();
        using var player = new AudioPreview(new WavPreview(file), _ => device = new Output());
        Assert.Equal(.31, player.Duration);
        player.Volume = .5;
        player.Toggle();
        Assert.Equal(0, player.Position);
        device.Finished = 2;
        player.Tick();
        Assert.Equal(.1, player.Position);
        var first = device;
        player.Seek(.2);
        Assert.True(first.Disposed);
        Assert.True(player.Playing);
        Assert.Equal(400, device.Blocks[0][0]);
        player.Toggle();
        player.Seek(.26);
        Assert.True(device.Disposed);
        Assert.False(player.Playing);
        player.Repeat = true;
        player.Volume = 2;
        player.Toggle();
        Assert.Equal(1040, device.Blocks[0][0]);
        Assert.Equal(0, device.Blocks[1][0]);
        device.Finished = 2;
        player.Volume = 0;
        player.Tick();
        Assert.Equal(.05, player.Position);
        Assert.All(device.Blocks[^1], sample => Assert.Equal(0, sample));
        player.Stop();
        Assert.True(device.Disposed);
        Assert.Equal(0, player.Position);
        Assert.Equal(wave, File.ReadAllBytes(file));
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
