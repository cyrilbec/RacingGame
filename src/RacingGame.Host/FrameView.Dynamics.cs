using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Dynamique de la caisse (contrat-frameview.md). Mouvement, moyeu et drapeaux sont remplis aux prompts 06 à 09.</summary>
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
