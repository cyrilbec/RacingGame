using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;

namespace RacingGame.Host;

/// <summary>
/// Un bout du tube : lecture par une tâche de fond (<c>ReadLineAsync</c>), messages remis au thread appelant par
/// <see cref="Update"/> et <see cref="TryRead"/>, écriture depuis le thread appelant sous verrou. Un tube rompu coupe le lien sans exception.
/// </summary>
internal abstract class LinkEndpoint : IDisposable
{
    private static readonly UTF8Encoding Utf8 = new(false);

    private readonly PipeStream _stream;
    private readonly Action<HostLogLevel, string>? _log;
    private readonly ConcurrentQueue<ILinkMessage> _incoming = new();
    private readonly Queue<ILinkMessage> _ready = new();
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly CancellationTokenSource _cancel = new();
    private Task _reader = Task.CompletedTask;
    private volatile bool _connected;
    private int _unknownWarned;
    private int _disposed;

    protected LinkEndpoint(PipeStream stream, Action<HostLogLevel, string>? log)
    {
        _stream = stream;
        _log = log;
    }

    public bool IsConnected => _connected;

    /// <summary>Faux tant que la poignée de main n'est pas faite : les messages reçus avant sont écartés.</summary>
    protected abstract bool Handshaken { get; }

    /// <summary>Traite un message de poignée de main ; vrai s'il est consommé.</summary>
    protected abstract bool Handle(ILinkMessage message);

    protected void StartReading(bool connected, Func<CancellationToken, Task>? accept = null)
    {
        _connected = connected;
        _reader = Task.Run(() => RunAsync(accept));
    }

    private async Task RunAsync(Func<CancellationToken, Task>? accept)
    {
        CancellationToken token = _cancel.Token;
        try
        {
            if (accept is not null)
            {
                await accept(token).ConfigureAwait(false);
                _connected = true;
            }
            using StreamReader reader = new(_stream, Utf8, false, 4096, leaveOpen: true);
            while (!token.IsCancellationRequested)
            {
                string? line = await reader.ReadLineAsync(token).ConfigureAwait(false);
                if (line is null) break;
                if (line.Length == 0) continue;
                if (LinkProtocol.Parse(line) is { } message) _incoming.Enqueue(message);
                else if (Interlocked.Exchange(ref _unknownWarned, 1) == 0) Warn("Ligne du lien inconnue ou illisible ignorée.");
            }
        }
        catch (Exception) { }   // tube rompu, annulé ou fermé : la fin de lecture coupe le lien
        finally { _connected = false; }
    }

    public void Update()
    {
        while (_incoming.TryDequeue(out ILinkMessage? message))
        {
            if (Volatile.Read(ref _disposed) != 0) continue;
            if (!Handle(message) && Handshaken) _ready.Enqueue(message);
        }
    }

    /// <summary>Prochain message hors poignée de main ; faux si la file est vide.</summary>
    public bool TryRead(out ILinkMessage message)
    {
        if (_ready.TryDequeue(out ILinkMessage? next))
        {
            message = next;
            return true;
        }
        message = null!;
        return false;
    }

    public void Send(ILinkMessage message)
    {
        if (!_connected) return;
        byte[] bytes = Utf8.GetBytes(LinkProtocol.Serialize(message) + "\n");
        try
        {
            _writeGate.Wait();
            try { _stream.Write(bytes, 0, bytes.Length); }
            finally { _writeGate.Release(); }
        }
        catch (Exception)
        {
            _connected = false;
        }
    }

    protected void Warn(string text) => _log?.Invoke(HostLogLevel.Warning, text);

    /// <summary>Coupe le lien (version différente) : la tâche de lecture s'arrête, le tube est fermé.</summary>
    protected void Close()
    {
        _connected = false;
        try { _cancel.Cancel(); } catch (ObjectDisposedException) { }
        try { _stream.Dispose(); } catch (Exception) { }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Close();
        bool finished = false;
        try { finished = _reader.Wait(1000); }
        catch (AggregateException) { finished = true; }
        if (finished) _cancel.Dispose();
    }
}
