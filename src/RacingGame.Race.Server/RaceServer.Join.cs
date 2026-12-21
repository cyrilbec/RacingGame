using System.Security.Cryptography;
using RacingGame.Race.Protocol;
using RacingGame.Session;

namespace RacingGame.Race.Server;

// Poignée de main (contrat-participants.md, sections 1 et 2) : en mode réseau, chaque client est une adresse de connexion que le transport
// écrit dans Header.From ; la table lie l'adresse à un participant à l'acceptation d'un JoinRequest. Sans secrets (solo, liaison mémoire,
// serveurs d'avant), aucune poignée de main : l'émetteur est le participant cité.
public sealed partial class RaceServer
{
    private ISessionSecrets? _secrets;
    private byte[]? _sessionKey;
    private byte[][]? _tokens;
    private readonly bool[] _tokenSet = new bool[ParticipantId.MaxParticipants], _excluded = new bool[ParticipantId.MaxParticipants];
    private readonly short[] _addressOf = new short[ParticipantId.MaxParticipants];
    private readonly short[] _boundTo = new short[256];

    /// <summary>La poignée de main est exigée.</summary>
    public bool RequiresJoin => _secrets is not null;

    /// <summary>Clé de partie : 16 octets tirés à <see cref="UseSessionSecrets"/> ; vide sans poignée de main.</summary>
    public ReadOnlySpan<byte> SessionKey => _sessionKey;

    /// <summary>Messages d'une connexion non acceptée, ignorés.</summary>
    public long Unauthenticated { get; private set; }

    /// <summary>Messages dont le participant cité n'est pas celui de la connexion, ignorés.</summary>
    public long Spoofed { get; private set; }

    /// <summary>Journaux de piste mal formés reçus d'un client, ignorés.</summary>
    public long MalformedPayloads { get; private set; }

    /// <summary>Demandes acceptées et refusées, depuis la construction.</summary>
    public long JoinsAccepted { get; private set; }
    public long JoinsRefused { get; private set; }

    /// <summary>Exige la poignée de main : tire la clé de partie. À appeler une fois, avant le premier pas.</summary>
    public void UseSessionSecrets(ISessionSecrets secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        if (_secrets is not null) throw new InvalidOperationException("Les secrets sont déjà posés.");
        _secrets = secrets;
        _sessionKey = new byte[JoinPayloads.KeyBytes];
        secrets.Fill(_sessionKey);
        _tokens = new byte[ParticipantId.MaxParticipants][];
        for (int i = 0; i < _tokens.Length; i++) _tokens[i] = new byte[JoinPayloads.TokenBytes];
        Array.Fill(_addressOf, (short)-1);
        Array.Fill(_boundTo, (short)-1);
    }

    /// <summary>Livre au serveur les demandes en attente, sans avancer sa simulation ; sert à terminer la poignée de main avant la première remise à zéro.</summary>
    public void ServeHandshakes() => Connection.Drain(long.MaxValue, this);

    /// <summary>Adresse de connexion du participant, ou -1.</summary>
    public int AddressOf(ParticipantId participant) => _secrets is null ? participant.Value : participant.Value < _addressOf.Length ? _addressOf[participant.Value] : -1;

    /// <summary>Participant lié à l'adresse, ou -1.</summary>
    public int ParticipantAt(ParticipantId address) => _secrets is null ? -1 : _boundTo[address.Value];

    // Destination d'un message vers un participant : son adresse en mode réseau.
    private ParticipantId Route(ParticipantId participant)
    {
        int address = AddressOf(participant);
        return address < 0 ? participant : new ParticipantId((byte)address);
    }

    // Participant d'un message venu de la connexion <from> ; faux si la connexion n'est pas acceptée, ou si <claimed> n'est pas son participant.
    private bool Accept(ParticipantId from, ParticipantId? claimed, out ParticipantId participant)
    {
        participant = from;
        if (_secrets is null) return true;
        int bound = _boundTo[from.Value];
        if (bound < 0) { Unauthenticated++; return false; }
        participant = new ParticipantId((byte)bound);
        if (claimed is { } c && c != participant) { Spoofed++; return false; }
        _lastHeard[bound] = _step;
        return true;
    }

    // ---- Déconnexion et reconnexion (contrat-participants.md, section 4).
    private readonly long[] _lastHeard = new long[ParticipantId.MaxParticipants];
    private readonly bool[] _left = new bool[ParticipantId.MaxParticipants];

    /// <summary>Silence au-delà duquel un humain est déclaré parti, en secondes.</summary>
    public const int SilenceSeconds = 3;

    /// <summary>Humains retirés pour un silence ou une exclusion, depuis la construction.</summary>
    public long Departures { get; private set; }

    /// <summary>Le participant a quitté la partie (silence ou exclusion) et n'a pas repris sa place.</summary>
    public bool HasLeft(ParticipantId participant) => participant.Value < _left.Length && _left[participant.Value];

    /// <summary>Dernier état reçu du participant humain depuis le dernier <see cref="Reset"/> ; faux s'il n'en a pas posté.</summary>
    public bool TryGetLastState(ParticipantId participant, out CarStateMessage state)
    {
        bool known = participant.Value < _hasState.Length && _hasState[participant.Value];
        state = known ? _state[participant.Value] : default;
        return known;
    }

    // An accepted connection silent for 3 s is gone: the participant is removed everywhere, its connection unbound; its token stays valid.
    private void CheckSilence()
    {
        int hz = Hz;
        if (_secrets is null || hz <= 0) return;
        long limit = (long)SilenceSeconds * hz;
        for (int id = 0; id < _lastHeard.Length; id++)
            if (!_left[id] && _addressOf[id] >= 0 && _step - _lastHeard[id] > limit) Depart(id, 0);
    }

    /// <summary><c>Left</c> en diffusion (<paramref name="value"/> : 0 délai, 1 exclusion), participant retiré du directeur et des contacts, connexion déliée. Il garde sa progression et son jeton.</summary>
    private void Depart(int id, int value)
    {
        if (_left[id]) return;
        _left[id] = true;
        _seen[id] = false;
        Departures++;
        Director.Remove(id);
        Connection.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, _step, 0, 0), RaceEventKind.Left, new ParticipantId((byte)id), value));
        if (_addressOf[id] >= 0) _boundTo[_addressOf[id]] = -1;
        _addressOf[id] = -1;
    }

    // The token of a removed participant (or of one still bound: its old connection is then unbound by the caller) takes its place back: no contact for 5 s.
    private void Resume(int id)
    {
        _left[id] = false;
        Director.Restore(id);
        if (_step <= 0 || Hz <= 0) return;
        long until = _step + (long)PhysicsSession.GhostSeconds * Hz;
        _ghostUntil[id] = until;
        Connection.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, ParticipantId.Broadcast, _step, 0, 0), RaceEventKind.Ghosted, new ParticipantId((byte)id), (int)until));
    }

    // ---- Version et empreintes (contrat-fil.md, section 3).
    private JoinFingerprints? _expected;
    private string? _vehiclesDirectory;

    /// <summary>Une demande de 32 octets (sans version ni empreintes) est refusée (<see cref="JoinRefusal.BadVersion"/>). Faux par défaut ; vrai en UDP.</summary>
    public bool RequireFingerprints { get; set; }

    /// <summary>Empreintes attendues du solveur, du circuit et des conditions ; un champ à vérifier par demande étendue. Sans appel, seule la version du protocole est vérifiée.</summary>
    public void UseExpected(JoinFingerprints expected) => _expected = expected ?? throw new ArgumentNullException(nameof(expected));

    /// <summary>Dossier des véhicules du serveur : un véhicule absent, ou dont l'empreinte de <c>vehicle.json</c> diffère, est refusé (<see cref="JoinRefusal.UnknownVehicle"/>).</summary>
    public void UseContent(string vehiclesDirectory) => _vehiclesDirectory = vehiclesDirectory ?? throw new ArgumentNullException(nameof(vehiclesDirectory));

    private JoinRefusal? CheckFingerprints(ReadOnlySpan<byte> payload)
    {
        if (payload.Length == JoinPayloads.RequestBytes) return RequireFingerprints ? JoinRefusal.BadVersion : null;
        if (!JoinPayloads.TryReadFingerprints(payload, out JoinFingerprints? sent) || sent is null) return JoinRefusal.BadVersion;
        if (sent.ProtocolVersion != WireCodec.ProtocolVersion) return JoinRefusal.BadVersion;
        if (_expected is { } expected)
        {
            if (!sent.SolverSignature.AsSpan().SequenceEqual(expected.SolverSignature)) return JoinRefusal.BadVersion;
            if (!sent.StageSha256.AsSpan().SequenceEqual(expected.StageSha256)) return JoinRefusal.BadStage;
            if (!sent.ConditionsSha256.AsSpan().SequenceEqual(expected.ConditionsSha256)) return JoinRefusal.BadConditions;
        }
        if (_vehiclesDirectory is { } directory && !VehicleMatches(directory, sent)) return JoinRefusal.UnknownVehicle;
        return null;
    }

    private static bool VehicleMatches(string directory, JoinFingerprints sent)
    {
        string id = sent.VehicleId;
        if (id.Length == 0 || id.AsSpan().IndexOfAny(['/', '\\', ':']) >= 0 || id is "." or "..") return false;
        string file = Path.Combine(directory, id, "vehicle.json");
        if (!File.Exists(file)) return false;
        try { return Convert.ToHexStringLower(sent.VehicleSha256) == RacingGame.Session.Replay.ReplayHash.OfFile(file); }
        catch (IOException) { return false; }
    }

    private void OnJoinRequest(ParticipantId address, ReadOnlySpan<byte> payload)
    {
        if (_secrets is null || payload.Length < JoinPayloads.RequestBytes) return;
        if (!CryptographicOperations.FixedTimeEquals(payload[..JoinPayloads.KeyBytes], _sessionKey)) { Refuse(address, JoinRefusal.BadKey); return; }
        if (CheckFingerprints(payload) is { } mismatch) { Refuse(address, mismatch); return; }
        ReadOnlySpan<byte> previous = payload.Slice(JoinPayloads.KeyBytes, JoinPayloads.TokenBytes);
        bool resumed = false;
        int id;
        if (!previous.ContainsAnyExcept((byte)0))
        {
            int already = _boundTo[address.Value];
            if (already >= 0) id = already;
            else
            {
                id = FreeId();
                if (id < 0) { Refuse(address, JoinRefusal.Full); return; }
                _secrets.Fill(_tokens![id]);
                _tokenSet[id] = true;
            }
        }
        else
        {
            id = -1;
            for (int i = 0; i < _tokens!.Length && id < 0; i++)
                if (_tokenSet[i] && CryptographicOperations.FixedTimeEquals(_tokens[i], previous)) id = i;
            if (id < 0) { Refuse(address, JoinRefusal.BadToken); return; }
            if (_excluded[id]) { Refuse(address, JoinRefusal.Excluded); return; }
            resumed = true;
        }
        if (_addressOf[id] >= 0 && _addressOf[id] != address.Value) _boundTo[_addressOf[id]] = -1;
        if (_boundTo[address.Value] >= 0 && _boundTo[address.Value] != id) _addressOf[_boundTo[address.Value]] = -1;
        _addressOf[id] = address.Value;
        _boundTo[address.Value] = (short)id;
        JoinsAccepted++;
        _lastHeard[id] = _step;
        PrepareTrace(id);
        _plausibility?.Restart(id, _step);
        if (resumed) Resume(id);
        // The connection signs what it sends to this address from now on (the acceptance itself is not signed).
        if (Connection is ISignedConnection signed) signed.UseKeys(address, _tokens![id], _sessionKey);
        Span<byte> buffer = stackalloc byte[JoinPayloads.AcceptedBytes];
        int length = JoinPayloads.WriteAccepted(buffer, new ParticipantId((byte)id), _tokens![id], _step, Director.Phase, resumed);
        Connection.Post(new PayloadMessage(new MessageHeader(ParticipantId.Server, address, _step, 0, 0), PayloadKind.JoinAccepted, _step, length), buffer[..length]);
        if (_step > 0) BeginSnapshot(address, id);
    }

    // ---- Arrivée en cours de course (contrat-participants.md, section 3).
    private ServerTrack? _snapshotTrack;
    private readonly ServerTrack.SnapshotCursor[] _snapshots = new ServerTrack.SnapshotCursor[SimulatedNetwork.MaxClients];
    private readonly bool[] _snapshotActive = new bool[SimulatedNetwork.MaxClients];

    /// <summary>Morceaux de piste envoyés aux arrivées en cours de course, depuis la construction.</summary>
    public long SnapshotMessages { get; private set; }

    /// <summary>Plus grand nombre de messages de cellules (balayage et instantanés) envoyés en un pas.</summary>
    public int MaxCellMessagesInStep { get; private set; }

    // The arrival gets, in this order, the cars present (descriptions and last states), the standings, then the track in chunks over the following steps.
    private void BeginSnapshot(ParticipantId address, int id)
    {
        int slot = address.Value - JoinPayloads.FirstAddress;
        if ((uint)slot >= (uint)_snapshots.Length) return;
        _late[id] = !_introduced[id];
        _hasDescription[id] &= !_late[id];
        ai?.PostDescriptions(Connection, _step, address);
        for (int other = 0; other < ParticipantId.MaxParticipants; other++)
        {
            if (other == id || !_introduced[other] || !_hasDescription[other]) continue;
            ParticipantId from = new((byte)other);
            Connection.Post(new RaceEventMessage(new MessageHeader(ParticipantId.Server, address, _step, 0, 0), RaceEventKind.Joined, from, 1));
            Connection.Post(_description[other] with { Header = new MessageHeader(from, address, _description[other].Header.EmitStep, 0, 0) });
        }
        ai?.PostStates(Connection, _step, address);
        for (int other = 0; other < ParticipantId.MaxParticipants; other++)
        {
            if (other == id || !_introduced[other] || !_hasState[other]) continue;
            Connection.Post(_state[other] with { Header = new MessageHeader(new ParticipantId((byte)other), address, _state[other].Header.EmitStep, 0, 0) });
        }
        Director.SendStandings(Connection, _step, address);
        _snapshots[slot] = default;
        _snapshotActive[slot] = _snapshotTrack is not null;
    }

    // Sends the chunks of the track of the arrivals, at most <paramref name="budget"/> messages in all this step.
    private int ServeSnapshots(long step, int budget)
    {
        int total = 0;
        if (_snapshotTrack is not { } track) return 0;
        for (int slot = 0; slot < _snapshots.Length && total < budget; slot++)
        {
            if (!_snapshotActive[slot]) continue;
            int before = _snapshots[slot].Messages;
            track.SendSnapshot(Connection, new ParticipantId((byte)(JoinPayloads.FirstAddress + slot)), step, ref _snapshots[slot], budget - total);
            int sent = _snapshots[slot].Messages - before;
            total += sent;
            SnapshotMessages += sent;
            if (_snapshots[slot].Done) _snapshotActive[slot] = false;
        }
        return total;
    }

    // Plus petit identifiant humain libre : 0, puis au-dessus des IA.
    private int FreeId()
    {
        int aiCount = ai?.Count ?? 0;
        for (int humanIndex = 0; aiCount + humanIndex < ParticipantId.MaxParticipants; humanIndex++)
        {
            int id = humanIndex == 0 ? 0 : aiCount + humanIndex;
            if (!_tokenSet[id]) return id;
        }
        return -1;
    }

    private void Refuse(ParticipantId address, JoinRefusal reason)
    {
        JoinsRefused++;
        Span<byte> buffer = stackalloc byte[JoinPayloads.RefusedBytes];
        buffer[0] = (byte)reason;
        Connection.Post(new PayloadMessage(new MessageHeader(ParticipantId.Server, address, _step, 0, 0), PayloadKind.JoinRefused, _step, buffer.Length), buffer);
    }
}
