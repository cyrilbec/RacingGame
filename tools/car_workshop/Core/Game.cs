using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using RacingGame.Host.Workshop;

namespace CarWorkshop;

/// <summary>Bout « atelier » du lien : tube ouvert en permanence, une partie à la fois. Une nouvelle partie se relie d'elle-même.</summary>
public sealed class Game : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly string _name;
    private volatile StreamWriter? _writer;

    /// <summary>Messages du jeu ; <see cref="WorkshopVerb.Points"/> n'y passe pas. Un message nul : la partie s'est fermée.</summary>
    public ConcurrentQueue<WorkshopMessage?> Messages { get; } = new();
    public ConcurrentQueue<WorkshopPoint[]> Points { get; } = new();
    public bool Connected => _writer is not null;

    /// <exception cref="IOException">Un autre atelier est déjà ouvert.</exception>
    public Game(string name = WorkshopMessage.PipeName)
    {
        _name = name;
        NamedPipeServerStream first = Open();
        _ = Task.Run(() => Serve(first));
    }

    private NamedPipeServerStream Open() => new(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task Serve(NamedPipeServerStream pipe)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await pipe.WaitForConnectionAsync(_stop.Token);
                _writer = new StreamWriter(pipe, new UTF8Encoding(false), 1 << 16, leaveOpen: true) { NewLine = "\n", AutoFlush = true };
                using StreamReader reader = new(pipe, new UTF8Encoding(false), false, 1 << 16, leaveOpen: true);
                while (await reader.ReadLineAsync(_stop.Token) is { } line)
                {
                    if (WorkshopMessage.Parse(line) is not { } message) continue;
                    if (message.Verb == WorkshopVerb.Points) Points.Enqueue(MemoryMarshal.Cast<byte, WorkshopPoint>(message.Points ?? []).ToArray());
                    else Messages.Enqueue(message);
                }
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { }
            _writer = null;
            Messages.Enqueue(null);
            await pipe.DisposeAsync();
            if (!_stop.IsCancellationRequested) pipe = Open();
        }
    }

    public void Send(WorkshopMessage message)
    {
        try { _writer?.WriteLine(message.ToLine()); }
        catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    public void Dispose() => _stop.Cancel();
}
