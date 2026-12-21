using System.Buffers.Binary;

namespace RacingGame.Race.Protocol;

/// <summary>Raison d'un refus de <see cref="PayloadKind.JoinRequest"/> (contrat-participants.md, section 2).</summary>
public enum JoinRefusal : byte
{
    BadKey = 1, Full = 2, BadToken = 3, Excluded = 4,
    /// <summary>Version du protocole ou signature du solveur différente.</summary>
    BadVersion = 5,
    BadStage = 6,
    BadConditions = 7,
    /// <summary>Véhicule absent du contenu du serveur, ou empreinte de son <c>vehicle.json</c> différente.</summary>
    UnknownVehicle = 8,
}

/// <summary>Version et empreintes portées par une demande étendue (contrat-fil.md, section 3) ; les empreintes font 32 octets.</summary>
public sealed class JoinFingerprints
{
    public const int HashBytes = 32;

    public JoinFingerprints(ushort protocolVersion, byte[] solverSignature, byte[] stageSha256, byte[] conditionsSha256, byte[] vehicleSha256, string vehicleId)
    {
        ArgumentNullException.ThrowIfNull(vehicleId);
        foreach (byte[] hash in new[] { solverSignature, stageSha256, conditionsSha256, vehicleSha256 })
            if (hash is null || hash.Length != HashBytes) throw new ArgumentException($"Une empreinte fait {HashBytes} octets.");
        if (System.Text.Encoding.UTF8.GetByteCount(vehicleId) > JoinPayloads.MaxVehicleIdBytes) throw new ArgumentException("Identifiant de véhicule trop long.", nameof(vehicleId));
        ProtocolVersion = protocolVersion;
        SolverSignature = solverSignature;
        StageSha256 = stageSha256;
        ConditionsSha256 = conditionsSha256;
        VehicleSha256 = vehicleSha256;
        VehicleId = vehicleId;
    }

    public ushort ProtocolVersion { get; }
    public byte[] SolverSignature { get; }
    public byte[] StageSha256 { get; }
    public byte[] ConditionsSha256 { get; }
    public byte[] VehicleSha256 { get; }
    public string VehicleId { get; }
}

/// <summary>Sérialisation des charges utiles de la poignée de main : demande (clé, jeton précédent), acceptation, refus.</summary>
public static class JoinPayloads
{
    public const int KeyBytes = 16, TokenBytes = 16;
    public const int RequestBytes = KeyBytes + TokenBytes;

    /// <summary>Demande étendue : clé, jeton, version, quatre empreintes, puis longueur et identifiant du véhicule.</summary>
    public const int FingerprintRequestBytes = RequestBytes + 2 + 4 * JoinFingerprints.HashBytes;
    public const int MaxVehicleIdBytes = 256;
    public const int MaxRequestBytes = FingerprintRequestBytes + 2 + MaxVehicleIdBytes;
    public const int AcceptedBytes = 1 + TokenBytes + 8 + 1 + 1;
    public const int RefusedBytes = 1;

    /// <summary>Première adresse de connexion ; les adresses vont de 128 à 135 (<see cref="SimulatedNetwork.MaxClients"/>), distinctes des participants (0 à 31).</summary>
    public const byte FirstAddress = 128;

    public static ParticipantId Address(int index) => new((byte)(FirstAddress + index));

    public static int WriteRequest(Span<byte> destination, ReadOnlySpan<byte> sessionKey, ReadOnlySpan<byte> previousToken)
    {
        destination[..RequestBytes].Clear();
        sessionKey[..Math.Min(KeyBytes, sessionKey.Length)].CopyTo(destination);
        previousToken[..Math.Min(TokenBytes, previousToken.Length)].CopyTo(destination[KeyBytes..]);
        return RequestBytes;
    }

    /// <summary>Demande étendue (162 octets, puis longueur et identifiant du véhicule).</summary>
    public static int WriteRequest(Span<byte> destination, ReadOnlySpan<byte> sessionKey, ReadOnlySpan<byte> previousToken, JoinFingerprints fingerprints)
    {
        WriteRequest(destination, sessionKey, previousToken);
        int at = RequestBytes;
        BinaryPrimitives.WriteUInt16LittleEndian(destination[at..], fingerprints.ProtocolVersion); at += 2;
        fingerprints.SolverSignature.CopyTo(destination[at..]); at += JoinFingerprints.HashBytes;
        fingerprints.StageSha256.CopyTo(destination[at..]); at += JoinFingerprints.HashBytes;
        fingerprints.ConditionsSha256.CopyTo(destination[at..]); at += JoinFingerprints.HashBytes;
        fingerprints.VehicleSha256.CopyTo(destination[at..]); at += JoinFingerprints.HashBytes;
        int length = System.Text.Encoding.UTF8.GetBytes(fingerprints.VehicleId, destination[(at + 2)..]);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[at..], (ushort)length);
        return at + 2 + length;
    }

    /// <summary>Lit la partie étendue d'une demande ; faux si elle est tronquée ou si l'identifiant n'est pas de l'UTF-8 valide.</summary>
    public static bool TryReadFingerprints(ReadOnlySpan<byte> payload, out JoinFingerprints? fingerprints)
    {
        fingerprints = null;
        if (payload.Length < FingerprintRequestBytes + 2) return false;
        int at = RequestBytes;
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(payload[at..]); at += 2;
        byte[] solver = payload.Slice(at, JoinFingerprints.HashBytes).ToArray(); at += JoinFingerprints.HashBytes;
        byte[] stage = payload.Slice(at, JoinFingerprints.HashBytes).ToArray(); at += JoinFingerprints.HashBytes;
        byte[] conditions = payload.Slice(at, JoinFingerprints.HashBytes).ToArray(); at += JoinFingerprints.HashBytes;
        byte[] vehicle = payload.Slice(at, JoinFingerprints.HashBytes).ToArray(); at += JoinFingerprints.HashBytes;
        int idLength = BinaryPrimitives.ReadUInt16LittleEndian(payload[at..]); at += 2;
        if (idLength > MaxVehicleIdBytes || payload.Length - at < idLength) return false;
        string id;
        try { id = new System.Text.UTF8Encoding(false, true).GetString(payload.Slice(at, idLength)); }
        catch (System.Text.DecoderFallbackException) { return false; }
        fingerprints = new JoinFingerprints(version, solver, stage, conditions, vehicle, id);
        return true;
    }

    /// <summary>Texte du refus affiché par l'hôte du client.</summary>
    public static string RefusalText(JoinRefusal reason) => reason switch
    {
        JoinRefusal.BadVersion => "Connexion refusée : version différente",
        JoinRefusal.BadStage => "Connexion refusée : circuit différent",
        JoinRefusal.BadConditions => "Connexion refusée : conditions différentes",
        JoinRefusal.UnknownVehicle => "Connexion refusée : voiture inconnue du serveur",
        JoinRefusal.BadKey => "Connexion refusée : clé fausse",
        JoinRefusal.Full => "Connexion refusée : partie pleine",
        JoinRefusal.BadToken => "Connexion refusée : jeton refusé",
        JoinRefusal.Excluded => "Connexion refusée : exclu",
        _ => "Connexion refusée",
    };

    public static int WriteAccepted(Span<byte> destination, ParticipantId participant, ReadOnlySpan<byte> token, long serverStep, RacePhase phase, bool resumed)
    {
        destination[0] = participant.Value;
        token.CopyTo(destination[1..]);
        BinaryPrimitives.WriteInt64LittleEndian(destination[(1 + TokenBytes)..], serverStep);
        destination[1 + TokenBytes + 8] = (byte)phase;
        destination[1 + TokenBytes + 9] = resumed ? (byte)1 : (byte)0;
        return AcceptedBytes;
    }

    public static bool TryReadAccepted(ReadOnlySpan<byte> payload, out ParticipantId participant, out long serverStep, out RacePhase phase, out bool resumed)
    {
        participant = default; serverStep = 0; phase = default; resumed = false;
        if (payload.Length < AcceptedBytes) return false;
        participant = new ParticipantId(payload[0]);
        serverStep = BinaryPrimitives.ReadInt64LittleEndian(payload[(1 + TokenBytes)..]);
        phase = (RacePhase)payload[1 + TokenBytes + 8];
        resumed = payload[1 + TokenBytes + 9] != 0;
        return true;
    }
}

/// <summary>État de la poignée de main d'un client.</summary>
public enum JoinState : byte { Idle, Pending, Accepted, Refused }

/// <summary>
/// Client distant : décore la connexion d'un client à un serveur par adresse. Poste <c>JoinRequest</c> (clé de partie, jeton précédent), retient
/// tout ce que la session poste avant <c>JoinAccepted</c> et ne laisse passer ensuite que le participant attribué (contrat-participants.md,
/// sections 1 et 2). <see cref="Local"/> est le participant attendu, rendu par la session ; une acceptation d'un autre participant est un refus.
/// Un seul thread ; aucune allocation après la construction.
/// </summary>
public sealed class RemoteRaceClient : IRaceConnection, IRaceMessageSink
{
    private IRaceConnection _transport;
    private readonly byte[] _sessionKey = new byte[JoinPayloads.KeyBytes];
    private readonly byte[] _token = new byte[JoinPayloads.TokenBytes];
    private IRaceMessageSink? _sink;

    /// <summary>Version et empreintes jointes à la demande ; null : demande de 32 octets (liaison sans vérification).</summary>
    public JoinFingerprints? Fingerprints { get; init; }

    /// <summary>
    /// Vrai : le client ne connaît pas son participant avant l'acceptation (il rejoint une partie dont il ignore le nombre d'IA) ; celui que le serveur
    /// attribue est accepté et devient <see cref="Local"/>. Faux : une acceptation d'un autre participant que <see cref="Expected"/> est un refus.
    /// </summary>
    public bool AcceptsAnyParticipant { get; init; }

    public RemoteRaceClient(IRaceConnection transport, ParticipantId expected, ReadOnlySpan<byte> sessionKey, ReadOnlySpan<byte> previousToken = default)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        Expected = expected;
        sessionKey[..Math.Min(JoinPayloads.KeyBytes, sessionKey.Length)].CopyTo(_sessionKey);
        previousToken[..Math.Min(JoinPayloads.TokenBytes, previousToken.Length)].CopyTo(_token);
    }

    /// <summary>Participant que la session de ce client attend.</summary>
    public ParticipantId Expected { get; }

    public JoinState State { get; private set; }
    public JoinRefusal Refusal { get; private set; }
    public ParticipantId Participant { get; private set; }
    public long ServerStep { get; private set; }
    public RacePhase Phase { get; private set; }
    public bool Resumed { get; private set; }

    /// <summary>Jeton rendu par le serveur ; à fournir à la reconnexion. Zéros avant l'acceptation sans jeton précédent.</summary>
    public ReadOnlySpan<byte> Token => _token;

    /// <summary>Messages de la session retenus tant que la poignée de main n'est pas faite.</summary>
    public long Held { get; private set; }

    /// <summary>
    /// Reconnexion : la même session reprend, par une autre adresse, avec le jeton rendu à l'acceptation. La demande repart avec ce jeton ; ce que la session
    /// poste d'ici l'acceptation est retenu comme à la première arrivée.
    /// </summary>
    public void Rebind(IRaceConnection transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        State = JoinState.Idle;
        Refusal = 0;
        Resumed = false;
        _hasHeldDescription = false;
        Begin();
    }

    /// <summary>Poste la demande ; sans effet si déjà faite.</summary>
    public void Begin()
    {
        if (State != JoinState.Idle) return;
        State = JoinState.Pending;
        Span<byte> buffer = stackalloc byte[JoinPayloads.MaxRequestBytes];
        int length = Fingerprints is { } fingerprints ? JoinPayloads.WriteRequest(buffer, _sessionKey, _token, fingerprints) : JoinPayloads.WriteRequest(buffer, _sessionKey, _token);
        _transport.Post(new PayloadMessage(new MessageHeader(Expected, ParticipantId.Server, 0, 0, 0), PayloadKind.JoinRequest, 0, length), buffer[..length]);
    }

    /// <summary>Lit ce que le serveur a livré, sans rien remettre à une session : sert à terminer la poignée de main avant qu'elle n'existe.</summary>
    public void Poll()
    {
        _sink = null;
        _transport.Drain(long.MaxValue, this);
    }

    private BufferedMessages? _kept;

    /// <summary>
    /// Comme <see cref="Poll"/>, mais ce que le serveur livre en plus de la poignée de main (voitures présentes, états) est gardé pour le premier <see cref="Drain"/> de la session
    /// au lieu d'être perdu. Sert à une session composée après l'acceptation (partie rejointe sur le réseau).
    /// </summary>
    public void PollKeeping()
    {
        _sink = _kept ??= new BufferedMessages();
        _transport.Drain(long.MaxValue, this);
    }

    public ParticipantId Local => State == JoinState.Accepted ? Participant : Expected;
    public int LatencySteps => _transport.LatencySteps;
    public long Dropped => _transport.Dropped;

    private bool Open
    {
        get
        {
            if (State == JoinState.Idle) Begin();
            if (State == JoinState.Accepted) return true;
            Held++;
            return false;
        }
    }

    // The description is the only message kept for the acceptance: the car of a client that arrives during the race introduces itself when it is accepted.
    private CarDescriptionMessage _heldDescription;
    private bool _hasHeldDescription;

    public void Post(in CarDescriptionMessage message)
    {
        if (Open) _transport.Post(in message);
        else { _heldDescription = message; _hasHeldDescription = true; }
    }

    public void Post(in CarStateMessage message) { if (Open) _transport.Post(in message); }
    public void Post(in ContactMessage message) { if (Open) _transport.Post(in message); }
    public void Post(in TrackEffectsMessage message) { if (Open) _transport.Post(in message); }
    public void Post(in RaceEventMessage message) { if (Open) _transport.Post(in message); }
    public void Post(in StandingsMessage message) { if (Open) _transport.Post(in message); }
    public void Post(in ClockMessage message) { if (Open) _transport.Post(in message); }

    public void Post(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        if (message.Kind == PayloadKind.JoinRequest || Open) _transport.Post(in message, payload);
    }

    public int Drain(long step, IRaceMessageSink sink)
    {
        _sink = sink;
        if (State == JoinState.Idle) Begin();
        int kept = _kept?.Flush(sink, step) ?? 0;
        return kept + _transport.Drain(step, this);
    }

    public void OnCarDescription(in CarDescriptionMessage message) => _sink?.OnCarDescription(in message);
    public void OnCarState(in CarStateMessage message) => _sink?.OnCarState(in message);
    public void OnContact(in ContactMessage message) => _sink?.OnContact(in message);
    public void OnTrackEffects(in TrackEffectsMessage message) => _sink?.OnTrackEffects(in message);
    public void OnRaceEvent(in RaceEventMessage message) => _sink?.OnRaceEvent(in message);
    public void OnStandings(in StandingsMessage message) => _sink?.OnStandings(in message);
    public void OnClock(in ClockMessage message) => _sink?.OnClock(in message);

    public void OnPayload(in PayloadMessage message, ReadOnlySpan<byte> payload)
    {
        switch (message.Kind)
        {
            case PayloadKind.JoinAccepted:
                if (State != JoinState.Pending || !JoinPayloads.TryReadAccepted(payload, out ParticipantId participant, out long serverStep, out RacePhase phase, out bool resumed)) return;
                if (participant != Expected && !AcceptsAnyParticipant) { State = JoinState.Refused; return; }
                payload.Slice(1, JoinPayloads.TokenBytes).CopyTo(_token);
                if (_transport is ISignedConnection signed) signed.UseKeys(participant, _token, _sessionKey);
                Participant = participant;
                ServerStep = serverStep;
                Phase = phase;
                Resumed = resumed;
                State = JoinState.Accepted;
                if (_hasHeldDescription)
                {
                    _hasHeldDescription = false;
                    _transport.Post(in _heldDescription);
                }
                break;
            case PayloadKind.JoinRefused:
                if (State != JoinState.Pending || payload.Length < JoinPayloads.RefusedBytes) return;
                Refusal = (JoinRefusal)payload[0];
                State = JoinState.Refused;
                break;
            default:
                _sink?.OnPayload(in message, payload);
                break;
        }
    }
}
