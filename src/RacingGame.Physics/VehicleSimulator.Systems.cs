using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Components.Drivetrain;
using RacingGame.Physics.Components.Systems;

namespace RacingGame.Physics;

/// <summary>Optional vehicle systems feeding the dashboard: upshift point, pit limiter, fuel, engine temperatures.</summary>
public sealed partial class VehicleSimulator
{
    /// <summary>A brief ABS, TC or limiter event stays visible this long so a frame between two steps cannot miss it.</summary>
    private const float DashboardEventLatchSeconds = 0.12f;
    private float[] _upshiftRpm = [];
    private int _dashboardGear = 1;
    private readonly VehicleSystemsModel _systems = new();
    /// <summary>False once a simulated tank is empty: the engine cannot burn nor restart.</summary>
    private bool HasFuel => _systems.HasFuel(in _specs);
    private float _absLatch, _tcLatch, _limiterLatch;

    /// <summary>Replaces the configured pit-lane speed limit, for a stage. Null restores the vehicle's value.</summary>
    public float? PitLimitKphOverride
    {
        get => _systems.PitLimitKphOverride;
        set => _systems.PitLimitKphOverride = value;
    }

    private float PitLimitMps => _systems.PitLimitMps(in _specs);
    private bool PitLimiterEngaged => _specs.PitLimiter is not null && _inputs.PitLimiter;

    private void ConfigureSystems()
    {
        _upshiftRpm = [];
        if (_specs.EngineTorqueCurveNm is { Length: > 0 } curve && _specs.ForwardGearRatios is { Length: > 0 } ratios)
        {
            UpshiftSpecs upshift = _specs.Upshift ?? new UpshiftSpecs();
            float cap = _powertrain.Limiter.SoftRpm;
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
        _systems.Reset(in _specs);
        _fuelSlosh.Reset();
        _dashboardGear = 1;
        _absLatch = _tcLatch = _limiterLatch = 0f;
    }

    private void UpdatePitLimiter(float dt) =>
        _systems.UpdatePitLimiter(dt, in _specs, _inputs.PitLimiter, _velocity.Length());

    /// <summary>Runs once per integration substep, after the engine step.</summary>
    private void UpdateSystems(float dt)
    {
        if (_absLatch > 0f) _absLatch -= dt;
        if (_tcLatch > 0f) _tcLatch -= dt;
        if (_limiterLatch > 0f) _limiterLatch -= dt;
        if (_specs.Abs is not null && MathF.Min(MathF.Min(_aids.AbsPressure(0), _aids.AbsPressure(1)), MathF.Min(_aids.AbsPressure(2), _aids.AbsPressure(3))) < 0.97f)
            _absLatch = DashboardEventLatchSeconds;
        if (_specs.TractionControl is not null && _aids.TractionTorqueFraction < 0.97f)
            _tcLatch = DashboardEventLatchSeconds;
        if (_powertrain.Engine.LimiterState != EngineLimiterState.Ready && _powertrain.EngineRunning)
            _limiterLatch = DashboardEventLatchSeconds;
        if (_powertrain.Gearbox.EngagedGear >= 1) _dashboardGear = _powertrain.Gearbox.EngagedGear;

        float powerWatts = MathF.Max(0f, _powertrain.Engine.AppliedCombustionTorqueNm) * (_powertrain.EngineRpm / PowertrainModel.RpmPerRadPerSecond);
        _systems.Step(dt, in _specs, _powertrain.EngineRunning, _inputs.Throttle, _powertrain.EngineRpm, powerWatts,
            EngineMap?.FuelFlowScale ?? 1f, _velocity.Length(),
            _damageFull ? _damage!.State.CoolingEfficiency01 : 1f, _damageFull ? _damage!.State.CoolantFraction01 : 1f);
    }

    private DashboardSignals BuildDashboardSignals()
    {
        DashboardSignals signals = default;
        float speed = _velocity.Length();
        signals.Set(DashboardSignal.EngineRunning, _powertrain.EngineRunning);
        signals.Set(DashboardSignal.Rpm, _powertrain.EngineRpm);
        signals.Set(DashboardSignal.Gear, _powertrain.Gearbox.EngagedGear);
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
        signals.Set(DashboardSignal.RainLight, _inputs.RainLight);
        if (_upshiftRpm.Length > 0 && (_specs.Upshift?.Enabled ?? true))
            signals.Set(DashboardSignal.UpshiftRpm, _upshiftRpm[Math.Clamp(_dashboardGear, 1, _upshiftRpm.Length) - 1]);
        if (_specs.Fuel is { } fuel)
        {
            float capacity = _specs.FuelCapacityKg;
            signals.Set(DashboardSignal.FuelKg, _systems.FuelKg);
            if (capacity > 0f) signals.Set(DashboardSignal.FuelFraction, Math.Clamp(_systems.FuelKg / capacity, 0f, 1f));
            signals.Set(DashboardSignal.LowFuel, _systems.FuelKg <= fuel.LowFuelThresholdKg);
        }
        if (_specs.EngineThermal is { } thermal)
        {
            signals.Set(DashboardSignal.WaterTempC, _systems.WaterC);
            signals.Set(DashboardSignal.OilTempC, _systems.OilC);
            signals.Set(DashboardSignal.EngineAlarm, _systems.WaterC >= thermal.WaterAlarmC || _systems.OilC >= thermal.OilAlarmC);
        }
        // Published in VisualOnly too (the state is computed there), like the rest of the damage.
        if (_damage is not null)
        {
            DamageState d = _damage.State;
            signals.Set(DashboardSignal.EngineDamage01, d.EngineDamage01);
            signals.Set(DashboardSignal.DamageWarning, d.SplitterDetached || d.WingDetached || d.BrokenWheelMask != 0 ||
                d.TireLeakBarPerSecond.X > 0f || d.TireLeakBarPerSecond.Y > 0f || d.TireLeakBarPerSecond.Z > 0f || d.TireLeakBarPerSecond.W > 0f ||
                d.EngineDamage01 > 0.2f);
        }
        signals.Set(DashboardSignal.TireTempMaxC, MathF.Max(MathF.Max(_tireTempC[0], _tireTempC[1]), MathF.Max(_tireTempC[2], _tireTempC[3])));
        if (AbsLevel is { } absLevel) signals.Set(DashboardSignal.AbsLevel, absLevel);
        if (TcLevel is { } tcLevel) signals.Set(DashboardSignal.TcLevel, tcLevel);
        if (_specs.Cockpit?.BrakeBias is not null) signals.Set(DashboardSignal.BrakeBiasFrontPercent, FrontBrakeShare() * 100f);
        if (ThrottleLevel is { } throttleLevel) signals.Set(DashboardSignal.ThrottleShape, throttleLevel);
        if (EngineMapIndex is { } mapIndex) signals.Set(DashboardSignal.EngineMap, mapIndex + 1);
        signals.Set(DashboardSignal.TirePressureMaxBar, MathF.Max(MathF.Max(_tireSpatial.PressureBar(0), _tireSpatial.PressureBar(1)),
            MathF.Max(_tireSpatial.PressureBar(2), _tireSpatial.PressureBar(3))));
        signals.Set(DashboardSignal.BrakeTempMaxC, MathF.Max(MathF.Max(_brakes.DiscTempC[0], _brakes.DiscTempC[1]),
            MathF.Max(_brakes.DiscTempC[2], _brakes.DiscTempC[3])));
        return signals;
    }
}
