using System.Diagnostics;
using RacingGame.Audio;
using RacingGame.Session;

namespace RacingGame.Host.Telemetry;

/// <summary>
/// Télémétrie sortante : un thread à part (<c>rg-telemetry-out</c>) lit la publication de la boucle physique par son second lecteur
/// (<see cref="RealtimePhysicsLoop.TryReadTap"/>), empaquette le pas dans un tampon préalloué et l'envoie à chaque sortie demandée (mémoire
/// partagée, UDP) à la cadence réglée. Jamais sur le thread physique : celui-ci copie seulement le pas dans une case préallouée, sans
/// attente ni allocation. Aucune sortie n'empêche la partie : un échec d'ouverture ou d'envoi coupe la sortie et le signale une fois.
/// </summary>
internal sealed class TelemetryOutputPump : IDisposable
{
    private readonly OutputSettings _settings;
    private readonly RealtimePhysicsLoop _loop;
    private readonly Func<HapticLevels> _haptic;
    private readonly bool _hapticValid;
    private readonly TelemetryEncoder _encoder;
    private readonly Action<string> _warn;
    private readonly byte[] _packet = new byte[TelemetryLayout.Size];
    private readonly List<ITelemetrySink> _sinks = [];
    private Thread? _thread;
    private volatile bool _stop;
    private long _sent;

    /// <param name="loop">Boucle dont <see cref="RealtimePhysicsLoop.EnableTelemetryTap"/> a été appelé avant son démarrage.</param>
    /// <param name="haptic">Niveaux du canal tactile ; <paramref name="hapticValid"/> dit s'ils sont calculés.</param>
    public TelemetryOutputPump(OutputSettings settings, RealtimePhysicsLoop loop, Func<HapticLevels> haptic, bool hapticValid,
        string vehicleId, string stageId, Action<string> warn)
    {
        _settings = settings.Normalized();
        _loop = loop;
        _haptic = haptic;
        _hapticValid = hapticValid;
        _encoder = new TelemetryEncoder(vehicleId, stageId);
        _warn = warn;
    }

    /// <summary>Paquets envoyés depuis le démarrage.</summary>
    public long PacketsSent => Interlocked.Read(ref _sent);

    public void Start()
    {
        if (_thread is not null) return;
        _thread = new Thread(Run) { IsBackground = true, Name = "rg-telemetry-out", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    private void Run()
    {
        OpenSinks();
        if (_sinks.Count == 0) return;
        using CadenceTimer timer = new();
        long interval = Stopwatch.Frequency / _settings.RateHz;
        long deadline = Stopwatch.GetTimestamp();
        uint sequence = 0;
        while (!_stop)
        {
            timer.WaitForNext(ref deadline, interval);
            if (_stop) break;
            if (!_loop.TryReadTap(out PublishedStep step)) continue;
            sequence = sequence == uint.MaxValue ? 1u : sequence + 1u;
            TelemetryExtras extras = new(_loop.IsPaused, _hapticValid, _hapticValid ? _haptic() : default, _settings.RateHz, sequence);
            _encoder.Write(in step, in extras, _packet);
            for (int i = _sinks.Count - 1; i >= 0; i--)
            {
                try { _sinks[i].Send(_packet); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ObjectDisposedException or System.Net.Sockets.SocketException)
                {
                    _warn($"Télémétrie sortante : une sortie s'arrête ({exception.GetBaseException().Message}).");
                    _sinks[i].Dispose();
                    _sinks.RemoveAt(i);
                }
            }
            Interlocked.Increment(ref _sent);
            if (_sinks.Count == 0) break;
        }
    }

    private void OpenSinks()
    {
        if (_settings.SharedMemory)
            TryOpen("mémoire partagée", () => OperatingSystem.IsWindows() ? new SharedMemoryTelemetrySink()
                : throw new PlatformNotSupportedException("la mémoire partagée nommée n'existe que sous Windows"));
        if (_settings.Udp) TryOpen($"UDP {_settings.UdpAddress}:{_settings.UdpPort}", () => new UdpTelemetrySink(_settings.UdpAddress, _settings.UdpPort));
    }

    private void TryOpen(string label, Func<ITelemetrySink> open)
    {
        try { _sinks.Add(open()); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException or ArgumentException or System.Net.Sockets.SocketException)
        {
            _warn($"Télémétrie sortante : sortie {label} impossible ({exception.GetBaseException().Message}).");
        }
    }

    public void Dispose()
    {
        _stop = true;
        Thread? thread = _thread;
        _thread = null;
        if (thread is not null && !thread.Join(1000)) return;
        foreach (ITelemetrySink sink in _sinks) sink.Dispose();
        _sinks.Clear();
    }
}
