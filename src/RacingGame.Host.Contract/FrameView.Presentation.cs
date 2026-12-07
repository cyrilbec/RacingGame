using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Texte UTF-8 de 16 octets, terminé par 0 (valeurs courtes des écrans de bord).</summary>
[InlineArray(16)]
public struct Utf8Text16
{
    private byte _element0;

    /// <summary>Écrit <paramref name="text"/> tronqué à 15 octets sur une frontière de caractère, sans allocation.</summary>
    public static Utf8Text16 From(string? text)
    {
        Utf8Text16 result = default;
        Utf8Text.Write(text, result);
        return result;
    }

    /// <summary>Texte jusqu'au premier 0.</summary>
    public readonly string Text() => Utf8Text.Read(this);
}

/// <summary>Couleur sRGB 8 bits.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct HudColor
{
    public byte R, G, B, A;
}

/// <summary>Couleur linéaire et énergie d'un disque de frein.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct HudColorF
{
    public float R, G, B, Energy;
}

[InlineArray(4)]
public struct DiscGlow4
{
    private HudColorF _element0;
}

[InlineArray(4)]
public struct HudColor4
{
    private HudColor _element0;
}

/// <summary>Couleurs des bandes de bande de roulement : 4 roues x <see cref="HudView.BandsPerTire"/>.</summary>
[InlineArray(HudView.BandsPerTire * 4)]
public struct HudTireBands
{
    private HudColor _element0;
}

/// <summary>Paramètres du pas du film d'eau de la carrosserie (un par paramètre de shader écrit par le client).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WaterFilmView
{
    public float AccelXMps2, AccelYMps2, Dt, Wet, RainGain, FlowGain, MergeGain, ClearFilm;
}

/// <summary>État de surface du véhicule joueur (version 11).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct VehicleSurfaceView
{
    public float Spray, Front, Top, Wet, Dust, Scratch, Bugs, Rubber;
    public DiscGlow4 DiscGlow;
    public WaterFilmView WaterFilm;
}

/// <summary>Textes et couleurs du HUD (version 11).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct HudView
{
    public const int BandsPerTire = 3;

    public Utf8Text32 Speed, Rpm, Gear, Steering, RoadWheels, Fuel;
    /// <summary>Ligne du chrono (jusqu'à 42 octets) et ligne météo : 64 octets.</summary>
    public Utf8Text64 Stage, Weather;
    public HudColor FuelColor;
    /// <summary>−1 à 1.</summary>
    public float SteeringFraction;
    public byte WeatherVisible;
    public HudColor4 TireTiles;
    public HudTireBands TireBands;
    public Utf8Text64 ReplayStatus, ReplayWarning, ReplayHelp;
    public byte ReplayEnded;
}

/// <summary>
/// Donnée affichée par au moins un écran de bord ; indice dans <see cref="DashboardScreenView.Slots"/> (au plus 32). Texte, couleur et
/// <c>Value</c> (fraction de jauge ou valeur brute, voir <c>DashboardPublisher</c>) dépendent de la mise en page et de la page courantes.
/// </summary>
public enum DashSlot : byte
{
    Speed = 0, Gear, Rpm, FuelLiters, FuelUsed, LitersPerMinute, WaterTemperature, OilTemperature, BrakeBias, Abs, TractionControl,
    EngineMap, Limiter, LapTime, BestLap, Delta, Predicted, Pit,
    FuelPerLap, FuelMass, FuelRange, Throttle, Redline, TimerTime, TimerDelta, StageState, Checkpoints, EngineOff,
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DashSlotView
{
    public Utf8Text16 Text;
    public HudColor Color;
    public float Value;
    public byte Present;
}

[InlineArray(32)]
public struct DashSlots
{
    private DashSlotView _element0;
}

/// <summary>Valeurs d'une roue de l'écran de bord (températures, pressions, freins, usure), formatées pour la mise en page courante.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DashWheelView
{
    public Utf8Text16 Temp, Pressure, Brake;
    public HudColor TempColor, BrakeColor, WearColor;
    /// <summary>Barre d'usure restante (1 − usure), 0 à 1.</summary>
    public float WearBar01;
    public byte WearPresent, FlatSpot;
}

[InlineArray(4)]
public struct DashWheels
{
    private DashWheelView _element0;
}

/// <summary>Écran de bord actif et ses valeurs prêtes à afficher (version 11).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DashboardScreenView
{
    public byte Page, PageCount;
    public DashSlots Slots;
    public float DeltaSeconds;
    public byte DeltaPresent;
    public DashWheels Wheels;
    /// <summary>Voyants dans l'ordre de <c>VehicleVisualInfo.DashboardLightNodes</c> (version 15).</summary>
    public DashLeds Lights;
    /// <summary>Nombre de voyants écrits dans <see cref="Lights"/> ; 0 sans voyants.</summary>
    public byte LightCount;
}

/// <summary>Météo de présentation (version 11).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WeatherFxView
{
    public Vector2 CloudOffsetMeters;
    public float CloudCover01, HeatHaze01, RainAmount01, RainLifetimeSeconds, RainStreakMeters;
    /// <summary>Repère moteur, m/s.</summary>
    public Vector3 CameraAirVelocity;
    /// <summary>Abri de la caméra sous un passage, 0 dehors, 1 dessous (version 12).</summary>
    public float CameraSheltered01;
}

/// <summary>Nombres d'émissions de l'image par roue : Debris = grains, Sheets = nappes, Clods = mottes, Grass = brins d'herbe.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EmissionSpawnView
{
    public ushort Smoke, Steam, Dust, Debris, Grass, Sheets, Clods;
}

[InlineArray(4)]
public struct EmissionSpawns4
{
    private EmissionSpawnView _element0;
}

/// <summary>Style du sol sous une roue : GrainKg = masse par grain, SizeMeters = échelle des mottes (sans unité), GrassGrainKg = masse par brin d'herbe (0 hors herbe) </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SoilStyleView
{
    public float GrainKg, SizeMeters, GrassGrainKg;
}

[InlineArray(4)]
public struct SoilStyle4
{
    private SoilStyleView _element0;
}

/// <summary>Émissions, herbe écrasée et ornières (version 11).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EffectsView
{
    public EmissionSpawns4 Spawns;
    public SoilStyle4 Styles;
    public ushort SprayPuffSpawn;
    public uint GrassDamageRevision, SoilRutRevision;
    /// <summary>Origine commune (mètres, plan du sol) des fenêtres <c>HostBuffers.GrassDamage</c> et <c>SoilRuts</c>, 40,96 m de côté.</summary>
    public Vector2 GroundFieldOriginMeters;
    /// <summary>Particules de proue et de jet à émettre par roue (index voiture × 4 + roue).</summary>
    public SpraySpawns SprayBowSpawns, SprayJetSpawns;
}

[InlineArray(FrameView.MaxSprayCars * 4)]
public struct SpraySpawns
{
    private ushort _element0;
}
