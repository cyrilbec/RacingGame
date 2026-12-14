using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Systems;

/// <summary>Vehicle systems state: fuel burn, fuel-mass bookkeeping, engine temperatures, pit-limiter throttle cap and speed override.</summary>
internal sealed class VehicleSystemsModel
{
    // Burned mass is accumulated in double: one step burns far less than the float resolution at a full tank.
    private double _fuelInitialKg, _fuelBurnedKg;
    private float _fuelAppliedKg;
    private float? _pitLimitKphOverride;

    /// <summary>Fuel left in the tank, in kg.</summary>
    public float FuelKg => (float)Math.Max(0d, _fuelInitialKg - _fuelBurnedKg);
    /// <summary>Smallest share of the coolant that still counts for the thermal capacity of the water.</summary>
    private const float MinCoolantFraction = .05f;

    public float WaterC { get; private set; }
    public float OilC { get; private set; }
    /// <summary>Throttle cap of the pit limiter.</summary>
    public float PitCap { get; private set; } = 1f;

    /// <summary>Replaces the configured pit-lane speed limit, for a stage. Null restores the vehicle's value.</summary>
    public float? PitLimitKphOverride
    {
        get => _pitLimitKphOverride;
        set => _pitLimitKphOverride = value is { } kph && kph > 5f && float.IsFinite(kph) ? kph : null;
    }

    /// <summary>False once a simulated tank is empty: the engine cannot burn nor restart.</summary>
    public bool HasFuel(in VehicleSpecs specs) => specs.Fuel is null || FuelKg > 0f;

    public float PitLimitMps(in VehicleSpecs specs) => (_pitLimitKphOverride ?? specs.PitLimiter?.SpeedLimitKph ?? 60f) / 3.6f;

    public void Reset(in VehicleSpecs specs)
    {
        PitCap = 1f;
        _fuelInitialKg = specs.Fuel is not null ? Math.Clamp(specs.FuelLoadKg, 0f, 1000f) : 0d;
        _fuelBurnedKg = 0d;
        float ambient = specs.EngineThermal?.AmbientC ?? EnvironmentConfig.Default.AmbientTemperatureC;
        WaterC = specs.EngineThermal?.InitialWaterC ?? ambient;
        OilC = specs.EngineThermal?.InitialOilC ?? ambient;
    }

    /// <summary>Fuel level the mass properties currently match (read first by a load, which rebuilds them).</summary>
    public float AppliedFuelKg => _fuelAppliedKg;

    internal void Save(ref StateWriter w)
    {
        w.Write(_fuelInitialKg); w.Write(_fuelBurnedKg); w.Write(_fuelAppliedKg);
        w.WriteNullable(_pitLimitKphOverride);
        w.Write(WaterC); w.Write(OilC); w.Write(PitCap);
    }

    internal void Load(ref StateReader r)
    {
        _fuelInitialKg = r.ReadDouble(); _fuelBurnedKg = r.ReadDouble(); _fuelAppliedKg = r.ReadSingle();
        _pitLimitKphOverride = r.ReadNullable<float>();
        WaterC = r.ReadSingle(); OilC = r.ReadSingle(); PitCap = r.ReadSingle();
    }

    /// <summary>Records the fuel level the mass properties currently match.</summary>
    public void SetAppliedFuelKg(float kg) => _fuelAppliedKg = kg;

    /// <summary>True when the mass properties must follow the fuel level (outside an integration only).</summary>
    public bool FuelMassOutdated(float stepKg)
    {
        float level = FuelKg;
        return MathF.Abs(level - _fuelAppliedKg) >= stepKg || (level <= 0f && _fuelAppliedKg > 0f);
    }

    /// <summary>Throttle cap of the pit limiter. Falls fast, returns over the configured release time, so releasing it is smooth.</summary>
    public void UpdatePitLimiter(float dt, in VehicleSpecs specs, bool limiterRequested, float speedMps)
    {
        if (specs.PitLimiter is not { } limiter)
        {
            PitCap = 1f;
            return;
        }
        float target = 1f;
        if (limiterRequested)
            target = Math.Clamp((PitLimitMps(in specs) - speedMps) / limiter.FadeBandMps, 0f, 1f);
        float fall = dt / 0.08f, rise = dt / limiter.ReleaseSeconds;
        PitCap = target < PitCap ? MathF.Max(target, PitCap - fall) : MathF.Min(target, PitCap + rise);
    }

    /// <summary>Burns fuel and advances the engine temperatures by one integration substep.</summary>
    public void Step(float dt, in VehicleSpecs specs, bool engineRunning, float throttle, float engineRpm,
        float powerWatts, float fuelFlowScale, float airSpeedMps, float coolingEfficiency = 1f, float coolantFraction = 1f)
    {
        if (specs.Fuel is { } fuel && engineRunning && FuelKg > 0f)
        {
            bool overrun = fuel.OverrunCut && throttle < 0.02f && engineRpm > specs.EngineIdleRpm * 1.25f;
            float gramsPerSecond = overrun ? 0f : MathF.Max(fuel.IdleFlowGramsPerSecond,
                fuel.SpecificConsumptionGPerKwh * powerWatts / 3.6e6f);
            _fuelBurnedKg += gramsPerSecond * fuelFlowScale * (double)dt * 0.001d;
        }

        if (specs.EngineThermal is { } thermal)
        {
            float ambient = thermal.AmbientC ?? EnvironmentConfig.Default.AmbientTemperatureC;
            float airSpeed = airSpeedMps;
            float running = engineRunning ? 1f : 0f;
            float open = thermal.ClosedThermostatFlow + (1f - thermal.ClosedThermostatFlow) *
                Math.Clamp((WaterC - thermal.ThermostatC) / thermal.ThermostatRangeC, 0f, 1f);
            float waterHeat = running * (thermal.BaseHeatWatts + thermal.WaterHeatFraction * powerWatts);
            float waterCooling = open * (thermal.WaterCoolingBaseWPerC + thermal.WaterCoolingAirWPerCPerMps * airSpeed) *
                (WaterC - ambient) * coolingEfficiency * coolantFraction;
            float oilExchange = thermal.OilWaterCouplingWPerC * (WaterC - OilC);
            float oilHeat = running * thermal.OilHeatFraction * powerWatts + oilExchange;
            float oilCooling = (thermal.OilCoolingBaseWPerC + thermal.OilCoolingAirWPerCPerMps * airSpeed) * (OilC - ambient);
            WaterC += (waterHeat - waterCooling - oilExchange) / (thermal.WaterCapacityJPerC * MathF.Max(MinCoolantFraction, coolantFraction)) * dt;
            OilC += (oilHeat - oilCooling) / thermal.OilCapacityJPerC * dt;
        }
    }
}
