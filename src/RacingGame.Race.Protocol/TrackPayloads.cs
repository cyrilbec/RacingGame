using System.Buffers.Binary;
using RacingGame.Physics.Track;

namespace RacingGame.Race.Protocol;

/// <summary>Tailles des formats <see cref="PayloadKind.TrackJournals"/> et <see cref="PayloadKind.TrackCells"/> (contrat-piste.md, sections 4 et 5).</summary>
public static class TrackPayloads
{
    /// <summary>En-tête d'un message de journaux : <c>long FlushStep</c>, <c>byte CarCount</c>.</summary>
    public const int JournalHeaderBytes = 9;

    /// <summary>Surcoût d'un bloc de voiture : <c>byte Car</c> et trois compteurs <c>int</c>.</summary>
    public const int CarBlockBytes = 13;

    public const int VolumeBytes = 8, PassBytes = 20, RubberEntryBytes = 34;

    /// <summary>En-tête d'un message de cellules : <c>long Step</c>, <c>byte Layers</c>, <c>int Count</c>.</summary>
    public const int CellsHeaderBytes = 13;

    public const byte LayerRubber = 1, LayerWater = 2;

    /// <summary>Octets d'une cellule de gomme (indice et 3 <c>float</c>) et d'une cellule d'eau (indice et 1 <c>float</c>).</summary>
    public const int RubberCellBytes = 16, WaterCellBytes = 8;

    /// <summary>Cellules qu'un message porte au plus.</summary>
    public const int MaxCellsPerMessage = (PayloadMessage.MaxPayloadBytes - CellsHeaderBytes) / WaterCellBytes;

    /// <summary>Cellules de gomme qu'un message porte au plus.</summary>
    public const int MaxRubberCellsPerMessage = (PayloadMessage.MaxPayloadBytes - CellsHeaderBytes) / RubberCellBytes;

    /// <summary>Plus grand nombre de passes ou d'entrées de gomme d'un bloc de voiture ; dimensionne les journaux du lecteur.</summary>
    public const int MaxPassesPerBlock = (PayloadMessage.MaxPayloadBytes - JournalHeaderBytes - CarBlockBytes) / PassBytes;
    public const int MaxRubberPerBlock = (PayloadMessage.MaxPayloadBytes - JournalHeaderBytes - CarBlockBytes) / RubberEntryBytes;
}

/// <summary>
/// Sérialise les journaux d'eau et de gomme de voitures en messages <see cref="PayloadKind.TrackJournals"/> d'au plus
/// <see cref="PayloadMessage.MaxPayloadBytes"/> octets : plusieurs messages de suite au besoin, même <c>FlushStep</c>. Le tampon est alloué à la
/// construction ; l'envoi n'alloue rien.
/// </summary>
public sealed class TrackJournalWriter
{
    private readonly byte[] _buffer = new byte[PayloadMessage.MaxPayloadBytes];
    private int _position, _cars;

    /// <summary>Messages envoyés depuis la construction.</summary>
    public long Messages { get; private set; }

    /// <summary>Octets de charge utile envoyés depuis la construction.</summary>
    public long Bytes { get; private set; }

    /// <summary>
    /// Envoie les journaux non vides ; la voiture d'indice <c>i</c> porte l'identifiant <paramref name="firstCar"/> + <c>i</c>. Les journaux ne sont pas vidés.
    /// Rend le nombre de messages envoyés.
    /// </summary>
    public int Send(IRaceConnection connection, ParticipantId from, ParticipantId to, long step, long flushStep, int firstCar,
        WheelVolumeJournal[] water, RubberDepositJournal[] rubber)
    {
        int sent = 0;
        Begin(flushStep);
        for (int car = 0; car < water.Length; car++)
        {
            WheelVolumeJournal w = water[car];
            RubberDepositJournal r = rubber[car];
            int volumes = w.Count, passes = w.PassCount, entries = r.Count, v = 0, p = 0, e = 0;
            while (v < volumes || p < passes || e < entries)
            {
                int free = _buffer.Length - _position - TrackPayloads.CarBlockBytes;
                int takeVolumes = Math.Min(volumes - v, Math.Max(0, free) / TrackPayloads.VolumeBytes);
                free -= takeVolumes * TrackPayloads.VolumeBytes;
                int takePasses = Math.Min(passes - p, Math.Max(0, free) / TrackPayloads.PassBytes);
                free -= takePasses * TrackPayloads.PassBytes;
                int takeEntries = Math.Min(entries - e, Math.Max(0, free) / TrackPayloads.RubberEntryBytes);
                if (takeVolumes + takePasses + takeEntries == 0 || _cars == byte.MaxValue)
                {
                    // Plein : le message part, le bloc recommence dans le suivant.
                    sent += Flush(connection, from, to, step, flushStep);
                    continue;
                }
                WriteBlock(firstCar + car, w, v, takeVolumes, p, takePasses, r, e, takeEntries);
                v += takeVolumes; p += takePasses; e += takeEntries;
            }
        }
        return sent + Flush(connection, from, to, step, flushStep);
    }

    private void Begin(long flushStep)
    {
        _position = 0;
        _cars = 0;
        BinaryPrimitives.WriteInt64LittleEndian(_buffer.AsSpan(0, 8), flushStep);
        _position = TrackPayloads.JournalHeaderBytes;
    }

    private int Flush(IRaceConnection connection, ParticipantId from, ParticipantId to, long step, long flushStep)
    {
        if (_cars == 0) { Begin(flushStep); return 0; }
        _buffer[8] = (byte)_cars;
        connection.Post(new PayloadMessage(new MessageHeader(from, to, step, 0, 0), PayloadKind.TrackJournals, step, _position), _buffer.AsSpan(0, _position));
        Messages++;
        Bytes += _position;
        Begin(flushStep);
        return 1;
    }

    private void WriteBlock(int car, WheelVolumeJournal w, int v, int volumes, int p, int passes, RubberDepositJournal r, int e, int entries)
    {
        PayloadWriter writer = new(_buffer.AsSpan(_position));
        writer.WriteByte((byte)car);
        writer.WriteInt32(volumes);
        for (int i = 0; i < volumes; i++) writer.WriteDouble(w[v + i]);
        writer.WriteInt32(passes);
        for (int i = 0; i < passes; i++)
        {
            ref readonly WheelVolumeJournal.Pass pass = ref w.PassAt(p + i);
            writer.WriteSingle(pass.Station); writer.WriteSingle(pass.Offset); writer.WriteSingle(pass.WidthMeters);
            writer.WriteSingle(pass.SpeedMps); writer.WriteSingle(pass.Dt);
        }
        writer.WriteInt32(entries);
        for (int i = 0; i < entries; i++)
        {
            ref readonly RubberDepositJournal.Entry entry = ref r[e + i];
            writer.WriteByte((byte)entry.Kind); writer.WriteByte(entry.Wet ? (byte)1 : (byte)0);
            writer.WriteSingle(entry.Station); writer.WriteSingle(entry.Offset); writer.WriteSingle(entry.LateralSlipSign);
            writer.WriteSingle(entry.SlidingPowerW); writer.WriteSingle(entry.NormalLoadN); writer.WriteSingle(entry.DistanceRolledM);
            writer.WriteSingle(entry.Dt); writer.WriteSingle(entry.ContactWidthMeters);
        }
        _position += writer.Position;
        _cars++;
    }
}

/// <summary>Verdict de <see cref="TrackJournalReader.Inspect"/> sur un message de journaux.</summary>
public enum JournalCheck : byte { Valid = 0, Malformed = 1, ForeignCar = 2 }

/// <summary>
/// Relit des messages <see cref="PayloadKind.TrackJournals"/> et les rejoue sur une piste (eau puis gomme, voiture après voiture) par le code de
/// <see cref="TrackWaterState.ReplayJournal"/> et <see cref="TrackRubberState.ReplayJournal"/>. Journaux de travail alloués à la construction.
/// </summary>
public sealed class TrackJournalReader
{
    private readonly WheelVolumeJournal _water = new(TrackPayloads.MaxPassesPerBlock);
    private readonly RubberDepositJournal _rubber = new(TrackPayloads.MaxRubberPerBlock);

    /// <summary>
    /// Contrôle sans rien rejouer qu'un message de journaux est bien formé (mêmes bornes que <see cref="Apply"/>, aucun octet en trop, que des valeurs finies : une
    /// valeur non finie empoisonnerait la piste) et que tous ses blocs sont ceux de la voiture <paramref name="expectedCar"/> : le serveur ne relaie que cela d'un client.
    /// </summary>
    public static JournalCheck Inspect(ReadOnlySpan<byte> payload, int expectedCar)
    {
        if (payload.Length < TrackPayloads.JournalHeaderBytes) return JournalCheck.Malformed;
        PayloadReader reader = new(payload);
        reader.ReadInt64();
        int cars = reader.ReadByte();
        JournalCheck result = JournalCheck.Valid;
        for (int block = 0; block < cars; block++)
        {
            if (reader.Remaining < 5) return JournalCheck.Malformed;
            if (reader.ReadByte() != expectedCar) result = JournalCheck.ForeignCar;
            int volumes = reader.ReadInt32();
            if ((uint)volumes > WheelVolumeJournal.Capacity || reader.Remaining < volumes * TrackPayloads.VolumeBytes + 4) return JournalCheck.Malformed;
            for (int i = 0; i < volumes; i++) if (!double.IsFinite(reader.ReadDouble())) return JournalCheck.Malformed;
            int passes = reader.ReadInt32();
            if ((uint)passes > TrackPayloads.MaxPassesPerBlock || reader.Remaining < passes * TrackPayloads.PassBytes + 4) return JournalCheck.Malformed;
            for (int i = 0; i < passes * 5; i++) if (!float.IsFinite(reader.ReadSingle())) return JournalCheck.Malformed;
            int entries = reader.ReadInt32();
            if ((uint)entries > TrackPayloads.MaxRubberPerBlock || reader.Remaining < entries * TrackPayloads.RubberEntryBytes) return JournalCheck.Malformed;
            for (int i = 0; i < entries; i++)
            {
                reader.ReadByte(); reader.ReadByte();
                for (int f = 0; f < 8; f++) if (!float.IsFinite(reader.ReadSingle())) return JournalCheck.Malformed;
            }
        }
        return reader.Remaining == 0 ? result : JournalCheck.Malformed;
    }

    /// <summary>
    /// Rejoue les blocs de <paramref name="payload"/> dont la voiture n'est pas <paramref name="ignoredCar"/> (-1 : aucune). Faux si la charge utile est
    /// mal formée (ce qui précède a déjà été rejoué). <paramref name="flushStep"/> reçoit le pas de livraison demandé.
    /// </summary>
    public bool Apply(ReadOnlySpan<byte> payload, int ignoredCar, TrackWaterState? water, TrackRubberState? rubber, out long flushStep,
        TouchedCells? waterTouched = null, TouchedCells? rubberTouched = null)
    {
        flushStep = 0;
        if (payload.Length < TrackPayloads.JournalHeaderBytes) return false;
        PayloadReader reader = new(payload);
        flushStep = reader.ReadInt64();
        int cars = reader.ReadByte();
        for (int block = 0; block < cars; block++)
        {
            if (reader.Remaining < 5) return false;
            int car = reader.ReadByte();
            bool use = car != ignoredCar;
            int volumes = reader.ReadInt32();
            if ((uint)volumes > WheelVolumeJournal.Capacity || reader.Remaining < volumes * TrackPayloads.VolumeBytes + 4) return false;
            _water.Clear();
            for (int i = 0; i < volumes; i++) { double volume = reader.ReadDouble(); if (use && water is not null) _water.Add(volume); }
            int passes = reader.ReadInt32();
            if ((uint)passes > TrackPayloads.MaxPassesPerBlock || reader.Remaining < passes * TrackPayloads.PassBytes + 4) return false;
            for (int i = 0; i < passes; i++)
            {
                float station = reader.ReadSingle(), offset = reader.ReadSingle(), width = reader.ReadSingle(), speed = reader.ReadSingle(), dt = reader.ReadSingle();
                if (use && water is not null) _water.AddPass(station, offset, width, speed, dt);
            }
            int entries = reader.ReadInt32();
            if ((uint)entries > TrackPayloads.MaxRubberPerBlock || reader.Remaining < entries * TrackPayloads.RubberEntryBytes) return false;
            _rubber.Clear();
            for (int i = 0; i < entries; i++)
            {
                RubberDepositJournal.Entry entry = new() { Kind = (RubberDepositJournal.EntryKind)reader.ReadByte(), Wet = reader.ReadByte() != 0 };
                entry.Station = reader.ReadSingle(); entry.Offset = reader.ReadSingle(); entry.LateralSlipSign = reader.ReadSingle();
                entry.SlidingPowerW = reader.ReadSingle(); entry.NormalLoadN = reader.ReadSingle(); entry.DistanceRolledM = reader.ReadSingle();
                entry.Dt = reader.ReadSingle(); entry.ContactWidthMeters = reader.ReadSingle();
                if (use && rubber is not null && entry.Kind <= RubberDepositJournal.EntryKind.Throw) _rubber.Add(in entry);
            }
            if (use && water is not null) water.ReplayJournal(_water, waterTouched);
            if (use && rubber is not null) rubber.ReplayJournal(_rubber, rubberTouched);
            _water.Clear();
            _rubber.Clear();
        }
        return true;
    }
}

/// <summary>Assemble un message <see cref="PayloadKind.TrackCells"/> : une couche (gomme ou eau), des cellules à la suite. Tampon alloué à la construction.</summary>
public sealed class TrackCellsBuilder
{
    private readonly byte[] _buffer = new byte[PayloadMessage.MaxPayloadBytes];
    private byte _layers;
    private int _count;

    public int Count => _count;

    /// <summary>Vrai si une cellule de plus ne tient plus.</summary>
    public bool IsFull => _buffer.Length - TrackPayloads.CellsHeaderBytes - _count * CellBytes < CellBytes;

    private int CellBytes => _layers == TrackPayloads.LayerRubber ? TrackPayloads.RubberCellBytes : TrackPayloads.WaterCellBytes;

    public void Begin(long step, byte layers)
    {
        _layers = layers;
        _count = 0;
        BinaryPrimitives.WriteInt64LittleEndian(_buffer.AsSpan(0, 8), step);
        _buffer[8] = layers;
    }

    public void AddRubber(int index, in RubberCell cell)
    {
        PayloadWriter writer = new(_buffer.AsSpan(TrackPayloads.CellsHeaderBytes + _count * TrackPayloads.RubberCellBytes));
        writer.WriteInt32(index); writer.WriteSingle(cell.Rubber); writer.WriteSingle(cell.Marbles); writer.WriteSingle(cell.Debris);
        _count++;
    }

    public void AddWater(int index, in WaterCell cell)
    {
        PayloadWriter writer = new(_buffer.AsSpan(TrackPayloads.CellsHeaderBytes + _count * TrackPayloads.WaterCellBytes));
        writer.WriteInt32(index); writer.WriteSingle(cell.DepthMeters);
        _count++;
    }

    /// <summary>Les octets du message même sans cellule (le dernier morceau d'un instantané de la piste, repéré par son <c>Step</c> négatif).</summary>
    public ReadOnlySpan<byte> FinishAlways()
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.AsSpan(9, 4), _count);
        return _buffer.AsSpan(0, TrackPayloads.CellsHeaderBytes + _count * CellBytes);
    }

    /// <summary>Les octets du message ; vide (longueur 0) s'il n'y a aucune cellule.</summary>
    public ReadOnlySpan<byte> Finish()
    {
        if (_count == 0) return default;
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.AsSpan(9, 4), _count);
        return _buffer.AsSpan(0, TrackPayloads.CellsHeaderBytes + _count * CellBytes);
    }
}

/// <summary>Relit un message <see cref="PayloadKind.TrackCells"/> dans des tampons fournis (aucune allocation).</summary>
public static class TrackCellsReader
{
    /// <summary>
    /// Relit les cellules ; rend leur nombre, ou -1 si la charge utile est mal formée ou si les tampons sont trop petits. Selon <paramref name="layers"/>,
    /// <paramref name="rubber"/> ou <paramref name="water"/> reçoit les valeurs.
    /// </summary>
    public static int Read(ReadOnlySpan<byte> payload, out long step, out byte layers, Span<int> indices, Span<RubberCell> rubber, Span<WaterCell> water)
    {
        step = 0; layers = 0;
        if (payload.Length < TrackPayloads.CellsHeaderBytes) return -1;
        PayloadReader reader = new(payload);
        step = reader.ReadInt64();
        layers = reader.ReadByte();
        int count = reader.ReadInt32();
        bool isRubber = layers == TrackPayloads.LayerRubber;
        if (!isRubber && layers != TrackPayloads.LayerWater) return -1;
        int size = isRubber ? TrackPayloads.RubberCellBytes : TrackPayloads.WaterCellBytes;
        if ((uint)count > indices.Length || count > (isRubber ? rubber.Length : water.Length) || reader.Remaining < count * size) return -1;
        for (int i = 0; i < count; i++)
        {
            indices[i] = reader.ReadInt32();
            if (isRubber) rubber[i] = new RubberCell(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            else water[i] = new WaterCell(reader.ReadSingle());
        }
        return count;
    }
}
