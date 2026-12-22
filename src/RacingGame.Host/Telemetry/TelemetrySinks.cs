using System.IO.MemoryMappedFiles;
using System.Net;
using System.Net.Sockets;
using L = RacingGame.Host.Telemetry.TelemetryLayout;

namespace RacingGame.Host.Telemetry;

/// <summary>Destination d'un paquet complet de <see cref="TelemetryLayout.Size"/> octets ; appelée par le seul thread de télémétrie, sans allocation.</summary>
internal interface ITelemetrySink : IDisposable
{
    void Send(byte[] packet);
}

/// <summary>
/// Mémoire partagée Windows nommée <see cref="TelemetryLayout.SharedMemoryName"/>. Lecture cohérente par compteur de séquence avant et après : le
/// rédacteur écrit <c>sequenceStart</c>, les données, puis <c>sequenceEnd</c> ; le lecteur lit <c>sequenceEnd</c>, copie, relit
/// <c>sequenceStart</c> et rejette la copie si les deux diffèrent.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal sealed class SharedMemoryTelemetrySink : ITelemetrySink
{
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;

    public SharedMemoryTelemetrySink()
    {
        _file = MemoryMappedFile.CreateOrOpen(L.SharedMemoryName, L.SharedMemoryCapacity, MemoryMappedFileAccess.ReadWrite);
        try { _view = _file.CreateViewAccessor(0, L.SharedMemoryCapacity, MemoryMappedFileAccess.ReadWrite); }
        catch { _file.Dispose(); throw; }
    }

    public void Send(byte[] packet)
    {
        uint sequence = BitConverter.ToUInt32(packet, L.OffSequenceStart);
        _view.WriteArray(0, packet, 0, L.OffSequenceStart);
        _view.Write(L.OffSequenceStart, sequence);
        Thread.MemoryBarrier();
        _view.WriteArray(L.OffSequenceStart + 4, packet, L.OffSequenceStart + 4, L.OffSequenceEnd - L.OffSequenceStart - 4);
        Thread.MemoryBarrier();
        _view.Write(L.OffSequenceEnd, sequence);
    }

    public void Dispose()
    {
        _view.Dispose();
        _file.Dispose();
    }
}

/// <summary>Datagrammes UDP vers une adresse et un port ; un envoi qui échoue (personne n'écoute, tampon plein) est ignoré, jamais bloquant.</summary>
internal sealed class UdpTelemetrySink : ITelemetrySink
{
    private readonly Socket _socket;

    /// <summary>Résout l'adresse (littérale, sinon nom d'hôte) et « connecte » la prise UDP : un seul appel système par paquet ensuite.</summary>
    public UdpTelemetrySink(string address, int port)
    {
        IPAddress ip = IPAddress.TryParse(address, out IPAddress? literal) ? literal : ResolveHost(address);
        _socket = new Socket(ip.AddressFamily, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
        try { _socket.Connect(new IPEndPoint(ip, port)); }
        catch { _socket.Dispose(); throw; }
    }

    private static IPAddress ResolveHost(string host)
    {
        foreach (IPAddress candidate in Dns.GetHostAddresses(host))
            if (candidate.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6) return candidate;
        throw new SocketException((int)SocketError.HostNotFound);
    }

    public void Send(byte[] packet) => _socket.Send(packet.AsSpan(0, L.Size), SocketFlags.None, out _);

    public void Dispose() => _socket.Dispose();
}
