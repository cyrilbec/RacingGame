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
    /// <summary>Plan de rejeu : 0 aucun, 1 TV haut, 2 poursuite, 3 embarquée, 4 TV au sol, 5 hélicoptère, 6 roue (version 11).</summary>
    public byte ReplayShot;
}

/// <summary>Texte UTF-8 de 32 octets, terminé par 0.</summary>
[InlineArray(32)]
public struct Utf8Text32
{
    private byte _element0;
}

/// <summary>Lecture du texte d'un <see cref="Utf8Text32"/> (jusqu'au premier 0).</summary>
public static class Utf8Text32Extensions
{
    public static string Text(this in Utf8Text32 value)
    {
        ReadOnlySpan<byte> bytes = value;
        int end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }
}

/// <summary>Jumelle de <c>RainTrend</c> (comparée par scénario) : <see cref="WeatherView.HudTrend"/>.</summary>
public enum HostRainTrend { Rising = 0, Steady = 1, Falling = 2 }

/// <summary>Jumelle de <c>TrackWaterLevel</c> (comparée par scénario) : <see cref="WeatherView.HudWaterLevel"/>.</summary>
public enum HostWaterLevel { Dry = 0, Damp = 1, Wet = 2, Soaked = 3 }

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WeatherLookView
{
    /// <summary>Facteur de l'énergie du soleil : 1 - 0,8 g (g = nuages lissés, 0 à 1).</summary>
    public float SunFactor;
    /// <summary>Facteur de l'énergie ambiante : 1 - 0,12 g.</summary>
    public float AmbientEnergyFactor;
    /// <summary>Facteur de l'éclat du fond : 1 - 0,45 g.</summary>
    public float BackgroundFactor;
    /// <summary>Poids de <see cref="PresentationConstants.CloudAmbientColorR"/> (et G, B) dans la couleur ambiante : 0,55 g.</summary>
    public float AmbientColorWeight;
    /// <summary>Poids de la couleur du brouillard nuageux et part du ciel dans le brouillard : g.</summary>
    public float CloudWeight;
    /// <summary>Densité du brouillard, 1/m : 1,06 / visibilité.</summary>
    public float FogDensity;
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
    /// <summary>Couverture nuageuse de 0 à 1 (ciel, ombres de nuages, mirage) ; 0,2 sans chronologie météo.</summary>
    public float CloudCover01;
    /// <summary>Température de l'air en °C (mirage) ; 20 sans chronologie météo.</summary>
    public float AirTemperatureC;
    /// <summary>Vitesse du vent avec rafales, m/s, axes moteur ; nul sans vent (Calm, replay ancien).</summary>
    public Vector3 WindVelocity;
    /// <summary>Vitesse moyenne du vent, m/s.</summary>
    public float WindMeanMps;
    /// <summary>Intégrale de <see cref="WindVelocity"/> depuis le début de l'essai, mètres, axes moteur (défilement des rafales).</summary>
    public Vector3 WindScrollMeters;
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
    public byte InputHudVisible, SuspensionHubVisible, TyresHudVisible;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct GroundView
{
    public uint SkidPointCount, RubberRevision, WaterRevision;
}
