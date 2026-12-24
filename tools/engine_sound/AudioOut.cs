using System.Runtime.InteropServices;

namespace EngineSound;

/// <summary>
/// Sortie temps réel 48 kHz par winmm ; <paramref name="render"/> remplit des échantillons entrelacés sur le thread audio.
/// La réserve s'agrandit à chaque coupure : en Bureau à distance, le périphérique réclame les tampons par rafales.
/// </summary>
public sealed class AudioOut : IDisposable
{
    private const int Frames = 480, MaxBuffers = 40, Done = 1; // tampons de 10 ms

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct Format { public ushort Tag, Channels; public uint Rate, BytesPerSecond; public ushort Align, Bits, Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header { public IntPtr Data; public uint Length, Recorded; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Reserved; }

    [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr handle, int device, ref Format format, IntPtr callback, IntPtr instance, int flags);
    [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr handle, IntPtr header, int size);
    [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int timeBeginPeriod(int milliseconds);
    [DllImport("winmm.dll")] private static extern int timeEndPeriod(int milliseconds);

    private readonly IntPtr _handle;
    private readonly IntPtr[] _headers = new IntPtr[MaxBuffers], _data = new IntPtr[MaxBuffers];
    private readonly Thread _thread;
    private readonly Action<float[]> _render;
    private readonly int _channels;
    private volatile bool _stop;
    private volatile int _count, _underruns;

    public AudioOut(Action<float[]> render, int channels = 1)
    {
        _render = render;
        _channels = channels;
        // Bureau à distance : réserve large dès le départ.
        bool remote = Environment.GetEnvironmentVariable("SESSIONNAME")?.StartsWith("RDP", StringComparison.OrdinalIgnoreCase) == true;
        _count = remote ? 14 : 6;
        Format format = new()
        {
            Tag = 1, Channels = (ushort)channels, Rate = LoopSet.Rate, BytesPerSecond = (uint)(LoopSet.Rate * 2 * channels),
            Align = (ushort)(2 * channels), Bits = 16
        };
        int result = waveOutOpen(out _handle, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != 0) throw new InvalidOperationException($"Sortie audio indisponible (waveOutOpen {result}).");
        int size = Marshal.SizeOf<Header>(), bytes = Frames * channels * 2;
        for (int i = 0; i < MaxBuffers; i++)
        {
            _data[i] = Marshal.AllocHGlobal(bytes);
            _headers[i] = Marshal.AllocHGlobal(size);
            Marshal.StructureToPtr(new Header { Data = _data[i], Length = (uint)bytes }, _headers[i], false);
            waveOutPrepareHeader(_handle, _headers[i], size);
        }
        _thread = new Thread(Pump) { IsBackground = true, Priority = ThreadPriority.Highest };
        _thread.Start();
    }

    /// <summary>Retard entre une commande et le son, hors périphérique.</summary>
    public int LatencyMilliseconds => _count * Frames * 1000 / LoopSet.Rate;
    public int Underruns => _underruns;

    private void Pump()
    {
        float[] mix = new float[Frames * _channels];
        short[] pcm = new short[mix.Length];
        bool[] queued = new bool[MaxBuffers];
        int flags = (int)Marshal.OffsetOf<Header>(nameof(Header.Flags)), written = 0;
        bool Playing(int i) => queued[i] && (Marshal.ReadInt32(_headers[i], flags) & Done) == 0;
        timeBeginPeriod(1);
        try
        {
            while (!_stop)
            {
                int playing = 0;
                for (int i = 0; i < MaxBuffers; i++)
                    if (Playing(i)) playing++;
                // Plus rien en file après le démarrage : coupure audible, la réserve grandit.
                if (playing == 0 && written > 100)
                {
                    _underruns++;
                    _count = Math.Min(_count + 3, MaxBuffers);
                    written = 50;
                }
                for (int i = 0; i < MaxBuffers && playing < _count; i++)
                {
                    if (Playing(i)) continue;
                    _render(mix);
                    for (int s = 0; s < mix.Length; s++) pcm[s] = (short)(Math.Clamp(mix[s], -1f, 1f) * 32767);
                    Marshal.Copy(pcm, 0, _data[i], pcm.Length);
                    waveOutWrite(_handle, _headers[i], Marshal.SizeOf<Header>());
                    queued[i] = true;
                    playing++;
                    written++;
                }
                Thread.Sleep(2);
            }
        }
        finally { timeEndPeriod(1); }
    }

    public void Dispose()
    {
        _stop = true;
        _thread.Join();
        waveOutReset(_handle);
        for (int i = 0; i < MaxBuffers; i++)
        {
            waveOutUnprepareHeader(_handle, _headers[i], Marshal.SizeOf<Header>());
            Marshal.FreeHGlobal(_headers[i]);
            Marshal.FreeHGlobal(_data[i]);
        }
        waveOutClose(_handle);
    }
}
