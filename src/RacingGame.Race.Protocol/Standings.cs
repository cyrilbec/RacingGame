using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Race.Protocol;

/// <summary>Drapeaux montrés au joueur local.</summary>
[Flags]
public enum RaceFlags : byte { None = 0, Green = 1, Yellow = 2, Blue = 4, Chequered = 8 }

/// <summary>Ligne du classement : un participant, sa position (1 = premier) et ses écarts.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct StandingsEntry
{
    public byte Participant, Position;
    public short LapsCompleted;
    public byte Finished, Warnings;
    public short GapAheadLaps;
    public int GapAheadMs;
    public short GapLeaderLaps;
    public int GapLeaderMs;
    public int PenaltyMs;
    /// <summary>Avancement dans le tour courant, de 0 à 1 (origine : la ligne de départ).</summary>
    public float LapProgress01;
}

[InlineArray(ParticipantId.MaxParticipants)]
public struct StandingsEntries
{
    private StandingsEntry _first;
}

/// <summary>Classement complet à un pas, trié par position. Préalloué dans un <see cref="StandingsPool"/>.</summary>
public sealed class StandingsTable
{
    public RacePhase Phase;
    /// <summary>Feux allumés, de 0 à 5.</summary>
    public byte LightsOn;
    /// <summary><see cref="RaceFlags"/> du joueur local.</summary>
    public byte LocalFlags;
    public short TotalLaps;
    public byte Count;
    public long Step;
    /// <summary>Pas du damier, -1 avant.</summary>
    public long ChequeredStep = -1;
    public StandingsEntries Entries;

    /// <summary>En-tête sérialisé : phase, feux, drapeaux (1 octet chacun), tours (2), nombre d'entrées (1), pas et pas du damier (8 chacun).</summary>
    public const int HeaderBytes = 3 + 2 + 1 + 8 + 8;

    /// <summary>Entrée sérialisée, champs dans l'ordre de déclaration.</summary>
    public const int EntryBytes = 1 + 1 + 2 + 1 + 1 + 2 + 4 + 2 + 4 + 4 + 4;

    /// <summary>Taille d'une table pleine (32 entrées) sérialisée ; une table de <see cref="Count"/> entrées en prend <see cref="HeaderBytes"/> + <see cref="Count"/> × <see cref="EntryBytes"/>.</summary>
    public const int SerializedBytes = HeaderBytes + ParticipantId.MaxParticipants * EntryBytes;

    /// <summary>Octets de cette table une fois sérialisée.</summary>
    public int SerializedLength => HeaderBytes + Math.Min((int)Count, ParticipantId.MaxParticipants) * EntryBytes;

    public void Write(ref PayloadWriter writer)
    {
        int count = Math.Min((int)Count, ParticipantId.MaxParticipants);
        writer.WriteByte((byte)Phase);
        writer.WriteByte(LightsOn);
        writer.WriteByte(LocalFlags);
        writer.WriteInt16(TotalLaps);
        writer.WriteByte((byte)count);
        writer.WriteInt64(Step);
        writer.WriteInt64(ChequeredStep);
        ReadOnlySpan<StandingsEntry> entries = Entries;
        for (int i = 0; i < count; i++)
        {
            ref readonly StandingsEntry e = ref entries[i];
            writer.WriteByte(e.Participant);
            writer.WriteByte(e.Position);
            writer.WriteInt16(e.LapsCompleted);
            writer.WriteByte(e.Finished);
            writer.WriteByte(e.Warnings);
            writer.WriteInt16(e.GapAheadLaps);
            writer.WriteInt32(e.GapAheadMs);
            writer.WriteInt16(e.GapLeaderLaps);
            writer.WriteInt32(e.GapLeaderMs);
            writer.WriteInt32(e.PenaltyMs);
            writer.WriteSingle(e.LapProgress01);
        }
    }

    /// <summary>Relit une table écrite par <see cref="Write"/> dans cette instance (les entrées au-delà de <see cref="Count"/> sont remises à zéro).</summary>
    public void Read(ref PayloadReader reader)
    {
        Phase = (RacePhase)reader.ReadByte();
        LightsOn = reader.ReadByte();
        LocalFlags = reader.ReadByte();
        TotalLaps = reader.ReadInt16();
        Count = Math.Min(reader.ReadByte(), (byte)ParticipantId.MaxParticipants);
        Step = reader.ReadInt64();
        ChequeredStep = reader.ReadInt64();
        Entries = default;
        Span<StandingsEntry> entries = Entries;
        for (int i = 0; i < Count; i++)
        {
            ref StandingsEntry e = ref entries[i];
            e.Participant = reader.ReadByte();
            e.Position = reader.ReadByte();
            e.LapsCompleted = reader.ReadInt16();
            e.Finished = reader.ReadByte();
            e.Warnings = reader.ReadByte();
            e.GapAheadLaps = reader.ReadInt16();
            e.GapAheadMs = reader.ReadInt32();
            e.GapLeaderLaps = reader.ReadInt16();
            e.GapLeaderMs = reader.ReadInt32();
            e.PenaltyMs = reader.ReadInt32();
            e.LapProgress01 = reader.ReadSingle();
        }
    }

    public void Clear()
    {
        Phase = RacePhase.Free;
        LightsOn = 0;
        LocalFlags = 0;
        TotalLaps = 0;
        Count = 0;
        Step = 0;
        ChequeredStep = -1;
    }
}

/// <summary>
/// Emplacements préalloués de <see cref="StandingsTable"/>. Un seul thread : celui de la simulation. Un pool vide est compté dans
/// <see cref="EmptyCount"/> et <see cref="Rent"/> rend -1 (le classement est ignoré).
/// </summary>
public sealed class StandingsPool
{
    private readonly StandingsTable[] _slots;
    private readonly bool[] _rented;

    public StandingsPool(int slots)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(slots);
        _slots = new StandingsTable[slots];
        _rented = new bool[slots];
        for (int i = 0; i < slots; i++) _slots[i] = new StandingsTable();
    }

    public int Count => _slots.Length;

    /// <summary>Fois où <see cref="Rent"/> n'a trouvé aucun emplacement libre.</summary>
    public long EmptyCount { get; private set; }

    public StandingsTable this[int slot] => _slots[slot];

    /// <summary>Premier emplacement libre, ou -1 (compté).</summary>
    public int Rent()
    {
        for (int i = 0; i < _rented.Length; i++)
        {
            if (_rented[i]) continue;
            _rented[i] = true;
            return i;
        }
        EmptyCount++;
        return -1;
    }

    /// <summary>Vide l'emplacement et le rend.</summary>
    public void Return(int slot)
    {
        if ((uint)slot >= (uint)_slots.Length) return;
        _slots[slot].Clear();
        _rented[slot] = false;
    }

    /// <summary>Tous les emplacements libres et vides.</summary>
    public void Reset()
    {
        for (int i = 0; i < _slots.Length; i++) { _slots[i].Clear(); _rented[i] = false; }
    }
}

/// <summary>Classement publié par le serveur ; <see cref="Slot"/> désigne un emplacement du <see cref="StandingsPool"/>, que le receveur rend.</summary>
public readonly record struct StandingsMessage(MessageHeader Header, long Step, int Slot) : IRaceMessage;
