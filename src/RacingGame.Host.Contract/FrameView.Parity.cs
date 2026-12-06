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
}

/// <summary>Surface d'un adversaire : mêmes grandeurs que <see cref="VehicleSurfaceView"/> sans le détail par disque (version 12).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct OpponentExtraView
{
    public float Spray, Front, Top, Wet, Dust;
}

/// <summary>Surface de chaque adversaire, même indice que <see cref="FrameView.Opponents"/> (version 12).</summary>
[InlineArray(OpponentViews.MaxOpponents)]
public struct OpponentExtras
{
    private OpponentExtraView _element0;
}
