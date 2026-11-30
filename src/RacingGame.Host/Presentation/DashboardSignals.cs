using System.Runtime.CompilerServices;

namespace RacingGame.Host.Presentation;

/// <summary>Stable identifiers of the dashboard signals. A vehicle's <c>dashboardLights</c> section refers to them by string id.</summary>
public static class DashboardSignal
{
    // Booleans (0 or 1).
    public const string EngineRunning = "engineRunning";
    public const string RevLimiter = "revLimiter";
    public const string AbsActive = "absActive";
    public const string TcActive = "tcActive";
    public const string PitLimiter = "pitLimiter";
    public const string PitSpeeding = "pitSpeeding";
    public const string LowFuel = "lowFuel";
    public const string EngineAlarm = "engineAlarm";
    /// <summary>Rear rain light on.</summary>
    public const string RainLight = "rainLight";
    // Values.
    public const string Rpm = "rpm";
    public const string Gear = "gear";
    public const string SpeedKph = "speedKph";
    public const string UpshiftRpm = "upshiftRpm";
    public const string FuelFraction = "fuelFraction";
    public const string FuelKg = "fuelKg";
    public const string WaterTempC = "waterTempC";
    public const string OilTempC = "oilTempC";
    public const string TireTempMaxC = "tireTempMaxC";
    public const string TirePressureMaxBar = "tirePressureMaxBar";
    public const string BrakeTempMaxC = "brakeTempMaxC";
    // Provided by the stage, not by the solver.
    /// <summary>ABS level in use, 0 when switched off. Present only when the vehicle's ABS is adjustable.</summary>
    public const string AbsLevel = "absLevel";
    public const string TcLevel = "tcLevel";
    /// <summary>Front share of the brake torque in percent. Present only when the balance is adjustable.</summary>
    public const string BrakeBiasFrontPercent = "brakeBiasFrontPercent";
    /// <summary>Throttle shape level, 0 for a linear pedal. Present only when the vehicle offers the setting.</summary>
    public const string ThrottleShape = "throttleShape";
    /// <summary>Active engine map, numbered from 1.</summary>
    public const string EngineMap = "engineMap";
    public const string LapDeltaSeconds = "lapDeltaSeconds";
    /// <summary>0 waiting for the start, 1 timing, 2 stage finished.</summary>
    public const string StageState = "stageState";
    /// <summary>Engine damage in [0, 1] (plan 14). Present only when the damage model runs (<c>Damage</c> mode other than Off, section <c>physics.damage</c>).</summary>
    public const string EngineDamage01 = "engineDamage01";
    /// <summary>1 when a part is detached, a wheel broken, a tire leaking or <c>EngineDamage01 &gt; 0.2</c> (plan 14). Same availability as <see cref="EngineDamage01"/>.</summary>
    public const string DamageWarning = "damageWarning";

    private static readonly string[] Names =
    [
        EngineRunning, RevLimiter, AbsActive, TcActive, PitLimiter, PitSpeeding, LowFuel, EngineAlarm, RainLight,
        Rpm, Gear, SpeedKph, UpshiftRpm, FuelFraction, FuelKg, WaterTempC, OilTempC,
        TireTempMaxC, TirePressureMaxBar, BrakeTempMaxC, AbsLevel, TcLevel, BrakeBiasFrontPercent, ThrottleShape, EngineMap,
        LapDeltaSeconds, StageState, EngineDamage01, DamageWarning
    ];

    public const int Count = 29;
    public static IReadOnlyList<string> All => Names;

    public static bool TryGetIndex(string id, out int index)
    {
        index = Array.IndexOf(Names, id);
        return index >= 0;
    }

    public static string NameOf(int index) => Names[index];

    /// <summary>Index of a signal known at compile time. Throws for an unknown id.</summary>
    public static int IndexOf(string id) => TryGetIndex(id, out int index)
        ? index : throw new ArgumentException($"Unknown dashboard signal '{id}'.", nameof(id));
}

[InlineArray(DashboardSignal.Count)]
public struct DashboardSignalValues
{
    private float _element0;
}

/// <summary>One value per registered signal plus an availability mask. A signal that was never set is unavailable.</summary>
public struct DashboardSignals
{
    private DashboardSignalValues _values;
    private ulong _available;

    public readonly bool IsAvailable(int index) => (_available & (1UL << index)) != 0;
    public readonly bool IsAvailable(string id) => DashboardSignal.TryGetIndex(id, out int index) && IsAvailable(index);

    public readonly bool TryGet(int index, out float value)
    {
        value = (_available & (1UL << index)) != 0 ? _values[index] : 0f;
        return (_available & (1UL << index)) != 0;
    }

    public readonly bool TryGet(string id, out float value)
    {
        value = 0f;
        return DashboardSignal.TryGetIndex(id, out int index) && TryGet(index, out value);
    }

    public void Set(int index, float value)
    {
        if (!float.IsFinite(value))
        {
            _available &= ~(1UL << index);
            return;
        }
        _values[index] = value;
        _available |= 1UL << index;
    }

    public void Set(int index, bool value) => Set(index, value ? 1f : 0f);
    public void Set(string id, float value) => Set(DashboardSignal.IndexOf(id), value);
    public void Set(string id, bool value) => Set(DashboardSignal.IndexOf(id), value ? 1f : 0f);
    public void Clear(int index) => _available &= ~(1UL << index);

    public override readonly bool Equals(object? obj)
    {
        if (obj is not DashboardSignals other || other._available != _available) return false;
        for (int i = 0; i < DashboardSignal.Count; i++)
            if (IsAvailable(i) && _values[i] != other._values[i]) return false;
        return true;
    }

    public override readonly int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(_available);
        for (int i = 0; i < DashboardSignal.Count; i++)
            if (IsAvailable(i)) hash.Add(_values[i]);
        return hash.ToHashCode();
    }
}
