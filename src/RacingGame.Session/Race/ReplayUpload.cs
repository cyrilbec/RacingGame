using RacingGame.Race.Protocol;
using RacingGame.Session.Replay;

namespace RacingGame.Session.Race;

/// <summary>
/// Envoi du replay d'un client au serveur après son arrivée (contrat-verification.md, section 1) : le fichier est écrit en mémoire au premier pas qui suit
/// <see cref="RaceEventKind.Finished"/>, puis posté en morceaux de <see cref="ReplayPayloads.ChunkBytes"/> octets, au plus <see cref="ReplayPayloads.MaxChunksPerStep"/>
/// par pas, avec en dernier le SHA-256 du fichier. Aucune allocation hors l'écriture du fichier.
/// </summary>
/// <param name="Commands">L'enregistreur qui enveloppe le pilote du joueur : ses commandes sont celles du replay.</param>
/// <param name="Hybrid">L'enregistreur des états des autres voitures, des contacts et des effets de piste.</param>
/// <param name="Header">En-tête du replay (<see cref="NetworkReplay.Header"/>).</param>
public sealed class ReplayUpload(ReplayRecorder Commands, HybridReplayRecorder Hybrid, ReplayHeader Header, string VehicleId, string VehicleSha256, string LiveryId = "")
{
    private readonly byte[] _payload = new byte[ReplayPayloads.ChunkHeaderBytes + ReplayPayloads.ChunkBytes];
    private byte[]? _file;
    private byte[] _hash = [];
    private int _length, _offset;
    private bool _doneSent;

    public ReplayRecorder Commands { get; } = Commands;
    public HybridReplayRecorder Hybrid { get; } = Hybrid;
    public ReplayHeader Header { get; } = Header;
    public string VehicleId { get; } = VehicleId;
    public string VehicleSha256 { get; } = VehicleSha256;
    public string LiveryId { get; } = LiveryId;

    /// <summary>Le fichier est écrit : l'envoi est en cours ou fini.</summary>
    public bool Started => _file is not null;

    /// <summary>Le dernier morceau et le SHA-256 sont postés.</summary>
    public bool Completed => _doneSent;

    /// <summary>Taille du fichier écrit, 0 avant.</summary>
    public int Bytes => _length;

    /// <summary>Pas local où le fichier a été écrit, -1 avant ; ce pas, qui alloue, est exclu des relevés d'allocation.</summary>
    public long WriteStep { get; private set; } = -1;

    /// <summary>Morceaux postés, et morceaux repostés parce que le transport n'avait plus de place.</summary>
    public long ChunksSent { get; private set; }
    public long ChunksRetried { get; private set; }

    /// <summary>Le fichier écrit (octets valables jusqu'à <see cref="Bytes"/>) ; null avant.</summary>
    public ReadOnlySpan<byte> File => _file is null ? default : _file.AsSpan(0, _length);

    internal void Reset()
    {
        _file = null;
        _hash = [];
        _length = _offset = 0;
        _doneSent = false;
        WriteStep = -1;
    }

    internal void Begin(byte[] file, int length, int steps, long step)
    {
        _file = file;
        _length = length;
        _offset = 0;
        _doneSent = false;
        Steps = steps;
        _hash = ReplayPayloads.Hash(file.AsSpan(0, length));
        WriteStep = step;
    }

    /// <summary>Nombre de pas du replay envoyé, que <see cref="PayloadKind.ReplayDone"/> porte en pas du client.</summary>
    public int Steps { get; private set; }

    internal void Pump(IRaceConnection connection, long step)
    {
        if (_file is null || _doneSent) return;
        MessageHeader header = new(connection.Local, ParticipantId.Server, step, 0, 0);
        for (int sent = 0; sent < ReplayPayloads.MaxChunksPerStep && _offset < _length; sent++)
        {
            int count = Math.Min(ReplayPayloads.ChunkBytes, _length - _offset);
            int size = ReplayPayloads.WriteChunk(_payload, _offset, _length, _file.AsSpan(_offset, count));
            long dropped = connection.Dropped;
            connection.Post(new PayloadMessage(header, PayloadKind.ReplayChunk, step, size), _payload.AsSpan(0, size));
            if (connection.Dropped != dropped)
            {
                // Le transport n'avait plus de place : le même morceau repart au pas suivant.
                ChunksRetried++;
                return;
            }
            ChunksSent++;
            _offset += count;
        }
        if (_offset < _length) return;
        long droppedDone = connection.Dropped;
        connection.Post(new PayloadMessage(header, PayloadKind.ReplayDone, Steps, _hash.Length), _hash);
        if (connection.Dropped == droppedDone) _doneSent = true;
    }
}
