using System.Runtime.InteropServices;
using Sa.Core;

namespace Sa.App;

/// <summary>Windows 기본 출력 장치. 드라이버가 돌려준 헤더만 해제하며 시스템 볼륨은 바꾸지 않는다.</summary>
internal sealed class WaveOutput : IAudioOutput
{
    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct Format
    {
        public ushort Tag, Channels;
        public int Rate, BytesPerSecond;
        public ushort Align, Bits, Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        public IntPtr Data;
        public int Length, Recorded;
        public IntPtr User;
        public int Flags, Loops;
        public IntPtr Next, Reserved;
    }

    private static readonly int Size = Marshal.SizeOf<Header>();
    private readonly Queue<IntPtr> _queued = new();
    private IntPtr _device;

    public WaveOutput(WavInfo info)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("WAV 재생은 Windows에서 지원합니다.");
        if (info.Channels > 2 || info.SampleRate > 384000)
            throw new NotSupportedException("미리 듣기는 모노 또는 스테레오, 최대 384 kHz까지 지원합니다.");
        var format = new Format { Tag = 1, Rate = info.SampleRate, Channels = (ushort)info.Channels,
            Align = (ushort)(2 * info.Channels), Bits = 16, BytesPerSecond = info.SampleRate * info.Channels * 2 };
        Check(waveOutOpen(out _device, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0));
    }

    private static void Check(int code)
    {
        if (code != 0) throw new IOException($"Windows 소리 장치 오류 {code}");
    }

    public void Enqueue(short[] samples)
    {
        var block = Marshal.AllocHGlobal(Size + samples.Length * 2);
        var header = new Header { Data = block + Size, Length = samples.Length * 2 };
        Marshal.Copy(samples, 0, header.Data, samples.Length);
        Marshal.StructureToPtr(header, block, false);
        int code = waveOutPrepareHeader(_device, block, Size);
        if (code != 0)
        {
            Marshal.FreeHGlobal(block);
            Check(code);
        }
        _queued.Enqueue(block);
        Check(waveOutWrite(_device, block, Size));
    }

    public void Pause(bool paused) => Check(paused ? waveOutPause(_device) : waveOutRestart(_device));

    public bool TryFinish()
    {
        const int done = 1;
        if (!_queued.TryPeek(out IntPtr block) || (Marshal.PtrToStructure<Header>(block).Flags & done) == 0)
            return false;
        Check(waveOutUnprepareHeader(_device, block, Size));
        Marshal.FreeHGlobal(_queued.Dequeue());
        return true;
    }

    public void Dispose()
    {
        if (_device == IntPtr.Zero) return;
        waveOutReset(_device);
        while (_queued.TryDequeue(out IntPtr block))
            if (waveOutUnprepareHeader(_device, block, Size) == 0) Marshal.FreeHGlobal(block);
        waveOutClose(_device);
        _device = IntPtr.Zero;
    }

    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr handle, int id, ref Format format, IntPtr callback, IntPtr instance, int flags);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutPause(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int waveOutRestart(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr handle);
}
