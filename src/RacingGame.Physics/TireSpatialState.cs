namespace RacingGame.Physics;

using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

/// <summary>Preallocated deterministic tread/carcass model: 3 lateral lanes × 8 circumferential sectors per wheel.</summary>
public sealed partial class TireSpatialState
{
    public const int Lanes = 3;
    public const int Sectors = 8;
    public const int CellsPerWheel = Lanes * Sectors;
    private readonly float[] _treadC = new float[4 * CellsPerWheel];
    private readonly float[] _carcassC = new float[4];
    // Inner gas temperature of each tyre (three-node thermal model); follows the carcass until the model fills it.
    private readonly float[] _gasC = new float[4];
    private readonly float[] _wear = new float[4 * CellsPerWheel];
    private readonly float[] _pressureBar = new float[4];
    private readonly float[] _rotationPhase = new float[4];
    // Air mass left in each tyre (1 = sealed) and its leak rate. Pressure follows the carcass temperature (ideal gas)
    // on the gauge excess over the atmosphere, scaled by the air mass; an intact tyre never leaves the original formula.
    public const float AtmosphericPressureBar = 1.01325f;
    private readonly float[] _airMass = new float[4];
    private readonly float[] _leakBarPerSecond = new float[4];

    public TireSpatialState() => Reset(20f, 2.1f);

    public void Reset(float ambientC, float pressureBar)
    {
        Array.Fill(_treadC, ambientC);
        Array.Fill(_carcassC, ambientC);
        Array.Fill(_gasC, ambientC);
        Array.Clear(_wear);
        Array.Fill(_pressureBar, pressureBar);
        Array.Clear(_rotationPhase);
        Array.Fill(_airMass, 1f);
        Array.Clear(_leakBarPerSecond);
    }

    internal void Save(ref StateWriter w)
    {
        w.WriteArray(_treadC); w.WriteArray(_carcassC); w.WriteArray(_wear); w.WriteArray(_pressureBar);
        w.WriteArray(_rotationPhase); w.WriteArray(_airMass); w.WriteArray(_leakBarPerSecond); w.WriteArray(_gasC);
    }

    internal void Load(ref StateReader r)
    {
        r.ReadArray(_treadC); r.ReadArray(_carcassC); r.ReadArray(_wear); r.ReadArray(_pressureBar);
        r.ReadArray(_rotationPhase); r.ReadArray(_airMass); r.ReadArray(_leakBarPerSecond); r.ReadArray(_gasC);
    }

    /// <summary>Leak rate of a tyre, in bar per second at constant temperature (0 = sealed).</summary>
    public void SetLeak(int wheel, float barPerSecond) => _leakBarPerSecond[wheel] = MathF.Max(0f, barPerSecond);

    /// <summary>Start of a run. A tyre with a thermal block starts at its blanket temperature (°C, 0 = no blanket: the air
    /// temperature), surface, carcass and inner gas alike; its pressure follows from the gas. Without a block the tyre starts at
    /// <paramref name="airC"/> at its nominal pressure, whatever the blankets.</summary>
    public void Reset(float airC, TireModelSettings front, TireModelSettings rear, float blanketFrontC = 0f, float blanketRearC = 0f)
    {
        Reset(airC, front.NominalPressureBar);
        _pressureBar[2] = _pressureBar[3] = rear.NominalPressureBar;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            TireModelSettings settings = wheel < 2 ? front : rear;
            if (settings.Thermal is not { } thermal) continue;
            float blanket = wheel < 2 ? blanketFrontC : blanketRearC;
            float start = blanket > 0f ? blanket : airC;
            SetTemperatures(wheel, start, start, start);
            _pressureBar[wheel] = Math.Clamp(GasPressureBar(thermal.ColdPressureBar, start), 0f, 5f);
        }
    }

    internal static float GasPressureBar(float coldPressureBar, float gasC) =>
        (coldPressureBar + AtmosphericPressureBar) * (273.15f + gasC) / (273.15f + 20f) - AtmosphericPressureBar;

    /// <summary>Gauge pressure after the leak of one step. The gas pressure is absolute: the remaining air mass fraction multiplies
    /// <c>p_rel + atmosphere</c>, so at constant temperature the gauge pressure falls by <paramref name="leakBarPerSecond"/> bar per
    /// second down to 0 (a flat tyre). The mass fraction falls by <c>leak · dt / p_abs</c>.</summary>
    internal static float LeakedPressureBar(float gaugeBar, ref float airMass, float leakBarPerSecond, float dt)
    {
        float absolute = gaugeBar + AtmosphericPressureBar;
        airMass = MathF.Max(0f, airMass - leakBarPerSecond * dt / absolute);
        return MathF.Max(0f, absolute * airMass - AtmosphericPressureBar);
    }

    /// <summary>Sets every tread cell, the carcass and the inner gas of one wheel (checks and tools).</summary>
    internal void SetTemperatures(int wheel, float surfaceC, float bulkC, float gasC)
    {
        Array.Fill(_treadC, surfaceC, wheel * CellsPerWheel, CellsPerWheel);
        _carcassC[wheel] = bulkC;
        _gasC[wheel] = gasC;
    }

    public float MeanTemperature(int wheel)
    {
        int start = wheel * CellsPerWheel;
        float total = 0f;
        for (int i = 0; i < CellsPerWheel; i++) total += _treadC[start + i];
        return total / CellsPerWheel;
    }

    public float MeanWear(int wheel)
    {
        int start = wheel * CellsPerWheel;
        float total = 0f;
        for (int i = 0; i < CellsPerWheel; i++) total += _wear[start + i];
        return total / CellsPerWheel;
    }

    public float Temperature(int wheel, int lane, int sector) => _treadC[Index(wheel, lane, sector)];
    public float Wear(int wheel, int lane, int sector) => _wear[Index(wheel, lane, sector)];
    public float CarcassTemperature(int wheel) => _carcassC[wheel];
    public float GasTemperature(int wheel) => _gasC[wheel];
    public float PressureBar(int wheel) => _pressureBar[wheel];

    /// <summary>Maximum tread temperature for one lateral band, independent of circumferential rotation.</summary>
    public static float MaximumBandTemperatureC(TireSpatialCells cells, int wheel, int lane)
    {
        if ((uint)wheel >= 4 || (uint)lane >= Lanes) throw new ArgumentOutOfRangeException();
        int start = wheel * CellsPerWheel + lane * Sectors;
        float maximum = float.NegativeInfinity;
        for (int sector = 0; sector < Sectors; sector++)
        {
            float temperature = cells[start + sector].X;
            if (!float.IsFinite(temperature)) return float.NaN;
            maximum = MathF.Max(maximum, temperature);
        }
        return maximum;
    }

    public TireSpatialCells GetSnapshot()
    {
        TireSpatialCells cells = default;
        for (int i = 0; i < _treadC.Length; i++) cells[i] = new(_treadC[i], _wear[i]);
        return cells;
    }

    public void Step(int wheel, float dt, float ambientC, float speedMps, float rotationRadPerSec,
        float longitudinalSlip, float lateralSlip, float dissipatedWorkWatts, float loadN, float surfaceGrip,
        float waterDepthMeters, TireModelSettings settings, float inwardCamberRad = 0f, float hysteresisPowerW = 0f)
    {
        // hysteresisPowerW feeds the carcass node of the three-node model; without a thermal block the old model runs untouched.
        if (settings.Thermal is { } thermal)
        {
            StepThreeNodes(wheel, dt, ambientC, speedMps, rotationRadPerSec, longitudinalSlip, lateralSlip, dissipatedWorkWatts,
                loadN, surfaceGrip, waterDepthMeters, settings, in thermal, inwardCamberRad, hysteresisPowerW);
            return;
        }
        int start = wheel * CellsPerWheel;
        // Treat the supplied value as dissipated power; distribute its energy across
        // the cells touching the road, using each cell's share of total tire capacity.
        float tireEnergyJ = Math.Clamp(dissipatedWorkWatts, 0f, 200_000f) * dt * .85f;
        const float shoulderFactor = 1.15f;
        const float centerFactor = .72f;
        const float sectorWeightSum = 1.3f;
        float contactWeightSum = (shoulderFactor * 2f + centerFactor) * sectorWeightSum;
        float cellHeatCapacity = MathF.Max(1000f, settings.HeatCapacityJPerC) / CellsPerWheel;
        // Camber moves load from the outer to the inner band (lane 0 = vehicle left, lane 2 = right; wheels are left, right, left, right).
        float laneShift = settings.CamberLoadShiftPerRad != 0f ? settings.CamberLaneShift(inwardCamberRad) : 0f;
        int innerLane = (wheel & 1) == 0 ? Lanes - 1 : 0;
        _rotationPhase[wheel] += Math.Clamp(rotationRadPerSec * dt * Sectors / (2f * MathF.PI), -Sectors, Sectors);
        int advance = Math.Clamp((int)_rotationPhase[wheel], -Sectors, Sectors);
        _rotationPhase[wheel] -= advance;
        // Rotate contact heating across sectors; the arrays are allocated once with the simulator.
        for (int lane = 0; lane < Lanes; lane++)
        for (int sector = 0; sector < Sectors; sector++)
        {
            int source = (sector + advance + Sectors) % Sectors;
            int i = start + lane * Sectors + sector;
            int src = start + lane * Sectors + source;
            float temp = _treadC[src];
            float neighbourSum = _treadC[start + lane * Sectors + (source + Sectors - 1) % Sectors] +
                _treadC[start + lane * Sectors + (source + 1) % Sectors];
            int neighbourCount = 2;
            if (lane > 0) { neighbourSum += _treadC[start + (lane - 1) * Sectors + source]; neighbourCount++; }
            if (lane < Lanes - 1) { neighbourSum += _treadC[start + (lane + 1) * Sectors + source]; neighbourCount++; }
            float neighbour = neighbourSum / neighbourCount;
            float laneFactor = lane == 1 ? centerFactor : shoulderFactor;
            if (laneShift != 0f && lane != 1) laneFactor *= lane == innerLane ? 1f + laneShift : 1f - laneShift;
            float contactWeight = sector == 0 ? 1f : sector is 1 or Sectors - 1 ? .15f : 0f;
            float heat = contactWeight > 0f
                ? tireEnergyJ * laneFactor * contactWeight / contactWeightSum / cellHeatCapacity
                : 0f;
            float roadCooling = (temp - ambientC) * (.008f + MathF.Min(speedMps, 70f) * .00025f);
            float waterCooling = Math.Clamp(waterDepthMeters / .02f, 0f, 1f) *
                (.04f + MathF.Min(speedMps, 70f) * .001f) * (temp - ambientC);
            float diffusion = (neighbour - temp) * .015f;
            _treadC[i] = Math.Clamp(temp + heat - (roadCooling + waterCooling - diffusion) * dt, ambientC, 220f);
            float wearRate = (MathF.Abs(longitudinalSlip) + MathF.Abs(lateralSlip) * .7f) * contactWeight *
                MathF.Max(0f, loadN / 4000f) * Math.Clamp(surfaceGrip, .2f, 1.5f) *
                (1f + MathF.Max(0f, temp - settings.OptimalMinC) * .008f) *
                (lane == 1 ? .8f : 1.2f * (laneShift != 0f && lane != 1 ? (lane == innerLane ? 1f + laneShift : 1f - laneShift) : 1f)) * settings.WearRate;
            _wear[i] = Math.Clamp(_wear[src] + wearRate * dt, 0f, 1f);
        }
        float mean = MeanTemperature(wheel);
        _carcassC[wheel] = Math.Clamp(_carcassC[wheel] + (mean - _carcassC[wheel]) * Math.Clamp(dt / settings.CarcassTimeSeconds, 0f, 1f), ambientC - 10f, 180f);
        float pressure = GasPressureBar(settings.NominalPressureBar, _carcassC[wheel]);
        if (_leakBarPerSecond[wheel] > 0f || _airMass[wheel] < 1f)
            pressure = LeakedPressureBar(pressure, ref _airMass[wheel], _leakBarPerSecond[wheel], dt);
        _pressureBar[wheel] = Math.Clamp(pressure, 0f, 5f);
    }

    private void StepThreeNodes(int wheel, float dt, float airC, float speedMps, float rotationRadPerSec,
        float longitudinalSlip, float lateralSlip, float dissipatedWorkWatts, float loadN, float surfaceGrip,
        float waterDepthMeters, TireModelSettings settings, in TireThermalSettings thermal, float inwardCamberRad,
        float hysteresisPowerW)
    {
        int start = wheel * CellsPerWheel;
        float slipPowerW = Math.Clamp(dissipatedWorkWatts, 0f, 200_000f) * .85f;
        const float shoulderFactor = 1.15f;
        const float centerFactor = .72f;
        const float sectorWeightSum = 1.3f;
        float contactWeightSum = (shoulderFactor * 2f + centerFactor) * sectorWeightSum;
        float surfaceCapacity = thermal.SurfaceHeatCapacityJPerC;
        float cellCapacity = surfaceCapacity / CellsPerWheel;
        float bulkCapacity = settings.HeatCapacityJPerC - surfaceCapacity;
        float speed = MathF.Min(speedMps, 70f);
        float surfaceAir = (thermal.SurfaceAirWPerC + thermal.SurfaceAirWPerCPerMps * speed) / CellsPerWheel;
        float bulkAir = thermal.BulkAirWPerC + thermal.BulkAirWPerCPerMps * speed;
        float surfaceBulk = thermal.SurfaceToBulkWPerC / CellsPerWheel;
        float laneShift = settings.CamberLoadShiftPerRad != 0f ? settings.CamberLaneShift(inwardCamberRad) : 0f;
        int innerLane = (wheel & 1) == 0 ? Lanes - 1 : 0;
        float bulkC = _carcassC[wheel], gasC = _gasC[wheel];
        // Pre-step surface temperatures (three-node model): scratch on the stack, not solver state.
        Span<float> previousTreadC = stackalloc float[CellsPerWheel];
        float surfaceSum = 0f;
        for (int i = 0; i < CellsPerWheel; i++)
        {
            float t = _treadC[start + i];
            previousTreadC[i] = t;
            surfaceSum += t;
        }
        _rotationPhase[wheel] += Math.Clamp(rotationRadPerSec * dt * Sectors / (2f * MathF.PI), -Sectors, Sectors);
        int advance = Math.Clamp((int)_rotationPhase[wheel], -Sectors, Sectors);
        _rotationPhase[wheel] -= advance;
        float waterCoolingRate = Math.Clamp(waterDepthMeters / .02f, 0f, 1f) * (.04f + speed * .001f);
        for (int lane = 0; lane < Lanes; lane++)
        for (int sector = 0; sector < Sectors; sector++)
        {
            int source = (sector + advance + Sectors) % Sectors;
            int i = lane * Sectors + sector;
            int src = lane * Sectors + source;
            float temp = previousTreadC[src];
            float neighbourSum = previousTreadC[lane * Sectors + (source + Sectors - 1) % Sectors] +
                previousTreadC[lane * Sectors + (source + 1) % Sectors];
            int neighbourCount = 2;
            if (lane > 0) { neighbourSum += previousTreadC[(lane - 1) * Sectors + source]; neighbourCount++; }
            if (lane < Lanes - 1) { neighbourSum += previousTreadC[(lane + 1) * Sectors + source]; neighbourCount++; }
            float neighbour = neighbourSum / neighbourCount;
            float laneFactor = lane == 1 ? centerFactor : shoulderFactor;
            if (laneShift != 0f && lane != 1) laneFactor *= lane == innerLane ? 1f + laneShift : 1f - laneShift;
            float contactWeight = sector == 0 ? 1f : sector is 1 or Sectors - 1 ? .15f : 0f;
            float share = laneFactor * contactWeight / contactWeightSum;
            float power = slipPowerW * share - surfaceAir * (temp - airC) - thermal.RoadWPerC * share * (temp - airC) -
                surfaceBulk * (temp - bulkC);
            float diffusion = (neighbour - temp) * .015f;
            float waterCooling = waterCoolingRate * (temp - airC);
            _treadC[start + i] = Math.Clamp(temp + dt * (power / cellCapacity + diffusion - waterCooling), airC, 220f);
            float wearRate = (MathF.Abs(longitudinalSlip) + MathF.Abs(lateralSlip) * .7f) * contactWeight *
                MathF.Max(0f, loadN / 4000f) * Math.Clamp(surfaceGrip, .2f, 1.5f) *
                (1f + MathF.Max(0f, temp - settings.OptimalMinC) * .008f) *
                (lane == 1 ? .8f : 1.2f * (laneShift != 0f && lane != 1 ? (lane == innerLane ? 1f + laneShift : 1f - laneShift) : 1f)) * settings.WearRate;
            _wear[start + i] = Math.Clamp(_wear[start + src] + wearRate * dt, 0f, 1f);
        }
        float surfaceToBulkW = surfaceBulk * (surfaceSum - CellsPerWheel * bulkC);
        float bulkToGasW = thermal.BulkToGasWPerC * (bulkC - gasC);
        _carcassC[wheel] = Math.Clamp(bulkC + dt / bulkCapacity *
            (hysteresisPowerW + surfaceToBulkW - bulkAir * (bulkC - airC) - bulkToGasW), airC - 10f, 180f);
        _gasC[wheel] = Math.Clamp(gasC + dt / thermal.GasHeatCapacityJPerC *
            (bulkToGasW - thermal.GasToAirWPerC * (gasC - airC)), airC - 10f, 180f);
        float pressure = GasPressureBar(thermal.ColdPressureBar, _gasC[wheel]);
        if (_leakBarPerSecond[wheel] > 0f || _airMass[wheel] < 1f)
            pressure = LeakedPressureBar(pressure, ref _airMass[wheel], _leakBarPerSecond[wheel], dt);
        _pressureBar[wheel] = Math.Clamp(pressure, 0f, 5f);
    }

    private static int Index(int wheel, int lane, int sector)
    {
        if ((uint)wheel >= 4 || (uint)lane >= Lanes || (uint)sector >= Sectors) throw new ArgumentOutOfRangeException();
        return wheel * CellsPerWheel + lane * Sectors + sector;
    }
}
