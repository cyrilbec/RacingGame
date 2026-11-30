using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

[InlineArray(29)]
public struct DashboardValues29
{
    private float _element0;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DashboardView
{
    /// <summary>Indexés par <see cref="DashboardSignalId"/>.</summary>
    public DashboardValues29 Values;
    /// <summary>Bit i = signal i disponible.</summary>
    public ulong AvailableMask;

    public readonly bool IsAvailable(DashboardSignalId id) => (AvailableMask & (1UL << (int)id)) != 0;

    /// <summary>Valeur du signal et sa disponibilité ; 0 quand le signal n'est pas disponible.</summary>
    public readonly bool TryGet(DashboardSignalId id, out float value)
    {
        ReadOnlySpan<float> values = Values;
        bool available = IsAvailable(id);
        value = available ? values[(int)id] : 0f;
        return available;
    }
}

/// <summary>Traduit les identifiants de chaîne du manifeste (<c>dashboardLights</c>) en <see cref="DashboardSignalId"/>.</summary>
public static class DashboardSignalIds
{
    public static bool TryGetIndex(string name, out int index) => RacingGame.Physics.Dashboard.DashboardSignal.TryGetIndex(name, out index);
}

/// <summary>Jumelle de DashboardSignal (Physics/Dashboard/DashboardSignals.cs), mêmes valeurs ; Count = 29.</summary>
public enum DashboardSignalId
{
    EngineRunning = 0, RevLimiter = 1, AbsActive = 2, TcActive = 3, PitLimiter = 4, PitSpeeding = 5, LowFuel = 6, EngineAlarm = 7,
    RainLight = 8, Rpm = 9, Gear = 10, SpeedKph = 11, UpshiftRpm = 12, FuelFraction = 13, FuelKg = 14, WaterTempC = 15, OilTempC = 16,
    TireTempMaxC = 17, TirePressureMaxBar = 18, BrakeTempMaxC = 19, AbsLevel = 20, TcLevel = 21, BrakeBiasFrontPercent = 22,
    ThrottleShape = 23, EngineMap = 24, LapDeltaSeconds = 25, StageState = 26, EngineDamage01 = 27, DamageWarning = 28
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct StageView
{
    public double ElapsedSeconds, DeltaSeconds, BestSeconds;
    public float Progress01;
    public int CheckpointsPassed, CheckpointCount;
    /// <summary>0 non démarrée, 1 en cours, 2 terminée.</summary>
    public int State;
    /// <summary>Bit 0 a un delta, bit 1 a un meilleur temps, bit 2 simulation active.</summary>
    public byte Flags;

    public readonly bool IsRunning => State == 1;
    public readonly bool IsFinished => State == 2;
    public readonly bool SimulationActive => (Flags & 4) != 0;
    /// <summary>Écart au meilleur tour ; null sans référence.</summary>
    public readonly double? Delta => (Flags & 1) != 0 ? DeltaSeconds : null;
    /// <summary>Meilleur temps ; null sans temps.</summary>
    public readonly double? Best => (Flags & 2) != 0 ? BestSeconds : null;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WipersView
{
    public int BladeCount;
    public Vector4 YawRad, DriveAnglesRad, LiftRad;
}
