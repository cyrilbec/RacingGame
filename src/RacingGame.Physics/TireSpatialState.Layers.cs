namespace RacingGame.Physics;

using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Tires;

public sealed partial class TireSpatialState
{
    /// <summary>Pose la masse de gomme et la jante d'une roue à la température de sa carcasse (début de course).</summary>
    internal void ResetMass(int wheel, Span<float> mass, Span<float> rim)
    {
        mass.Slice(wheel * Lanes, Lanes).Fill(_carcassC[wheel]);
        rim[wheel] = _carcassC[wheel];
    }

    /// <summary>
    /// Étape 11 du mode nouveau (contrats C2 et C5) : intègre d'un seul pas implicite le temps accumulé (<see cref="TireAccumulator.Time"/>) de
    /// la surface, de la masse, de la carcasse, du gaz et de la jante d'une roue, puis l'usure et la pression. L'air et la route viennent de la météo
    /// de la session. Les puissances sont les énergies accumulées divisées par le temps : rien n'est perdu entre deux intégrations.
    /// </summary>
    internal void IntegrateLayers(int wheel, float airC, float roadC, in TireModelSettings settings, in TireThermalSettings thermal,
        Span<float> mass, Span<float> rim, ReadOnlySpan<float> accumulated)
    {
        double dt = accumulated[TireAccumulator.Time];
        if (!(dt > 0d)) return;
        int start = wheel * CellsPerWheel;
        double slipPower = Math.Clamp(accumulated[TireAccumulator.SlipJoules] / dt, 0d, 200_000d) * .85;
        double hysteresisPower = accumulated[TireAccumulator.HysteresisJoules] / dt;
        float speed = MathF.Min((float)(accumulated[TireAccumulator.SpeedTime] / dt), 70f);
        float water = (float)(accumulated[TireAccumulator.WaterTime] / dt);
        float camber = (float)(accumulated[TireAccumulator.CamberTime] / dt);
        double wearDrive = accumulated[TireAccumulator.WearDrive] / dt;
        const float shoulderFactor = 1.15f, centerFactor = .72f, sectorWeightSum = 1.3f;
        float contactWeightSum = (shoulderFactor * 2f + centerFactor) * sectorWeightSum;
        float laneShift = settings.CamberLoadShiftPerRad != 0f ? settings.CamberLaneShift(camber) : 0f;
        int innerLane = (wheel & 1) == 0 ? Lanes - 1 : 0;

        double surfaceCapacity = thermal.SurfaceHeatCapacityJPerC;
        double bulkCapacity = settings.HeatCapacityJPerC - surfaceCapacity;
        double surfaceToBulk = thermal.SurfaceToBulkWPerC;
        TireThermalLayers.Parameters layers = new(
            surfaceCapacity / CellsPerWheel, surfaceToBulk / CellsPerWheel,
            bulkCapacity * TireThermalLayers.MassShare / Lanes, surfaceToBulk * TireThermalLayers.BandToCarcassFactor / Lanes,
            bulkCapacity * (1d - TireThermalLayers.MassShare), thermal.BulkAirWPerC + thermal.BulkAirWPerCPerMps * speed,
            thermal.BulkToGasWPerC, thermal.GasHeatCapacityJPerC, 0d,
            thermal.RimHeatCapacityJPerC ?? TireThermalLayers.DefaultRimCapacity, thermal.CarcassToRimWPerC ?? TireThermalLayers.DefaultCarcassToRim,
            (thermal.RimAirWPerC ?? TireThermalLayers.DefaultRimAir) + (thermal.RimAirWPerCPerMps ?? TireThermalLayers.DefaultRimAirPerMps) * speed);

        _rotationPhase[wheel] += Math.Clamp(accumulated[TireAccumulator.RotationRadians] * Sectors / (2f * MathF.PI), -Sectors, Sectors);
        int advance = Math.Clamp((int)_rotationPhase[wheel], -Sectors, Sectors);
        _rotationPhase[wheel] -= advance;
        double waterRate = Math.Clamp(water / .02f, 0f, 1f) * (.04f + speed * .001f);
        double airPerCell = (thermal.SurfaceAirWPerC + thermal.SurfaceAirWPerCPerMps * speed) / CellsPerWheel + layers.CellCapacity * waterRate;

        Span<float> previous = stackalloc float[CellsPerWheel], cells = stackalloc float[CellsPerWheel];
        for (int i = 0; i < CellsPerWheel; i++) previous[i] = _treadC[start + i];
        Span<double> cellPower = stackalloc double[CellsPerWheel], toAir = stackalloc double[CellsPerWheel], toRoad = stackalloc double[CellsPerWheel];
        Span<double> bandPower = stackalloc double[Lanes];
        float laneWeightSum = shoulderFactor * 2f + centerFactor;
        for (int lane = 0; lane < Lanes; lane++)
        {
            bandPower[lane] = hysteresisPower * (lane == 1 ? centerFactor : shoulderFactor) / laneWeightSum;
            for (int sector = 0; sector < Sectors; sector++)
            {
                int source = (sector + advance + Sectors) % Sectors;
                int i = lane * Sectors + sector;
                float temp = previous[lane * Sectors + source];
                float neighbourSum = previous[lane * Sectors + (source + Sectors - 1) % Sectors] + previous[lane * Sectors + (source + 1) % Sectors];
                int neighbourCount = 2;
                if (lane > 0) { neighbourSum += previous[(lane - 1) * Sectors + source]; neighbourCount++; }
                if (lane < Lanes - 1) { neighbourSum += previous[(lane + 1) * Sectors + source]; neighbourCount++; }
                float laneFactor = lane == 1 ? centerFactor : shoulderFactor;
                if (laneShift != 0f && lane != 1) laneFactor *= lane == innerLane ? 1f + laneShift : 1f - laneShift;
                float contactWeight = sector == 0 ? 1f : sector is 1 or Sectors - 1 ? .15f : 0f;
                float share = laneFactor * contactWeight / contactWeightSum;
                cells[i] = temp;
                cellPower[i] = slipPower * share + layers.CellCapacity * (neighbourSum / neighbourCount - temp) * .015;
                toAir[i] = airPerCell;
                toRoad[i] = thermal.RoadWPerC * share;
                float wearRate = (float)wearDrive * contactWeight * (1f + MathF.Max(0f, temp - settings.OptimalMinC) * .008f) *
                    (lane == 1 ? .8f : 1.2f * (laneShift != 0f && lane != 1 ? (lane == innerLane ? 1f + laneShift : 1f - laneShift) : 1f)) * settings.WearRate;
                _wear[start + i] = Math.Clamp(_wear[start + lane * Sectors + source] + wearRate * (float)dt, 0f, 1f);
            }
        }
        Span<float> bands = mass.Slice(wheel * Lanes, Lanes);
        float carcass = _carcassC[wheel], gas = _gasC[wheel], rimC = rim[wheel];
        TireThermalLayers.Step(cells, bands, ref carcass, ref gas, ref rimC, in layers, cellPower, toAir, toRoad, bandPower, airC, roadC, dt);
        for (int i = 0; i < CellsPerWheel; i++) _treadC[start + i] = Math.Clamp(cells[i], -50f, 300f);
        _carcassC[wheel] = Math.Clamp(carcass, -50f, 250f);
        _gasC[wheel] = Math.Clamp(gas, -50f, 250f);
        rim[wheel] = Math.Clamp(rimC, -50f, 400f);
        float pressure = GasPressureBar(thermal.ColdPressureBar, _gasC[wheel]);
        if (_leakBarPerSecond[wheel] > 0f || _airMass[wheel] < 1f)
        {
            float excess = MathF.Max(.01f, pressure - AtmosphericPressureBar);
            _airMass[wheel] = MathF.Max(0f, _airMass[wheel] - _leakBarPerSecond[wheel] * (float)dt / excess);
            pressure = AtmosphericPressureBar + excess * _airMass[wheel];
        }
        _pressureBar[wheel] = Math.Clamp(pressure, .5f, 5f);
    }
}
