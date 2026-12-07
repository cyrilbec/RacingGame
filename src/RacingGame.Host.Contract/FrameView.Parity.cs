using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Mouvement du corps du pilote (version 12), repère moteur, intensité déjà multipliée par <c>ViewMotionPercent</c> / 100.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DriverMotionView
{
    public Vector3 TorsoOffsetMeters, HeadOffsetMeters;
    public float HeadPitchRad, HeadRollRad;
}

/// <summary>Réglage utilisateur d'un rétroviseur : visée en degrés et indicateur de réglage personnalisé.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct MirrorSettingView
{
    public float YawDegrees, PitchDegrees;
    public byte Custom;
}

/// <summary>Réglages des rétroviseurs : gauche, droit, central, écran (version 12).</summary>
[InlineArray(4)]
public struct MirrorSettings4
{
    private MirrorSettingView _element0;
}

/// <summary>Réglages de vue de l'utilisateur (version 12).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ViewSettingsView
{
    /// <summary>Intensité des mouvements de vue en pour cent (100 nominal, 200 maximal).</summary>
    public float ViewMotionPercent;
    public MirrorSettings4 Mirrors;
}

/// <summary>État de la peluche du rétroviseur (version 12), repère du modèle (+X droite, +Y haut, +Z arrière), pivot à l'origine ; absente : tout à zéro.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct KeychainView
{
    public Vector3 PositionMeters, VelocityMps;
    public float TwistRad, Squash;
    /// <summary>Longueur de la ficelle (m), version 13 ; 0 sans peluche.</summary>
    public float LengthMeters;
    /// <summary>Direction unitaire du pivot vers la peluche ; -Y si dégénérée (version 15).</summary>
    public Vector3 Direction;
    /// <summary>Axe X de la peluche : repère de torsion de <see cref="Direction"/> tourné de <see cref="TwistRad"/> autour d'elle (version 15).</summary>
    public Vector3 AxisX;
    /// <summary>Mou de la ficelle, 0 (tendue) à 1 (version 15).</summary>
    public float Slackness;
    /// <summary>Longueur de ficelle visible (m) : distance au pivot moins la boucle-centre reçue (version 15).</summary>
    public float LoopDistanceMeters;
}

/// <summary>
/// Surface et dégâts d'un adversaire : mêmes grandeurs que <see cref="VehicleSurfaceView"/> sans le détail par disque (version 12), puis dégâts
/// publiés par la session (version 14) : poids de zone 0 à 1 (écrasement / borne de la zone du véhicule de l'adversaire), roues cassées, aileron et
/// splitter arrachés. Tout à 0 sans modèle de dégâts (mode Désactivés).
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct OpponentExtraView
{
    public float Spray, Front, Top, Wet, Dust;
    /// <summary>Poids de chaque zone, 0 à 1, dans l'ordre de l'énumération DamageZone (version 14).</summary>
    public DamageWeights10 ZoneWeight01;
    /// <summary>Bit i = roue i arrachée (version 14).</summary>
    public byte BrokenWheelMask;
    /// <summary>0/1 (version 14).</summary>
    public byte SplitterDetached, WingDetached;
}

/// <summary>
/// Billes et débris posés sur la route autour du véhicule, calculés par l'hôte (version 14) : le client n'instancie que. Le contenu (en-tête, table
/// de pavés de 8 m, transformations des billes puis des débris) se copie par <c>rg_host_copy_road_texture</c> kind 6 quand <see cref="Revision"/> change.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ScatterView
{
    /// <summary>0 : rien de publié ; croît à chaque recalcul.</summary>
    public uint Revision;
    public int ChunkCount, MarbleCount, DebrisCount;
}

/// <summary>Surface de chaque adversaire, même indice que <see cref="FrameView.Opponents"/> (version 12).</summary>
[InlineArray(OpponentViews.MaxOpponents)]
public struct OpponentExtras
{
    private OpponentExtraView _element0;
}
