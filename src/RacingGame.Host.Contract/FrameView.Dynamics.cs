using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Dynamique de la caisse.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DynamicsView
{
    /// <summary>Norme de VehicleState.LinearVelocityMps.</summary>
    public float SpeedMps;
    public float EngineRpm;
    public int Gear;
    /// <summary>Repère caisse ISO ; (0, 0, 0) = non publié.</summary>
    public Vector3 CenterOfMassFromAxleMidpoint;
    public byte BackfireActive, BrakeLightOn, HasWheelSpeeds;
    public BodyMotionView Motion;
    public SuspensionHubView Hub;
}

/// <summary>
/// Groupe motopropulseur du véhicule joueur (version 25, plan 112) : quota de push-to-pass et énergie hybride. Un indicateur
/// de présence à 0 laisse les valeurs du bloc à 0 ; le son et l'affichage lisent ces sorties sans retour sur le solveur.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct PowertrainView
{
    /// <summary>1 si le véhicule a un bloc <c>engine.pushToPass</c>.</summary>
    public byte PushToPassPresent;
    /// <summary>1 pendant que le push-to-pass est actif.</summary>
    public byte PushToPassActive;
    /// <summary>1 si le véhicule a un bloc <c>engine.hybrid</c>.</summary>
    public byte HybridPresent;
    /// <summary>Quota de push-to-pass restant, en secondes.</summary>
    public float PushToPassRemainingSeconds;
    /// <summary>Délai restant avant une nouvelle activation, en secondes.</summary>
    public float PushToPassCooldownSeconds;
    /// <summary>Énergie stockée par l'hybride, en kJ.</summary>
    public float HybridEnergyKj;
    /// <summary>Énergie stockée, fraction de la capacité (0 à 1).</summary>
    public float HybridEnergy01;
    /// <summary>Puissance mécanique du moteur électrique en kW, positive au déploiement, négative à la récupération.</summary>
    public float HybridPowerKw;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct BodyMotionView
{
    public Vector3 SpecificForce;
    public Vector3 Velocity;
    public byte IsValid;
}

/// <summary>Repère caisse ISO (X avant, Y gauche, Z haut), mètres : non converti.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SuspensionHubWheelView
{
    public byte Guided;
    public Vector3 WheelCenter, Contact, WheelAxis, UpperInner0, UpperInner1, UpperOuter, LowerInner0, LowerInner1, LowerOuter,
        TieRodInner, TieRodOuter, SpringInner, SpringOuter;
    /// <summary>NaN si indisponible.</summary>
    public float RollCenterHeightMeters;
    public float Compression01;
}

[InlineArray(4)]
public struct HubWheels4
{
    private SuspensionHubWheelView _element0;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SuspensionHubView
{
    /// <summary>0 : ancrage non publié, rien à dessiner.</summary>
    public byte Present;
    public HubWheels4 Wheels;
    public float WheelRadiusMeters, TireHalfWidthMeters;
    /// <summary>VehicleState.Orientation non convertie.</summary>
    public Quaternion OrientationIso;
}
