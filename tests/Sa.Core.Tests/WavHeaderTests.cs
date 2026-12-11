namespace Sa.Core.Tests;

/// <summary>
/// WAV의 머리를 읽는다 — 소리를 풀지 않는다. 받는 것은 플레이어(런타임 <c>WavReader</c>)와 같아야 한다(docs/PLAN.md §9.1).
/// WAV는 시험 안에서 짓는다(<see cref="FakeWav"/>).
/// </summary>
public sealed class WavHeaderTests
{
    [Theory]
    [InlineData(1, 8)]
    [InlineData(1, 16)]
    [InlineData(1, 24)]
    [InlineData(1, 32)]
    [InlineData(3, 32)]
    public void 플레이어가_받는_형식을_읽는다(int format, int bits)
    {
        WavInfo info = Read(FakeWav.Make(format: format, bits: bits, channels: 2, sampleRate: 44100, frames: 44100));

        Assert.Equal((format, bits, 2, 44100, 44100L), (info.Format, info.Bits, info.Channels, info.SampleRate, info.Frames));
        Assert.Equal(1.0, info.Seconds, 3);
    }

    [Fact]
    public void 넓힌_형식은_그_안의_형식으로_읽는다()
    {
        WavInfo info = Read(FakeWav.Make(format: 3, bits: 32, extensible: true));

        Assert.Equal(WavHeader.FormatFloat, info.Format);
    }

    [Fact]
    public void 사이에_낀_덩어리는_건너뛴다()
    {
        WavInfo info = Read(FakeWav.Make(frames: 2205, sampleRate: 22050, padChunk: true));

        Assert.Equal(2205, info.Frames);
        Assert.Equal("0.1초", info.LengthText);
    }

    [Theory]
    [InlineData(2, 4, "받지 않는 형식이다(형식 2 · 4비트)")]     // 압축된 WAV(ADPCM)
    [InlineData(3, 64, "받지 않는 형식이다(형식 3 · 64비트)")]   // 부동소수 64비트
    [InlineData(1, 12, "받지 않는 형식이다(형식 1 · 12비트)")]
    public void 받지_않는_형식은_까닭을_말한다(int format, int bits, string expected)
        => Assert.StartsWith(expected, Problem(FakeWav.Make(format: format, bits: bits)));

    [Fact]
    public void 넓힌_형식_안의_압축도_받지_않는다()
        => Assert.StartsWith("받지 않는 형식이다(형식 2", Problem(FakeWav.Make(format: 2, bits: 4, extensible: true)));

    [Fact]
    public void 깨진_WAV는_까닭을_말한다()
    {
        Assert.Equal("WAV(RIFF/WAVE)가 아니다", Problem("소리인 척하는 글이다 — 열두 바이트는 넘는다"u8.ToArray()));
        Assert.Equal("소리 덩어리(data)가 없다", Problem(FakeWav.Make(withData: false)));
        Assert.Equal("소리가 비었다(표본이 없다)", Problem(FakeWav.Make(frames: 0)));
        Assert.Equal("채널 0 · 표본 빠르기 22050 — 읽을 수 없다", Problem(FakeWav.Make(channels: 0)));

        byte[] cut = FakeWav.Make()[..30];   // 형식 덩어리의 가운데서 잘렸다
        Assert.Equal("형식 덩어리(fmt)가 짧다", Problem(cut));
    }

    [Fact]
    public void 화면의_글은_길이와_형식이다()
    {
        WavInfo stereo = new(WavHeader.FormatPcm, 16, 2, 44100, 44100 * 63);
        WavInfo mono = new(WavHeader.FormatFloat, 32, 1, 48000, 120000);

        Assert.Equal("1분 03초", stereo.LengthText);
        Assert.Equal("PCM 16비트 · 스테레오 · 44.1kHz", stereo.FormatText);
        Assert.Equal("2.5초", mono.LengthText);
        Assert.Equal("부동소수 32비트 · 모노 · 48kHz", mono.FormatText);
    }

    [Fact]
    public void 없는_파일은_거짓이다()
    {
        using Bench bench = new();

        Assert.False(WavHeader.TryRead(Path.Combine(bench.Work, "없다.wav"), out _, out string? problem));
        Assert.StartsWith("파일을 읽지 못했다", problem);
    }

    private static WavInfo Read(byte[] bytes)
    {
        Assert.True(WavHeader.TryRead(new MemoryStream(bytes), out WavInfo? info, out string? problem), problem);
        return info!;
    }

    private static string Problem(byte[] bytes)
    {
        Assert.False(WavHeader.TryRead(new MemoryStream(bytes), out _, out string? problem));
        return problem!;
    }
}
