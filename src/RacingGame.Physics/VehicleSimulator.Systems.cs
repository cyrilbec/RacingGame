using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;

namespace RacingGame.Physics;

/// <summary>Optional vehicle systems feeding the dashboard: upshift point, pit limiter, fuel, engine temperatures.</summary>
public sealed partial class VehicleSimulator
{
    /// <summary>A brief ABS, TC or limiter event stays visible this long so a frame between two steps cannot miss it.</summary>
    private const float DashboardEventLatchSeconds = 0.12f;
    private float[] _upshiftRpm = [];
    private int _dashboardGear = 1;
    private float _pitCap = 1f;
    private float? _pitLimitKphOverride;
    // Burned mass is accumulated in double: one step burns far less than the float resolution at a full tank.
    private double _fuelInitialKg, _fuelBurnedKg;
    /// <summary>False once a simulated tank is empty: the engine cannot burn nor restart.</summary>
    private bool HasFuel => _specs.Fuel is null || _fuelKg > 0f;
    private float _fuelKg => (float)Math.Max(0d, _fuelInitialKg - _fuelBurnedKg);
    private float _waterC, _oilC;
    private float _absLatch, _tcLatch, _limiterLatch;

    /// <summary>Replaces the configured pit-lane speed limit, for a stage. Null restores the vehicle's value.</summary>
    public float? PitLimitKphOverride
    {
        get => _pitLimitKphOverride;
        set => _pitLimitKphOverride = value is { } kph && kph > 5f && float.IsFinite(kph) ? kph : null;
    }

    private float PitLimitMps => (_pitLimitKphOverride ?? _specs.PitLimiter?.SpeedLimitKph ?? 60f) / 3.6f;
    private bool PitLimiterEngaged => _specs.PitLimiter is not null && _inputs.PitLimiter;

    private void ConfigureSystems()
    {
        _upshiftRpm = [];
        if (_specs.EngineTorqueCurveNm is { Length: > 0 } curve && _specs.ForwardGearRatios is { Length: > 0 } ratios)
        {
            UpshiftSpecs upshift = _specs.Upshift ?? new UpshiftSpecs();
            float cap = _engineLimiter.SoftRpm;
            _upshiftRpm = UpshiftRpmCalculator.Compute(curve, ratios, _specs.EngineIdleRpm, cap);
            for (int gear = 0; gear < _upshiftRpm.Length; gear++)
            {
                _upshiftRpm[gear] = MathF.Max(_specs.EngineIdleRpm, _upshiftRpm[gear] - upshift.MarginRpm);
                if (upshift.Overrides is { } overrides && overrides.TryGetValue((gear + 1).ToString(), out float rpm))
                    _upshiftRpm[gear] = rpm;
            }
        }
    }

    private void ResetSystems()
    {
        _pitCap = 1f;
        _dashboardGear = 1;
        _fuelInitialKg = _specs.Fuel is not null ? Math.Clamp(_specs.FuelLoadKg, 0f, 1000f) : 0d;
        _fuelBurnedKg = 0d;
        float ambient = _specs.EngineThermal?.AmbientC ?? EnvironmentConfig.Default.AmbientTemperatureC;
        _waterC = _specs.EngineThermal?.InitialWaterC ?? ambient;
        _oilC = _specs.EngineThermal?.InitialOilC ?? ambient;
        _absLatch = _tcLatch = _limiterLatch = 0f;
    }

    /// <summary>Throttle cap of the pit limiter. Falls fast, returns over the configured release time, so releasing it is smooth.</summary>
    private void UpdatePitLimiter(float dt)
    {
        if (_specs.PitLimiter is not { } limiter)
        {
            _pitCap = 1f;
            return;
        }
        float target = 1f;
        if (_inputs.PitLimiter)
            target = Math.Clamp((PitLimitMps - _velocity.Length()) / limiter.FadeBandMps, 0f, 1f);
        float fall = dt / 0.08f, rise = dt / limiter.ReleaseSeconds;
        _pitCap = target < _pitCap ? MathF.Max(target, _pitCap - fall) : MathF.Min(target, _pitCap + rise);
    }

    /// <summary>Runs once per integration substep, after the engine step.</summary>
    private void UpdateSystems(float dt)
    {
        if (_absLatch > 0f) _absLatch -= dt;
        if (_tcLatch > 0f) _tcLatch -= dt;
        if (_limiterLatch > 0f) _limiterLatch -= dt;
        if (_specs.Abs is not null && MathF.Min(MathF.Min(_absPressure[0], _absPressure[1]), MathF.Min(_absPressure[2], _absPressure[3])) < 0.97f)
            _absLatch = DashboardEventLatchSeconds;
        if (_specs.TractionControl is not null && _tractionTorqueFraction < 0.97f)
            _tcLatch = DashboardEventLatchSeconds;
        if (_engineTelemetry.LimiterState != EngineLimiterState.Ready && _engineRunning)
            _limiterLatch = DashboardEventLatchSeconds;
        if (_engagedGear >= 1) _dashboardGear = _engagedGear;

        float powerWatts = MathF.Max(0f, _engineTelemetry.AppliedCombustionTorqueNm) * (_engineRpm / RpmPerRadPerSecond);
        if (_specs.Fuel is { } fuel && _engineRunning && _fuelKg > 0f)
        {
            bool overrun = fuel.OverrunCut && _inputs.Throttle < 0.02f && _engineRpm > _specs.EngineIdleRpm * 1.25f;
            float gramsPerSecond = overrun ? 0f : MathF.Max(fuel.IdleFlowGramsPerSecond,
                fuel.SpecificConsumptionGPerKwh * powerWatts / 3.6e6f);
            _fuelBurnedKg += gramsPerSecond * (EngineMap?.FuelFlowScale ?? 1f) * (double)dt * 0.001d;
        }

        if (_specs.EngineThermal is { } thermal)
        {
            float ambient = thermal.AmbientC ?? EnvironmentConfig.Default.AmbientTemperatureC;
            float airSpeed = _velocity.Length();
            float running = _engineRunning ? 1f : 0f;
            float open = thermal.ClosedThermostatFlow + (1f - thermal.ClosedThermostatFlow) *
                Math.Clamp((_waterC - thermal.ThermostatC) / thermal.ThermostatRangeC, 0f, 1f);
            float waterHeat = running * (thermal.BaseHeatWatts + thermal.WaterHeatFraction * powerWatts);
            float waterCooling = open * (thermal.WaterCoolingBaseWPerC + thermal.WaterCoolingAirWPerCPerMps * airSpeed) *
                (_waterC - ambient);
            float oilExchange = thermal.OilWaterCouplingWPerC * (_waterC - _oilC);
            float oilHeat = running * thermal.OilHeatFraction * powerWatts + oilExchange;
            float oilCooling = (thermal.OilCoolingBaseWPerC + thermal.OilCoolingAirWPerCPerMps * airSpeed) * (_oilC - ambient);
            _waterC += (waterHeat - waterCooling - oilExchange) / thermal.WaterCapacityJPerC * dt;
            _oilC += (oilHeat - oilCooling) / thermal.OilCapacityJPerC * dt;
        }
    }

    private DashboardSignals BuildDashboardSignals()
    {
        DashboardSignals signals = default;
        float speed = _velocity.Length();
        signals.Set(DashboardSignal.EngineRunning, _engineRunning);
        signals.Set(DashboardSignal.Rpm, _engineRpm);
        signals.Set(DashboardSignal.Gear, _engagedGear);
        signals.Set(DashboardSignal.SpeedKph, speed * 3.6f);
        signals.Set(DashboardSignal.RevLimiter, _limiterLatch > 0f);
        if (_specs.Abs is not null) signals.Set(DashboardSignal.AbsActive, _absLatch > 0f);
        if (_specs.TractionControl is not null) signals.Set(DashboardSignal.TcActive, _tcLatch > 0f);
        if (_specs.PitLimiter is not null)
        {
            bool engaged = PitLimiterEngaged;
            signals.Set(DashboardSignal.PitLimiter, engaged);
            signals.Set(DashboardSignal.PitSpeeding, engaged && speed > PitLimitMps + 0.5f);
        }
        if (_upshiftRpm.Length > 0 && (_specs.Upshift?.Enabled ?? true))
            signals.Set(DashboardSignal.UpshiftRpm, _upshiftRpm[Math.Clamp(_dashboardGear, 1, _upshiftRpm.Length) - 1]);
        if (_specs.Fuel is { } fuel)
        {
            float capacity = _specs.FuelCapacityKg;
            signals.Set(DashboardSignal.FuelKg, _fuelKg);
            if (capacity > 0f) signals.Set(DashboardSignal.FuelFraction, Math.Clamp(_fuelKg / capacity, 0f, 1f));
            signals.Set(DashboardSignal.LowFuel, _fuelKg <= fuel.LowFuelThresholdKg);
        }
        if (_specs.EngineThermal is { } thermal)
        {
            signals.Set(DashboardSignal.WaterTempC, _waterC);
            signals.Set(DashboardSignal.OilTempC, _oilC);
            signals.Set(DashboardSignal.EngineAlarm, _waterC >= thermal.WaterAlarmC || _oilC >= thermal.OilAlarmC);
        }
        signals.Set(DashboardSignal.TireTempMaxC, MathF.Max(MathF.Max(_tireTempC[0], _tireTempC[1]), MathF.Max(_tireTempC[2], _tireTempC[3])));
        if (AbsLevel is { } absLevel) signals.Set(DashboardSignal.AbsLevel, absLevel);
        if (TcLevel is { } tcLevel) signals.Set(DashboardSignal.TcLevel, tcLevel);
        if (_specs.Cockpit?.BrakeBias is not null) signals.Set(DashboardSignal.BrakeBiasFrontPercent, FrontBrakeShare() * 100f);
        if (ThrottleLevel is { } throttleLevel) signals.Set(DashboardSignal.ThrottleShape, throttleLevel);
        if (EngineMapIndex is { } mapIndex) signals.Set(DashboardSignal.EngineMap, mapIndex + 1);
        signals.Set(DashboardSignal.TirePressureMaxBar, MathF.Max(MathF.Max(_tireSpatial.PressureBar(0), _tireSpatial.PressureBar(1)),
            MathF.Max(_tireSpatial.PressureBar(2), _tireSpatial.PressureBar(3))));
        signals.Set(DashboardSignal.BrakeTempMaxC, MathF.Max(MathF.Max(_brakeDiscTempC[0], _brakeDiscTempC[1]),
            MathF.Max(_brakeDiscTempC[2], _brakeDiscTempC[3])));
        return signals;
    }
}
