using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>A car seen by the drivers, in the frame of the road: station along it, lateral offset positive to the left (<c>contrat-vue.md</c>, plan 142).</summary>
public readonly record struct RaceViewCar(
    bool Present, bool IsHuman, float StationMeters, float LateralMeters,
    float SpeedAlongMps, float SpeedLateralMps, float HalfLengthMeters, float HalfWidthMeters,
    float AgeSeconds, float SigmaMeters);

/// <summary>What the race director knows of a car: flags shown to it, distance covered since the start, position (one is the leader; zero: unknown), <c>contrat-course.md</c>, plan 144.</summary>
public readonly record struct RaceViewRace(RaceFlags Flags, double ProgressMeters, int Position, bool Finished);

/// <summary>The cars around, written by the server thread before the step and read by every driver during it.</summary>
public sealed class RaceView
{
    public const int Capacity = ParticipantId.MaxParticipants;

    private static readonly RaceViewCar NoCar = default;
    private static readonly RaceViewRace NoRace = default;

    // Allocated once: neither the writes nor the reads allocate. The ring keeps the order of the last seal as the start of the next sort (nearly sorted).
    private readonly RaceViewCar[] _cars = new RaceViewCar[Capacity];
    private readonly RaceViewRace[] _race = new RaceViewRace[Capacity];
    private readonly int[] _ring = new int[Capacity];
    private readonly int[] _rank = new int[Capacity];
    private int _ringLength, _count;

    public RaceView(float lengthMeters, bool isLoop)
    {
        (LengthMeters, IsLoop) = (lengthMeters, isLoop);
        Array.Fill(_rank, -1);
    }

    public float LengthMeters { get; }
    public bool IsLoop { get; }
    /// <summary>Cars present after <see cref="Seal"/>.</summary>
    public int Count => _count;
    /// <summary>Server step of the last build, -1 before the first.</summary>
    public long BuiltAtStep { get; set; } = -1;
    /// <summary>Phase of the race at the last build.</summary>
    public RacePhase Phase { get; set; }

    /// <summary>The car of an identifier; not present for an empty or an unknown index.</summary>
    public ref readonly RaceViewCar Car(int id)
    {
        if ((uint)id >= Capacity) return ref NoCar;
        return ref _cars[id];
    }

    /// <summary>Race data of a car; the default value when nobody set it.</summary>
    public ref readonly RaceViewRace Race(int id)
    {
        if ((uint)id >= Capacity) return ref NoRace;
        return ref _race[id];
    }

    /// <summary>Every car absent, no race data, phase at its default, <see cref="Count"/> at zero. <see cref="BuiltAtStep"/> and the order of the ring are kept.</summary>
    public void Clear()
    {
        Array.Clear(_cars);
        Array.Clear(_race);
        Array.Fill(_rank, -1);
        _count = 0;
        Phase = default;
    }

    /// <summary>Writes a car (present forced to true).</summary>
    public void Set(int id, in RaceViewCar car)
    {
        if ((uint)id >= Capacity) throw new ArgumentOutOfRangeException(nameof(id));
        _cars[id] = car with { Present = true };
    }

    /// <summary>Writes the race data of a car.</summary>
    public void SetRace(int id, in RaceViewRace race)
    {
        if ((uint)id >= Capacity) throw new ArgumentOutOfRangeException(nameof(id));
        _race[id] = race;
    }

    /// <summary>Sorts the ring by increasing station (insertion sort from the previous order, ties by identifier) and counts the cars present.</summary>
    public void Seal()
    {
        // The cars of the last ring still present keep their order, then the new ones by identifier.
        uint known = 0;
        int n = 0;
        for (int k = 0; k < _ringLength; k++)
        {
            int id = _ring[k];
            if (!_cars[id].Present || (known & (1u << id)) != 0) continue;
            _ring[n++] = id;
            known |= 1u << id;
        }
        for (int id = 0; id < Capacity; id++)
            if (_cars[id].Present && (known & (1u << id)) == 0) _ring[n++] = id;
        for (int a = 1; a < n; a++)
        {
            int item = _ring[a];
            float station = _cars[item].StationMeters;
            int b = a - 1;
            while (b >= 0 && Before(item, station, _ring[b]))
            {
                _ring[b + 1] = _ring[b];
                b--;
            }
            _ring[b + 1] = item;
        }
        _ringLength = n;
        _count = n;
        Array.Fill(_rank, -1);
        for (int r = 0; r < n; r++) _rank[_ring[r]] = r;
    }

    private bool Before(int id, float station, int other)
    {
        float otherStation = _cars[other].StationMeters;
        return station < otherStation || (station == otherStation && id < other);
    }

    /// <summary>Rank of a car in the ring, -1 when absent.</summary>
    public int RankOf(int id) => (uint)id < Capacity ? _rank[id] : -1;

    /// <summary>Identifier of the car at <paramref name="rank"/>, in [0, <see cref="Count"/>[; -1 out of it.</summary>
    public int IdAtRank(int rank) => (uint)rank < (uint)_count ? _ring[rank] : -1;

    /// <summary>
    /// Station of <paramref name="toId"/> minus that of <paramref name="fromId"/>: modulo the length in ]-L/2, L/2] on a loop, the plain difference on an open course.
    /// Zero when one of the two is absent.
    /// </summary>
    public float GapAhead(int fromId, int toId)
    {
        if ((uint)fromId >= Capacity || (uint)toId >= Capacity || !_cars[fromId].Present || !_cars[toId].Present) return 0f;
        float gap = _cars[toId].StationMeters - _cars[fromId].StationMeters;
        if (IsLoop && LengthMeters > 0f) gap -= LengthMeters * MathF.Ceiling(gap / LengthMeters - 0.5f);
        return gap;
    }
}
