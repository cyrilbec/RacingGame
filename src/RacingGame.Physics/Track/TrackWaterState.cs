using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Numerics;
using RacingGame.Physics.Threading;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Track;

/// <summary>Cumulated volumes (m³) since the last <see cref="TrackWaterState.Reset"/>: stock change = rain − edge − evaporated − wheel.</summary>
public readonly record struct WaterBudget(double RainCubicMeters, double EdgeOutCubicMeters, double EvaporatedCubicMeters, double WheelRemovedCubicMeters);

/// <summary>R8 per cell: 255 · √(h / 5 mm), bounded. Version increases with each publication.</summary>
public sealed class WaterSnapshot(int version, RoadGridLayout layout, byte[] r8, float intensity, float cloudCover01, float offRoadDepthMeters)
{
    // The state publishes from a ring of three instances rewritten in place: no allocation on the simulation thread.
    public int Version { get; internal set; } = version;
    public RoadGridLayout Layout { get; } = layout;
    public byte[] R8 { get; } = r8;
    public float Intensity { get; internal set; } = intensity;
    public float CloudCover01 { get; internal set; } = cloudCover01;
    public float OffRoadDepthMeters { get; internal set; } = offRoadDepthMeters;
}

/// <summary>
/// Water on the track in road coordinates (cells on the nodes of the drainage map): rain, sheet runoff (Manning) along the
/// slope of the filled surface, puddles held by the basin capacity, evaporation and wheel passes. The solver step is the only
/// writer; the wheels write through <see cref="ApplyWheelPass"/> only.
/// </summary>
public sealed class TrackWaterState : RacingGame.Physics.Contracts.ISimulationStateStore
{
    private const int ChunkStations = 256, MaxSubSteps = 32, FromWeatherSteps = 180;
    private const float MaxCourant = .5f, FromWeatherStepSeconds = 10f, FromWeatherCourant = .9f, MinFlowDepth = 5.9604645e-8f /* 2^-24 */, SnapshotFullDepthMeters = .005f;
    private const double WaterDensity = 1000d;

    private const float OneThird = 1f / 3f, FluxLimit = .999f;
    private const int CbrtBias = 710235477; // 2/3 of the bit pattern of 1.0f

    private readonly RoadGridLayout _layout;
    private readonly int _stations, _laterals;
    private readonly bool _loop;
    private readonly float _stationStep, _lateralStep, _cellAreaSquareMeters;
    private readonly float[] _depth, _capacity, _velocityStation, _velocityLateral, _fluxStation, _fluxLateral;
    private readonly WeatherTimeline _weather;
    private double _rain, _edge, _evaporated, _wheel, _lastPublished = double.NegativeInfinity;
    private int _version;
    private WaterSnapshot? _latest;
    private WaterSnapshot[]? _ring;
    private int _ringNext;

    public TrackWaterState(RoadAlignment road, TrackDrainageMap drainage, TrackWaterSettings settings, WeatherTimeline weather)
    {
        ArgumentNullException.ThrowIfNull(road); ArgumentNullException.ThrowIfNull(drainage);
        ArgumentNullException.ThrowIfNull(settings); ArgumentNullException.ThrowIfNull(weather);
        settings.Validate();
        Settings = settings; _weather = weather; _layout = drainage.Layout; Road = road;
        _stations = _layout.StationCells; _laterals = _layout.LateralCells;
        _loop = Vector2.Distance(road.Frames[0].XY, road.Frames[^1].XY) < 10f;
        _stationStep = _layout.LengthMeters / _stations;
        _lateralStep = 2 * _layout.HalfWidthMeters / Math.Max(1, _laterals - 1);
        _cellAreaSquareMeters = _stationStep * _lateralStep;
        int count = checked(_stations * _laterals), chunk = Math.Min(_stations, ChunkStations) * _laterals;
        _depth = new float[count]; _capacity = drainage.CapacityMeters.ToArray();
        // Water held by the surface texture does not run off: it adds to the basin capacity and only evaporates.
        for (int i = 0; i < count; i++) _capacity[i] += settings.TextureRetentionMeters;
        _velocityStation = new float[count]; _velocityLateral = new float[count];
        _fluxStation = new float[chunk]; _fluxLateral = new float[chunk];
        // Velocity = h_f^(2/3) · √max(|∇z|, Smin) / n along the downhill direction, split per axis and stored in cells per second per m^(2/3).
        // Smin: the water surface of a flow is never flatter than that, so flooded flats still spill over their rim.
        ReadOnlySpan<float> slopeStation = drainage.SlopeStation, slopeLateral = drainage.SlopeLateral;
        for (int i = 0; i < count; i++)
        {
            float magnitude = MathF.Sqrt(slopeStation[i] * slopeStation[i] + slopeLateral[i] * slopeLateral[i]);
            if (magnitude < 1e-7f) continue;
            float factor = MathF.Sqrt(MathF.Max(magnitude, settings.MinHydraulicSlope)) / (settings.ManningN * magnitude);
            _velocityStation[i] = -slopeStation[i] * factor / _stationStep;
            _velocityLateral[i] = -slopeLateral[i] * factor / _lateralStep;
        }
    }

    public TrackWaterSettings Settings { get; }
    /// <summary>The road the cells are laid on: the solver projects each wheel on it.</summary>
    public RoadAlignment Road { get; }
    public RoadGridLayout Layout => _layout;
    public float OffRoadDepthMeters { get; private set; }
    public WaterBudget Budget => new(_rain, _edge, _evaporated, _wheel);
    public WaterSnapshot? Latest => Volatile.Read(ref _latest);
    /// <summary>
    /// Largest distance, in road metres, between the projected contact (station, offset) of a wheel and a cell the wheel reads or
    /// writes in one step. Written from <see cref="ApplyWheelPass"/> and <see cref="DepthMeters"/>:
    /// along the road the pass writes the row round(station / step) (at most half a step away) and the bilinear read takes the rows
    /// s and s + 1 (at most one step); across the road the pass writes <c>low - 1 .. high + 1</c>, with low and high within half the
    /// tyre width of the contact (cells rounded inwards), so at most half the widest tyre plus one lateral step away (1.5 steps for a
    /// width under one cell), and the read takes l and l + 1. The bound takes the widest tyre accepted by the tyre settings validation
    /// and two lateral steps beyond its half width, which also absorbs the 1e-4 cell tolerance.
    /// </summary>
    public float AccessReachMeters
    {
        get
        {
            float lateral = MaxTireWidthMeters * .5f + 2f * _lateralStep;
            return MathF.Max(_stationStep, lateral);
        }
    }

    /// <summary>Widest tyre (m) the tyre settings accept (<c>TireModelSettings</c> validation), for the access reach.</summary>
    internal const float MaxTireWidthMeters = .45f;

    [ThreadStatic] private static WheelVolumeJournal? _journalOnThisThread;
    /// <summary>Journal of the current thread: when set, <see cref="ApplyWheelPass"/> adds the volume it throws to it instead of the cumulated wheel volume.</summary>
    public static WheelVolumeJournal? JournalOnThisThread { get => _journalOnThisThread; set => _journalOnThisThread = value; }

    /// <summary>
    /// Adds the journal to the cumulated wheel volume in the order of its entries, then plays its deferred wheel passes in order through the code of
    /// <see cref="ApplyWheelPass"/>, then empties it. <paramref name="touched"/> receives the cells a pass may have written.
    /// </summary>
    public void ReplayJournal(WheelVolumeJournal journal, TouchedCells? touched = null)
    {
        for (int i = 0; i < journal.Count; i++) _wheel += journal[i];
        for (int i = 0; i < journal.PassCount; i++)
        {
            ref readonly WheelVolumeJournal.Pass pass = ref journal.PassAt(i);
            WheelPass(pass.Station, pass.Offset, pass.WidthMeters, pass.SpeedMps, pass.Dt, null, touched);
        }
        journal.Clear();
    }

    /// <summary>The cell of the grid at <paramref name="cell"/> (station × lateral cells + lateral): every persistent field.</summary>
    public WaterCell ReadCell(int cell) => new(_depth[cell]);

    /// <summary>Writes the cells as read by <see cref="ReadCell"/>; the other state (volumes, off-road depth) is not touched.</summary>
    public void WriteCells(ReadOnlySpan<int> cells, ReadOnlySpan<WaterCell> values)
    {
        if (cells.Length != values.Length) throw new ArgumentException("One value per cell.", nameof(values));
        for (int i = 0; i < cells.Length; i++) _depth[cells[i]] = values[i].DepthMeters;
    }

    /// <summary>Number of cells of the grid.</summary>
    public int CellCount => _depth.Length;

    /// <summary>Area of one cell (m²), to turn depths into volumes.</summary>
    public float CellAreaSquareMeters => _cellAreaSquareMeters;
    public ReadOnlySpan<float> Depths => _depth;

    /// <summary>Total stored volume (m³).</summary>
    public double StockCubicMeters()
    {
        double sum = 0;
        foreach (float value in _depth) sum += value;
        return sum * _cellAreaSquareMeters;
    }

    public static float Wetness(float depthMeters, float referenceMeters)
        => depthMeters <= 0f ? 0f : 1f - MathF.Exp(-depthMeters / referenceMeters);

    // Snapshot. Saved: depths, cumulated volumes, off-road depth and the publication counters.
    // Not saved: _layout, _capacity, _velocity*, _stations... (configuration built by the constructor), _fluxStation/_fluxLateral
    // (rewritten by ComputeFlux before ApplyFlux reads them), _latest/_ring (published images: _latest is dropped by the load and
    // the next PublishIfDue rewrites a ring slot from the restored depths).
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
        w.WriteArray(_depth);
        w.Write(_rain); w.Write(_edge); w.Write(_evaporated); w.Write(_wheel); w.Write(_lastPublished);
        w.Write(OffRoadDepthMeters); w.Write(_version); w.Write(_ringNext);
    }

    internal void Load(ref StateReader r)
    {
        r.ReadArray(_depth);
        _rain = r.ReadDouble(); _edge = r.ReadDouble(); _evaporated = r.ReadDouble(); _wheel = r.ReadDouble(); _lastPublished = r.ReadDouble();
        OffRoadDepthMeters = r.ReadSingle(); _version = r.ReadInt32(); _ringNext = r.ReadInt32();
        Volatile.Write(ref _latest, null);
    }

    public void Reset(InitialTrackWater initial)
    {
        _rain = _edge = _evaporated = _wheel = 0; _lastPublished = double.NegativeInfinity;
        Volatile.Write(ref _latest, null);
        float film = initial switch { InitialTrackWater.Damp => .00005f, InitialTrackWater.Wet => .0005f, InitialTrackWater.Soaked => .0015f, _ => 0f };
        float fill = initial switch { InitialTrackWater.Wet => .5f, InitialTrackWater.Soaked => 1f, _ => 0f };
        for (int i = 0; i < _depth.Length; i++) _depth[i] = film > 0f || fill > 0f ? film + (_capacity[i] - Settings.TextureRetentionMeters) * fill : 0f;
        OffRoadDepthMeters = MathF.Min(film, Settings.OffRoadHoldMeters);
        if (initial != InitialTrackWater.FromWeather) return;

        // Loading-time equilibrium: 30 min of the first key, without wheels.
        OffRoadDepthMeters = 0f;
        WeatherSample sample = _weather.Evaluate(_weather.Keys[0].TimeSeconds);
        if (sample.RainRateMmPerH <= 0f) return;
        float rain = sample.RainRateMmPerH / 3.6e6f * FromWeatherStepSeconds, evaporation = EvaporationMmPerHour(in sample) / 3.6e6f * FromWeatherStepSeconds;
        for (int step = 0; step < FromWeatherSteps; step++)
        {
            AdvanceRange(0, _stations, FromWeatherStepSeconds, rain, evaporation, FromWeatherCourant);
            UpdateOffRoad(in sample, FromWeatherStepSeconds);
        }
        _rain = _edge = _evaporated = _wheel = 0;
    }

    /// <summary>Imposes a uniform depth on every cell and beyond the band (scenarios and tools; not part of the step).</summary>
    public void Fill(float depthMeters)
    {
        if (!float.IsFinite(depthMeters) || depthMeters < 0f) throw new ArgumentOutOfRangeException(nameof(depthMeters));
        _depth.AsSpan().Fill(depthMeters);
        OffRoadDepthMeters = MathF.Min(depthMeters, Settings.OffRoadHoldMeters);
        _rain = _edge = _evaporated = _wheel = 0; _lastPublished = double.NegativeInfinity;
        Volatile.Write(ref _latest, null);
    }

    /// <summary>
    /// Updates one slice of stations (rain, runoff, evaporation) so that the whole grid is updated every
    /// <see cref="TrackWaterSettings.SliceSeconds"/>; the slice is a function of the simulated time.
    /// </summary>
    public void Step(double simulatedSeconds, float dt)
    {
        if (!(dt > 0f)) return;
        WeatherSample sample = _weather.Evaluate(simulatedSeconds);
        float timeScale = (float)_weather.TimeScale;
        int slices = Math.Max(1, (int)MathF.Round(Settings.SliceSeconds / dt));
        int slice = (int)((((long)Math.Round(simulatedSeconds / dt) % slices) + slices) % slices);
        float sliceWeatherSeconds = slices * dt * timeScale;
        int first = (int)((long)slice * _stations / slices), last = (int)((long)(slice + 1) * _stations / slices);
        if (last > first)
            AdvanceRange(first, last, sliceWeatherSeconds, sample.RainRateMmPerH / 3.6e6f * sliceWeatherSeconds, EvaporationMmPerHour(in sample) / 3.6e6f * sliceWeatherSeconds, MaxCourant);
        UpdateOffRoad(in sample, dt * timeScale);
    }

    /// <summary>Drying power of the air; fades out as the rain reaches <see cref="TrackWaterSettings.EvaporationRainSuppressionMmPerHour"/> (saturated air).</summary>
    private float EvaporationMmPerHour(in WeatherSample sample)
        => Settings.EvaporationMmPerHourAt20C * (1f + 1.5f * (1f - sample.CloudCover01)) * MathF.Pow(2f, (sample.AirTemperatureC - 20f) / 10f)
            * (1f - MathF.Min(1f, sample.RainRateMmPerH / Settings.EvaporationRainSuppressionMmPerHour));

    private void UpdateOffRoad(in WeatherSample sample, float weatherSeconds)
    {
        float rate = (sample.RainRateMmPerH - EvaporationMmPerHour(in sample) - Settings.OffRoadInfiltrationMmPerHour) / 3.6e6f;
        OffRoadDepthMeters = Math.Clamp(OffRoadDepthMeters + rate * weatherSeconds, 0f, Settings.OffRoadHoldMeters);
    }

    private void AdvanceRange(int first, int last, float weatherSeconds, float rainMeters, float evaporationMeters, float maxCourant)
    {
        for (int start = first; start < last; start += ChunkStations)
            AdvanceChunk(start, Math.Min(last, start + ChunkStations), weatherSeconds, rainMeters, evaporationMeters, maxCourant);
    }

    private void AdvanceChunk(int first, int last, float weatherSeconds, float rainMeters, float evaporationMeters, float maxCourant)
    {
        // Rain and evaporation are applied while the fluxes are computed; fluxes go to a buffer first, then are applied:
        // the result does not depend on the traversal order.
        float courant = ComputeFlux(first, last, weatherSeconds, true, rainMeters, evaporationMeters);
        int sub = courant > maxCourant ? Math.Min(MaxSubSteps, (int)MathF.Ceiling(courant / maxCourant)) : 1;
        if (sub > 1) ComputeFlux(first, last, weatherSeconds / sub, false, 0f, 0f);
        for (int k = 0; ; )
        {
            ApplyFlux(first, last);
            if (++k >= sub) break;
            ComputeFlux(first, last, weatherSeconds / sub, false, 0f, 0f);
        }
    }

    /// <summary>
    /// Fills the flux buffer (signed depth moved towards +index) and returns the largest fraction of a cell crossed. With
    /// <paramref name="source"/>, rain and evaporation are applied to the depths first. Lanes and the scalar tail run the same operations.
    /// </summary>
    private float ComputeFlux(int first, int last, float seconds, bool source, float rainMeters, float evaporationMeters)
    {
        float[] depth = _depth, capacity = _capacity, vs = _velocityStation, vl = _velocityLateral, fluxS = _fluxStation, fluxL = _fluxLateral;
        int begin = first * _laterals, count = (last - first) * _laterals, width = Vector<float>.Count, k = 0;
        Vector<float> rainV = new(rainMeters), evaporationV = new(evaporationMeters), secondsV = new(seconds), minV = new(MinFlowDepth), limitV = new(FluxLimit);
        Vector<float> largestV = Vector<float>.Zero, evaporatedV = Vector<float>.Zero;
        ref float depthRef = ref MemoryMarshal.GetArrayDataReference(depth), capacityRef = ref MemoryMarshal.GetArrayDataReference(capacity);
        ref float vsRef = ref MemoryMarshal.GetArrayDataReference(vs), vlRef = ref MemoryMarshal.GetArrayDataReference(vl);
        ref float fluxSRef = ref MemoryMarshal.GetArrayDataReference(fluxS), fluxLRef = ref MemoryMarshal.GetArrayDataReference(fluxL);
        for (; k <= count - width; k += width)
        {
            nuint at = (nuint)(begin + k), buffer = (nuint)k;
            Vector<float> h = Vector.LoadUnsafe(ref depthRef, at);
            if (source)
            {
                Vector<float> value = h + rainV, taken = Vector.Min(value, evaporationV);
                h = value - taken; evaporatedV += taken;
                h.StoreUnsafe(ref depthRef, at);
            }
            Vector<float> free = h - Vector.LoadUnsafe(ref capacityRef, at);
            Vector<int> active = Vector.GreaterThan(free, minV);
            Vector<float> power = Pow23(Vector.Max(free, minV)) * secondsV;
            Vector<float> fs = power * Vector.LoadUnsafe(ref vsRef, at), fl = power * Vector.LoadUnsafe(ref vlRef, at);
            Vector<float> total = Vector.ConditionalSelect(active, Vector.Abs(fs) + Vector.Abs(fl), Vector<float>.Zero);
            largestV = Vector.Max(largestV, total);
            Vector<float> moveS = free * fs, moveL = free * fl;
            if (Vector.GreaterThanAny(total, limitV))
            {
                Vector<float> scale = Vector.Min(Vector<float>.One, limitV / Vector.Max(total, new Vector<float>(1e-30f)));
                moveS *= scale; moveL *= scale;
            }
            Vector.ConditionalSelect(active, moveS, Vector<float>.Zero).StoreUnsafe(ref fluxSRef, buffer);
            Vector.ConditionalSelect(active, moveL, Vector<float>.Zero).StoreUnsafe(ref fluxLRef, buffer);
        }
        float largest = 0f, evaporated = Vector.Sum(evaporatedV);
        for (int lane = 0; lane < width; lane++) largest = MathF.Max(largest, largestV[lane]);
        for (; k < count; k++)
        {
            int i = begin + k;
            float h = depth[i];
            if (source)
            {
                float value = h + rainMeters, taken = MathF.Min(value, evaporationMeters);
                h = value - taken; evaporated += taken; depth[i] = h;
            }
            float free = h - capacity[i], moveS = 0f, moveL = 0f;
            if (free > MinFlowDepth)
            {
                float power = Pow23(free) * seconds, fs = power * vs[i], fl = power * vl[i], total = MathF.Abs(fs) + MathF.Abs(fl);
                largest = MathF.Max(largest, total);
                moveS = free * fs; moveL = free * fl;
                if (total > FluxLimit) { float scale = FluxLimit / total; moveS *= scale; moveL *= scale; }
            }
            fluxS[k] = moveS; fluxL[k] = moveL;
        }
        if (source)
        {
            _rain += (double)rainMeters * count * _cellAreaSquareMeters;
            _evaporated += evaporated * (double)_cellAreaSquareMeters;
        }
        return largest;
    }

    /// <summary>x^(2/3) for x &gt; 0: bit-trick cube root refined by two Newton steps (error below 1e-5).</summary>
    internal static float Pow23(float x)
    {
        float y = BitConverter.Int32BitsToSingle((int)((float)BitConverter.SingleToInt32Bits(x) * OneThird) + CbrtBias);
        y = (y + y + x / (y * y)) * OneThird;
        y = (y + y + x / (y * y)) * OneThird;
        return y * y;
    }

    private static Vector<float> Pow23(Vector<float> x)
    {
        Vector<float> y = Vector.AsVectorSingle(Vector.ConvertToInt32(Vector.ConvertToSingle(Vector.AsVectorInt32(x)) * OneThird) + new Vector<int>(CbrtBias));
        y = (y + y + x / (y * y)) * OneThird;
        y = (y + y + x / (y * y)) * OneThird;
        return y * y;
    }

    /// <summary>Applies the buffered fluxes: each cell loses what it sends and gains what its neighbours send it.</summary>
    private void ApplyFlux(int first, int last)
    {
        int laterals = _laterals, rows = last - first, width = Vector<float>.Count;
        float[] depth = _depth, fluxS = _fluxStation, fluxL = _fluxLateral;
        ref float depthRef = ref MemoryMarshal.GetArrayDataReference(depth), fluxSRef = ref MemoryMarshal.GetArrayDataReference(fluxS), fluxLRef = ref MemoryMarshal.GetArrayDataReference(fluxL);
        double edge = 0;
        for (int r = 0; r < rows; r++)
        {
            int cell = (first + r) * laterals, flux = r * laterals, previous = flux - laterals, next = flux + laterals;
            bool hasPrevious = r > 0, hasNext = r < rows - 1;
            int vectorEnd = 1;
            for (; vectorEnd + width <= laterals - 1; vectorEnd += width)
            {
                nuint own = (nuint)(flux + vectorEnd), at = (nuint)(cell + vectorEnd);
                Vector<float> loss = Vector.Abs(Vector.LoadUnsafe(ref fluxSRef, own)) + Vector.Abs(Vector.LoadUnsafe(ref fluxLRef, own));
                Vector<float> inStation = (hasPrevious ? Vector.Max(Vector.LoadUnsafe(ref fluxSRef, own - (nuint)laterals), Vector<float>.Zero) : Vector<float>.Zero)
                    + (hasNext ? Vector.Max(-Vector.LoadUnsafe(ref fluxSRef, own + (nuint)laterals), Vector<float>.Zero) : Vector<float>.Zero);
                Vector<float> inLateral = Vector.Max(Vector.LoadUnsafe(ref fluxLRef, own - 1), Vector<float>.Zero) + Vector.Max(-Vector.LoadUnsafe(ref fluxLRef, own + 1), Vector<float>.Zero);
                ((Vector.LoadUnsafe(ref depthRef, at) - loss) + (inStation + inLateral)).StoreUnsafe(ref depthRef, at);
            }
            // Edge cells and the scalar tail: same operations as the lanes.
            for (int l = 0; l < laterals; l++)
            {
                if (l >= 1 && l < vectorEnd) { l = vectorEnd - 1; continue; }
                float own = MathF.Abs(fluxS[flux + l]) + MathF.Abs(fluxL[flux + l]);
                float inStation = (hasPrevious ? MathF.Max(fluxS[previous + l], 0f) : 0f) + (hasNext ? MathF.Max(-fluxS[next + l], 0f) : 0f);
                float inLateral = (l > 0 ? MathF.Max(fluxL[flux + l - 1], 0f) : 0f) + (l < laterals - 1 ? MathF.Max(-fluxL[flux + l + 1], 0f) : 0f);
                depth[cell + l] = (depth[cell + l] - own) + (inStation + inLateral);
            }
            // Water leaving by the edges of the band is counted; the first and last rows of the chunk hand theirs to the row beyond.
            if (fluxL[flux] < 0f) edge -= fluxL[flux];
            if (fluxL[flux + laterals - 1] > 0f) edge += fluxL[flux + laterals - 1];
            if (!hasPrevious) edge += Spill(first - 1, flux, -1);
            if (!hasNext) edge += Spill(last, flux, 1);
        }
        _edge += edge * _cellAreaSquareMeters;
    }

    /// <summary>Moves the flux of a boundary row of the chunk into the row beyond it; returns what leaves the grid.</summary>
    private double Spill(int target, int flux, int direction)
    {
        if (target < 0 || target >= _stations) target = _loop ? (target + _stations) % _stations : -1;
        double lost = 0;
        for (int l = 0; l < _laterals; l++)
        {
            float move = _fluxStation[flux + l] * direction;
            if (move <= 0f) continue;
            if (target < 0) lost += move; else _depth[target * _laterals + l] += move;
        }
        return lost;
    }

    /// <summary>Bilinear depth (m), including the puddles; beyond the band: <see cref="OffRoadDepthMeters"/>.</summary>
    public float DepthMeters(float station, float offset)
    {
        if (!_loop && (station < 0f || station > _layout.LengthMeters)) return OffRoadDepthMeters;
        if (!_layout.TryLocate(station, offset, out int s, out int l, out float sf, out float lf)) return OffRoadDepthMeters;
        int next = s + 1 < _stations ? s + 1 : _loop ? 0 : s, right = Math.Min(l + 1, _laterals - 1);
        float a = float.Lerp(_depth[s * _laterals + l], _depth[s * _laterals + right], lf);
        float b = float.Lerp(_depth[next * _laterals + l], _depth[next * _laterals + right], lf);
        return float.Lerp(a, b, sf);
    }

    /// <summary>
    /// Only write path of the wheels. Clears the cells under the tyre width, carries <see cref="TrackWaterSettings.WheelLateralShare"/>
    /// of the removed depth onto the cells beside it and returns the mass thrown off (kg/s).
    /// </summary>
    public float ApplyWheelPass(float station, float offset, float widthMeters, float speedMps, float dt)
    {
        if (_journalOnThisThread is { DefersPasses: true } deferred)
        {
            deferred.AddPass(station, offset, widthMeters, speedMps, dt);
            return 0f;
        }
        return WheelPass(station, offset, widthMeters, speedMps, dt, _journalOnThisThread, null);
    }

    private float WheelPass(float station, float offset, float widthMeters, float speedMps, float dt, WheelVolumeJournal? volumes, TouchedCells? touched)
    {
        float half = _layout.HalfWidthMeters;
        if (!(dt > 0f) || !(speedMps > 0f) || !float.IsFinite(station) || !float.IsFinite(offset) || !float.IsFinite(widthMeters) || MathF.Abs(offset) > half) return 0f;
        if (!_loop && (station < 0f || station > _layout.LengthMeters)) return 0f;
        int s = (int)MathF.Round(station / _stationStep) % _stations;
        if (s < 0) s += _stations;
        float fraction = Math.Clamp(Settings.WheelClearFraction * MathF.Min(1f, speedMps / 30f) * (speedMps * dt / _stationStep), 0f, 1f);
        float position = (offset + half) / _lateralStep, reach = MathF.Max(0f, widthMeters) * .5f / _lateralStep;
        int low = (int)MathF.Ceiling(position - reach - 1e-4f), high = (int)MathF.Floor(position + reach + 1e-4f);
        if (high < low) low = high = (int)MathF.Round(position);
        low = Math.Max(low, 0); high = Math.Min(high, _laterals - 1);
        int row = s * _laterals;
        touched?.MarkRange(row + Math.Max(low - 1, 0), row + Math.Min(high + 1, _laterals - 1));
        float removed = 0f;
        for (int l = low; l <= high; l++)
        {
            float taken = _depth[row + l] * fraction;
            _depth[row + l] -= taken; removed += taken;
        }
        float shared = removed * Settings.WheelLateralShare, delivered = 0f;
        bool hasLeft = low > 0, hasRight = high < _laterals - 1;
        if (shared > 0f && (hasLeft || hasRight))
        {
            float each = hasLeft && hasRight ? shared * .5f : shared;
            if (hasLeft) { _depth[row + low - 1] += each; delivered += each; }
            if (hasRight) { _depth[row + high + 1] += each; delivered += each; }
        }
        double thrown = (removed - delivered) * (double)_cellAreaSquareMeters;
        if (volumes is not null) volumes.Add(thrown); else _wheel += thrown;
        return (float)(thrown * WaterDensity / dt);
    }

    public void PublishIfDue(double simulatedSeconds)
    {
        if (simulatedSeconds - _lastPublished < Settings.PublishIntervalSeconds) return;
        ReadOnlySpan<float> depth = _depth;
        _ring ??= [new(0, _layout, new byte[depth.Length], 0, 0, 0), new(0, _layout, new byte[depth.Length], 0, 0, 0), new(0, _layout, new byte[depth.Length], 0, 0, 0)];
        WaterSnapshot slot = _ring[_ringNext];
        _ringNext = (_ringNext + 1) % _ring.Length;
        byte[] bytes = slot.R8;
        const float scale = 255f * 255f / SnapshotFullDepthMeters;
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)MathF.Min(255f, MathF.Sqrt(MathF.Max(0f, depth[i]) * scale) + .5f);
        WeatherSample sample = _weather.Evaluate(simulatedSeconds);
        slot.Version = ++_version;
        slot.Intensity = sample.Intensity;
        slot.CloudCover01 = sample.CloudCover01;
        slot.OffRoadDepthMeters = OffRoadDepthMeters;
        Volatile.Write(ref _latest, slot);
        _lastPublished = simulatedSeconds;
    }

    public byte[] ContentHash()
    {
        byte[] bytes = new byte[_depth.Length * sizeof(float) + sizeof(float)];
        MemoryMarshal.AsBytes(_depth.AsSpan()).CopyTo(bytes);
        BitConverter.TryWriteBytes(bytes.AsSpan(_depth.Length * sizeof(float)), OffRoadDepthMeters);
        return SHA256.HashData(bytes);
    }
}
