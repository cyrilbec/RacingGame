using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Filet de vitre (version 15), repère du modèle (+X droite, +Y haut, +Z arrière), non multiplié par l'intensité des mouvements de vue.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WindowNetView
{
    public Vector3 CenterOffsetMeters;
    public float RippleMeters;
}

/// <summary>Un voyant du tableau de bord : couleur, intensité (niveau allumé ou éteint déjà appliqué) et état.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DashLedView
{
    public float R, G, B, Intensity;
    public byte Lit;
}

/// <summary>Voyants publiés ; seuls les <see cref="DashboardScreenView.LightCount"/> premiers sont écrits.</summary>
[InlineArray(MaxLights)]
public struct DashLeds
{
    public const int MaxLights = 32;

    private DashLedView _element0;
}

/// <summary>Ancres de caméra dans le repère de la voiture (moteur) ; <see cref="Valid"/> vaut 0 avant la boîte de caisse.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct BodyAnchorsView
{
    public Vector3 Hood, Rear;
    public byte Valid;
}

[InlineArray(WakeView.MaxCars)]
public struct WakeCars
{
    private WakeCar _element0;
}

/// <summary>Voitures du sillage retenues pour l'image (repère du moteur, m/s) ; seules les <see cref="Count"/> premières sont écrites.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WakeView
{
    public const int MaxCars = 8;

    public int Count;
    public WakeCars Cars;
}

/// <summary>Pilote et filet stabilisés par <see cref="IGameSession.SettleSoftParts"/>.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SoftPartsView
{
    public DriverMotionView Driver;
    public WindowNetView WindowNet;
}

/// <summary>Répétition du tableau de bord ; <see cref="Active"/> à 0 la libère.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DashboardRehearsalCommand
{
    public byte Active;
    public DashboardView Signals;
    public StageView Stage;
    public int Page;
    public double TimeSeconds;
    /// <summary>Bit 0 température, 1 pression, 2 température des disques, 3 température optimale : vecteurs fournis.</summary>
    public byte TyrePresence;
    /// <summary>°C, bar, °C et °C, une composante par roue.</summary>
    public Vector4 TyreTemperatureC, TyrePressureBar, DiscTemperatureC, OptimalTemperatureC;
}

/// <summary>Répétition des essuie-glaces ; <see cref="Active"/> à 0 la libère.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WiperRehearsalCommand
{
    /// <summary>0/1 : active la répétition, repart du repos, joue la dynamique passive de la première lame.</summary>
    public byte Active, Restart, Passive;
    /// <summary>Commande des essuie-glaces, 0 à 3.</summary>
    public int Mode;
    public byte SweepFirst;
    /// <summary>Air relatif et force spécifique, ISO.</summary>
    public Vector3 Air, SpecificForce;
    public float StepSeconds;
    public int Steps;
    public float RainRateMmPerH;
}

/// <summary>Essuie-glaces après une répétition : vue publiée et lames rangées (0/1).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WiperRehearsalView
{
    public WipersView View;
    public byte Parked;
}

/// <summary>Géométrie d'un pneu mesurée par l'hôte (m) ; tout à 0 si <see cref="Measured"/> vaut 0.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct TireGeometryView
{
    public float OuterRadiusMeters, RimRadiusMeters, HalfWidthMeters;
    public byte Measured;
}

/// <summary>Un point d'herbe : décalage depuis le coin du pavé dans le plan du sol (m), lacet, échelle et tirage dans [0, 1[.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct GrassPointView
{
    public float OffsetXMeters, OffsetZMeters, YawRad, Scale, Draw;
}
