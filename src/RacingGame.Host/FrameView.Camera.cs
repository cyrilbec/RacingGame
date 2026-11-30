using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct CameraView
{
    /// <summary>CameraPose.PositionIso et RotationIso convertis.</summary>
    public EngineTransform Pose;
    public float FovDegrees;
    /// <summary>0 poursuite, 1 capot, 2 habitacle.</summary>
    public int ViewIndex;
    public float SeatForwardMeters, SeatUpMeters;
    public byte FreeActive, FreeFlying, LookingBack;
    public float FreeDistanceMeters, FreeElevationDegrees;
    public Vector3 FreePivot;
}

/// <summary>Texte UTF-8 de 32 octets, terminé par 0.</summary>
[InlineArray(32)]
public struct Utf8Text32
{
    private byte _element0;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WeatherLookView
{
    public float SunEnergy;
    public Vector4 AmbientColor;
    public float AmbientEnergy, BackgroundEnergy;
    public Vector4 FogColor;
    public float FogSkyAffect, FogDensity;
    public byte AdjustmentEnabled;
    public float AdjustmentSaturation, OffRoadWetness;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WeatherView
{
    public float Rain01;
    public float RainRateMmPerHour;
    public float HudIntensityPercent;
    public WeatherLookView Look;
    public int HudTrend, HudWaterLevel;
    /// <summary>Vide = pneus par défaut.</summary>
    public Utf8Text32 TireCompound;
    public byte HudVisible;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ReplayView
{
    public byte Active, UserPaused, Ended, AwaitingStart;
    public double TimeScale;
    public long LatestTick;
    public double SimulationSeconds;
    public float StageProgress;
}

/// <summary>Commandes appliquées.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct InputsView
{
    public float SteeringWheelRadians, Steering01, Throttle01, Brake01, Clutch01, Handbrake01;
    public byte InputHudVisible, SuspensionHubVisible;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct GroundView
{
    public uint SkidPointCount, RubberRevision, WaterRevision;
}
