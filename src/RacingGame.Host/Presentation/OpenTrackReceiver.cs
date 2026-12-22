using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using RacingGame.Frontend;
using RacingGame.Physics.Threading;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Récepteur UDP du suivi de tête OpenTrack (« UDP over network ») : un thread à part lit des datagrammes de 48 octets (six doubles
/// little-endian) ; un paquet d'une autre taille, ou aux valeurs non finies ou absurdes, est compté et jeté. La dernière pose valide passe au
/// fil principal par un <see cref="TripleBuffer{T}"/>. Écoute 127.0.0.1 seulement, sauf demande contraire. Une création qui échoue (port pris)
/// donne null, jamais une exception. Le fil principal ne bloque jamais ; le thread sort sur <see cref="Dispose"/>.
/// </summary>
internal sealed class OpenTrackReceiver : IDisposable
{
    private readonly Socket _socket;
    private readonly Thread _thread;
    private readonly TripleBuffer<HeadPoseSample> _latest = new(default(HeadPoseSample));
    private volatile bool _running = true;
    private long _lastTimestamp;
    private long _accepted, _rejected;
    private HeadPoseSample _cached;
    private bool _hasCached;

    private OpenTrackReceiver(Socket socket, int port, bool allInterfaces)
    {
        _socket = socket;
        Port = port;
        AllInterfaces = allInterfaces;
        _thread = new Thread(Run) { IsBackground = true, Name = "RacingGame.OpenTrack" };
        _thread.Start();
    }

    public int Port { get; }
    public bool AllInterfaces { get; }

    /// <summary>Paquets valides reçus ; refusés (taille, valeurs) : lus pour le diagnostic.</summary>
    public long Accepted => Interlocked.Read(ref _accepted);
    public long Rejected => Interlocked.Read(ref _rejected);

    /// <summary>Ouvre le port ; null si le port est pris ou refusé (<paramref name="error"/> donne la raison).</summary>
    public static OpenTrackReceiver? TryStart(int port, bool allInterfaces, out string? error)
    {
        error = null;
        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(allInterfaces ? IPAddress.Any : IPAddress.Loopback, port));
            return new OpenTrackReceiver(socket, port, allInterfaces);
        }
        catch (Exception e) when (e is SocketException or ArgumentException or ObjectDisposedException or System.Security.SecurityException)
        {
            socket?.Dispose();
            error = e.Message;
            return null;
        }
    }

    /// <summary>Fil principal : dernière pose valide reçue (conservée entre deux paquets) ; faux avant le premier paquet.</summary>
    public bool TryGetLatest(out HeadPoseSample sample)
    {
        if (_latest.TryRead(out HeadPoseSample read))
        {
            _cached = read;
            _hasCached = true;
        }
        sample = _cached;
        return _hasCached;
    }

    /// <summary>Âge du dernier paquet valide, en secondes ; très grand avant le premier.</summary>
    public double AgeSeconds()
    {
        long stamp = Volatile.Read(ref _lastTimestamp);
        return stamp == 0 ? double.MaxValue : (Stopwatch.GetTimestamp() - stamp) / (double)Stopwatch.Frequency;
    }

    private void Run()
    {
        byte[] buffer = new byte[256];
        while (_running)
        {
            try
            {
                if (!_socket.Poll(200_000, SelectMode.SelectRead)) continue;
                int length = _socket.Receive(buffer);
                if (OpenTrackPacket.TryParse(buffer.AsSpan(0, length), out HeadPoseSample sample))
                {
                    _latest.TryPublish(in sample);
                    Volatile.Write(ref _lastTimestamp, Stopwatch.GetTimestamp());
                    Interlocked.Increment(ref _accepted);
                }
                else Interlocked.Increment(ref _rejected);
            }
            catch (SocketException)
            {
                // Datagramme plus grand que le tampon, ou socket fermé : le premier est compté, le second arrête la boucle.
                if (!_running) break;
                Interlocked.Increment(ref _rejected);
            }
            catch (ObjectDisposedException)
            {
                break;
            }
        }
    }

    public void Dispose()
    {
        _running = false;
        _socket.Dispose();
        _thread.Join(1000);
    }
}
