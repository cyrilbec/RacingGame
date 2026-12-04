using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Track;

/// <summary>
/// Quantized rubber image. The state publishes from a ring of three instances rewritten in place (no allocation on the
/// simulation thread): a reader must finish with a snapshot before two further publications.
/// </summary>
public sealed class RubberSnapshot(int version, int stationCells, int lateralCells, float halfWidthMeters, byte[] rg8)
{
    public int Version { get; internal set; } = version;
    public int StationCells { get; internal set; } = stationCells;
    public int LateralCells { get; internal set; } = lateralCells;
    public float HalfWidthMeters { get; internal set; } = halfWidthMeters;
    public byte[] Rg8 { get; } = rg8;
    /// <summary>Quantized debris channel parallel to the existing RG8 rubber/marbles image.</summary>
    public byte[] Debris8 { get; internal set; } = [];
    internal byte[] DebrisBuffer = [];
}

public sealed class TrackRubberState : RacingGame.Physics.Contracts.ISimulationStateStore
{
    /// <summary>Optional calibration tap, called with each wheel's unsaturated deposit inputs.</summary>
    public Action<float, float, float, float, float>? DepositObserved { get; set; }
    private RubberSnapshot? _latest;
    private RubberSnapshot[]? _ring;
    private int _ringNext;
    private double _lastPublished = double.NegativeInfinity;
    private int _version;
    // Debris stay absent on most stages: skip quantizing that channel (one byte per cell, about
    // 1.3 M cells at Imola) on the physics thread until some has been laid.
    private bool _hasDebris;
    public TrackRubberState(RoadAlignment road, RubberGrid initial, RubberSettings settings)
    { Road = road; Grid = initial.Clone(); Settings = settings; _hasDebris = Grid.Debris.ContainsAnyExcept(0f); }
    public RubberGrid Grid { get; private set; }
    public RubberSettings Settings { get; }
    public RoadAlignment Road { get; }
    public RubberSnapshot? Latest => Volatile.Read(ref _latest);
    /// <summary>
    /// Largest distance, in road metres, between the projected contact (station, offset) of a wheel and a cell the wheel reads or
    /// writes in one step (plan 35, contrat-grappes.md); the larger of the two axes, cells taken at their node.
    /// Along the road: <see cref="DepositFromWheel"/> writes the row of the contact (under one cell); <see cref="RubberGrid.Splat"/>
    /// (debris laid or thrown) writes rows s - sr .. s + sr with sr = ceil(radius / cell), so up to (sr + 1) cells; the bilinear
    /// <see cref="GripFactor"/> read takes rows s and s + 1 (under two cells).
    /// Across the road: the deposit writes the cells within max(half the widest tyre, half a cell) of the contact and within 0.4 m of the
    /// thrown point, <see cref="RubberSettings.MarblesThrowMeters"/> beyond it, hence MarblesThrowMeters + 0.4; the splat writes lateral
    /// cells l - lr .. l + lr with lr = ceil(radius / lateral spacing), up to (lr + 1) spacings; the read takes l and l + 1.
    /// The widest tyre is the one accepted by the tyre settings validation.
    /// </summary>
    public float AccessReachMeters
    {
        get
        {
            float stationCell = Grid.LengthMeters / Grid.StationCells;
            float spacing = 2f * Grid.HalfWidthMeters / Math.Max(1, Grid.LateralCells - 1);
            float radius = Settings.DebrisSplatRadiusMeters;
            int sr = Math.Max(1, (int)MathF.Ceiling(radius / stationCell)), lr = Math.Max(1, (int)MathF.Ceiling(radius / spacing));
            float alongRoad = (sr + 1) * stationCell;
            float acrossRoad = MathF.Max(Settings.MarblesThrowMeters + .4f, MathF.Max((lr + 1) * spacing, 2f * spacing));
            acrossRoad = MathF.Max(acrossRoad, TrackWaterState.MaxTireWidthMeters * .5f);
            return MathF.Max(MathF.Max(alongRoad, 2f * stationCell), acrossRoad);
        }
    }
    public void DepositFromWheel(float station, float offset, float lateralSlipSign, float slidingPowerW,
        float normalLoadN, float distanceRolledM, float dt, float contactWidthMeters = .3f, bool wet = false)
    {
        if (!Grid.Layout.TryLocate(station, offset, out int row, out _, out _, out _) || dt <= 0f) return;
        DepositObserved?.Invoke(station, offset, slidingPowerW, lateralSlipSign, dt);
        float rubber = MathF.Max(0f, slidingPowerW) * Settings.DepositPerJoule * dt;
        float marbles = MathF.Max(0f, slidingPowerW - Settings.MarblesThresholdWatts) * Settings.MarblesPerJoule * dt;
        float sweep = normalLoadN > 500f ? Math.Clamp(Settings.MarblesSweepPerMeter * MathF.Max(0f, distanceRolledM), 0f, 1f) : 0f;
        float rain = wet ? Math.Clamp(.02f * dt, 0f, 1f) : 0f;
        float thrown = offset + MathF.Sign(lateralSlipSign) * Settings.MarblesThrowMeters;
        float spacing = 2f * Grid.HalfWidthMeters / Math.Max(1, Grid.LateralCells - 1);
        for (int lateral = 0; lateral < Grid.LateralCells; lateral++)
        {
            float position = -Grid.HalfWidthMeters + lateral * spacing;
            bool underWheel = MathF.Abs(position - offset) <= MathF.Max(contactWidthMeters * .5f, spacing * .5f);
            bool underThrow = thrown >= -Grid.HalfWidthMeters && thrown <= Grid.HalfWidthMeters && MathF.Abs(position - thrown) <= .4f;
            if (!underWheel && !underThrow) continue;
            int index = row * Grid.LateralCells + lateral;
            if (underWheel && rubber != 0f) Grid.Rubber[index] = Math.Clamp(Grid.Rubber[index] + rubber, 0f, 1f);
            float value = Grid.Marbles[index];
            if (underWheel && sweep != 0f) value *= 1f - sweep;
            if (underThrow && marbles != 0f) value += marbles;
            if (rain != 0f) value *= 1f - rain;
            Grid.Marbles[index] = Math.Clamp(value, 0f, 1f);
            if (underWheel)
            {
                float debrisSweep = normalLoadN > 500f ? Math.Clamp(Settings.DebrisSweepPerMeter * MathF.Max(0f, distanceRolledM), 0f, 1f) : 0f;
                float debrisRain = wet ? Math.Clamp(.06f * dt, 0f, 1f) : 0f;
                Grid.Debris[index] *= (1f - debrisSweep) * (1f - debrisRain);
            }
        }
    }
    public float GripFactor(SurfaceMaterialId material, float wetness, float station, float offset)
    {
        if (material is not (SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb)) return 1f;
        Grid.Sample(station, offset, out float rubber, out float marbles, out float debris);
        RubberSurfaceCoefficients c = material == SurfaceMaterialId.Curb ? Settings.Curb : Settings.Asphalt;
        float w = Math.Clamp(wetness, 0f, 1f);
        float grip = 1f + c.DryGain * rubber * (1f - w) - c.WetLoss * rubber * w - c.MarblesLoss * marbles;
        if (debris != 0f) grip -= c.DebrisLoss * debris;
        return Math.Clamp(grip, .5f, 1.2f);
    }

    public void DepositDebris(float station, float offset, float contamination)
    {
        float amount = MathF.Max(0f, contamination) * Settings.DebrisPerContamination;
        if (amount > 0f) Volatile.Write(ref _hasDebris, true);
        Grid.Splat(station, offset, 0f, 0f, amount, Settings.DebrisSplatRadiusMeters);
    }

    public void ThrowDebris(float station, float offset, float slidingEnergyJoules)
    {
        if (Settings.DebrisThrowPerJoule <= 0f || MathF.Abs(offset) > Grid.HalfWidthMeters + Settings.DebrisSplatRadiusMeters) return;
        float edge = Math.Clamp(offset, -Grid.HalfWidthMeters, Grid.HalfWidthMeters);
        float amount = MathF.Max(0f, slidingEnergyJoules) * Settings.DebrisThrowPerJoule;
        if (amount > 0f) Volatile.Write(ref _hasDebris, true);
        Grid.Splat(station, edge, 0f, 0f, amount, Settings.DebrisSplatRadiusMeters);
    }
    /// <summary>Après une écriture directe dans <see cref="Grid"/> (banc de vérification) : le canal de débris suit la grille.</summary>
    public void RefreshDebrisPresence() => _hasDebris = Grid.Debris.ContainsAnyExcept(0f);

    public void PublishIfDue(double simulatedSeconds)
    {
        if (simulatedSeconds - _lastPublished < Settings.PublishIntervalSeconds) return;
        ReadOnlySpan<float> rubber = Grid.Rubber, marbles = Grid.Marbles, debrisAmounts = Grid.Debris;
        RubberSnapshot slot = NextSlot(rubber.Length, debrisAmounts.Length);
        byte[] bytes = slot.Rg8;
        byte[] debris = _hasDebris ? slot.DebrisBuffer : [];
        int i = 0;
        if (Vector.IsHardwareAccelerated && BitConverter.IsLittleEndian)
        {
            // Pack one cell into a word, with the rubber byte first in memory.
            Span<ushort> cells = MemoryMarshal.Cast<byte, ushort>(bytes.AsSpan());
            int width = Vector<float>.Count;
            for (; i <= cells.Length - 2 * width; i += 2 * width)
            {
                Vector<uint> low = QuantizeVector(rubber[i..]) | (QuantizeVector(marbles[i..]) << 8);
                int next = i + width;
                Vector<uint> high = QuantizeVector(rubber[next..]) | (QuantizeVector(marbles[next..]) << 8);
                Vector.Narrow(low, high).CopyTo(cells[i..]);
            }
        }
        for (; i < rubber.Length; i++)
        {
            bytes[2 * i] = Quantize(rubber[i]);
            bytes[2 * i + 1] = Quantize(marbles[i]);
        }
        QuantizeDebris(debrisAmounts, debris);
        slot.Version = ++_version;
        slot.StationCells = Grid.StationCells;
        slot.LateralCells = Grid.LateralCells;
        slot.HalfWidthMeters = Grid.HalfWidthMeters;
        slot.Debris8 = debris;
        Volatile.Write(ref _latest, slot);
        _lastPublished = simulatedSeconds;
    }

    /// <summary>The next ring instance; the ring is built again only when the grid size changes.</summary>
    private RubberSnapshot NextSlot(int cells, int debrisCells)
    {
        if (_ring is not { } ring || ring[0].Rg8.Length != cells * 2 || ring[0].DebrisBuffer.Length != debrisCells)
        {
            _ring = ring = new RubberSnapshot[3];
            for (int i = 0; i < ring.Length; i++) ring[i] = new RubberSnapshot(0, 0, 0, 0, new byte[cells * 2]) { DebrisBuffer = new byte[debrisCells] };
            _ringNext = 0;
        }
        RubberSnapshot slot = ring[_ringNext];
        _ringNext = (_ringNext + 1) % ring.Length;
        return slot;
    }

    private static void QuantizeDebris(ReadOnlySpan<float> amounts, Span<byte> output)
    {
        int i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            int width = Vector<float>.Count;
            for (; i <= output.Length - 4 * width; i += 4 * width)
            {
                Vector<ushort> low = Vector.Narrow(QuantizeVector(amounts[i..]), QuantizeVector(amounts[(i + width)..]));
                Vector<ushort> high = Vector.Narrow(QuantizeVector(amounts[(i + 2 * width)..]), QuantizeVector(amounts[(i + 3 * width)..]));
                Vector.Narrow(low, high).CopyTo(output[i..]);
            }
        }
        for (; i < output.Length; i++) output[i] = Quantize(amounts[i]);
    }

    private static Vector<uint> QuantizeVector(ReadOnlySpan<float> values)
    {
        Vector<float> clamped = Vector.Clamp(new Vector<float>(values), Vector<float>.Zero, Vector<float>.One);
        return Vector.AsVectorUInt32(Vector.ConvertToInt32(Vector.Round(clamped * 255f)));
    }

    private static byte Quantize(float value) => (byte)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
    // Snapshot (plan 29, contrat-instantane.md). Saved: the three grids, the debris flag and the publication counters.
    // Not saved: Road, Settings (configuration), DepositObserved (calibration tap), _latest/_ring (published images: _latest is dropped
    // by the load and the next PublishIfDue rewrites a ring slot from the restored grids).
    public int StateSizeBytes { get { StateWriter measure = StateWriter.Measuring(); Save(ref measure); return measure.Position; } }

    public void SaveState(Span<byte> destination)
    {
        if (destination.Length < StateSizeBytes) throw new ArgumentException("The destination is smaller than StateSizeBytes.", nameof(destination));
        StateWriter writer = new(destination);
        Save(ref writer);
    }

    public void LoadState(ReadOnlySpan<byte> source)
    {
        if (source.Length < StateSizeBytes) throw new ArgumentException("The source is smaller than StateSizeBytes.", nameof(source));
        StateReader reader = new(source);
        Load(ref reader);
    }

    internal void Save(ref StateWriter w)
    {
        Grid.Save(ref w);
        w.Write(_hasDebris); w.Write(_lastPublished); w.Write(_version); w.Write(_ringNext);
    }

    /// <summary>Copies into the existing grid (no allocation, unlike <see cref="Reset"/>).</summary>
    internal void Load(ref StateReader r)
    {
        Grid.Load(ref r);
        _hasDebris = r.ReadBoolean(); _lastPublished = r.ReadDouble(); _version = r.ReadInt32(); _ringNext = r.ReadInt32();
        Volatile.Write(ref _latest, null);
    }

    public void Reset(RubberGrid initial) { Grid = initial.Clone(); _hasDebris = Grid.Debris.ContainsAnyExcept(0f); _lastPublished = double.NegativeInfinity; Volatile.Write(ref _latest, null); }
}
