namespace Sa.Core.Tests;

public sealed class WavPreviewTests
{
    [Theory]
    [InlineData(1, 8)]
    [InlineData(1, 16)]
    [InlineData(1, 24)]
    [InlineData(1, 32)]
    [InlineData(3, 32)]
    public void 표본_변환과_다른_채널의_최댓값(int format, int bits)
    {
        using Bench bench = new();
        var wav = FakeWav.Make(format, bits, channels: 2, frames: 2, extensible: true, padChunk: true);
        if (bits == 8) wav.AsSpan(wav.Length - 4).Fill(128);
        if (format == 3) BitConverter.GetBytes(-1f).CopyTo(wav, wav.Length - 4);
        else wav[^1] = (byte)(bits == 8 ? 0 : 128);
        string file = FakeProject.AddSound(FakeProject.Make(bench.Work), "voice", wav);
        using var source = new WavPreview(file);
        Assert.Equal(new float[] { 0, 1 }, source.Peaks());
        Assert.Equal(new short[] { 0, -16384 }, source.ReadPcm(1, 100, 0.5));
        Assert.Empty(source.ReadPcm(2, 1, 1));
        Assert.Throws<OperationCanceledException>(() => source.Peaks(new CancellationToken(true)));
    }
}
