using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;

namespace RacingGame.Host;

/// <summary>Position et rotation en unités et repère du moteur (EngineCoordinates).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EngineTransform
{
    public Vector3 Position;
    public Quaternion Rotation;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct WheelView
{
    /// <summary>Moyeu : centre de roue de SuspensionHub (repère caisse) porté dans le monde, lacet = braquage ; centre de la caisse sans SuspensionHub.</summary>
    public EngineTransform Hub;
    /// <summary>VehiclePresentation.WheelSteeringAnglesRad[i], sinon RoadWheelAngleRad pour les roues avant, sinon 0.</summary>
    public float SteerRadians;
    /// <summary>VehiclePresentation.CompressionMeters[i].</summary>
    public float SuspensionMeters;
    /// <summary>Vitesse angulaire de la roue (prompt 06 ; 0 d'ici là).</summary>
    public float AngularSpeedRadPerSec;
    /// <summary>Carrossage signé (prompt 06 ; 0 d'ici là).</summary>
    public float CamberRad;
}

/// <summary>Quatre roues, ordre avant gauche, avant droit, arrière gauche, arrière droit.</summary>
[InlineArray(4)]
public struct Wheels4
{
    private WheelView _element0;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct DamageView
{
    /// <summary>DamageState.CrushMeters (index (int)DamageZone).</summary>
    public DamageWeights10 CrushMeters;
    /// <summary>DamageState.EngineDamage01.</summary>
    public float EngineDamage01;
    /// <summary>DamageState.CoolantFraction01.</summary>
    public float CoolantFraction01;
    /// <summary>DamageState.RackOffsetRad.</summary>
    public float RackOffsetRad;
    /// <summary>DamageState.BrokenWheelMask (bit i = roue i).</summary>
    public byte BrokenWheelMask;
    /// <summary>DamageState.SplitterDetached (0/1).</summary>
    public byte SplitterDetached;
    /// <summary>DamageState.WingDetached (0/1).</summary>
    public byte WingDetached;
    /// <summary>DamageState.EngineSeized (0/1).</summary>
    public byte EngineSeized;
    /// <summary>Signal de tableau de bord damageWarning (0/1) ; 0 s'il n'est pas publié.</summary>
    public byte DamageWarning;
    /// <summary>Poids de chaque zone, 0 à 1 : CrushMeters[z] / borne d'écrasement de la zone (DamageSpecs), calculé par l'hôte ; ajouté au prompt 09.</summary>
    public DamageWeights10 ZoneWeight01;
}

/// <summary>Un poids par zone de dégâts, dans l'ordre de l'énumération DamageZone.</summary>
[InlineArray(10)]
public struct DamageWeights10
{
    private float _element0;
}

/// <summary>Santé de la simulation (contrat-defaut.md) : arrêtée sur une exception de la boucle temps réel.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct HealthView
{
    /// <summary>1 dès que la boucle de simulation s'est arrêtée sur une exception.</summary>
    public byte Faulted;
    /// <summary>Pas fautif (SimulationFaultException.Tick) ; −1 pour une autre exception, 0 tant que Faulted vaut 0.</summary>
    public long FaultTick;
}

/// <summary>Image présentée au moteur : structure plate sans référence managée (contrat-frameview.md).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct FrameView
{
    /// <summary>Version de la disposition. Le contrat nomme la constante « Version » ; le champ du même nom l'interdit en C#.</summary>
    public const uint CurrentVersion = 3;

    /// <summary>= CurrentVersion, écrit à chaque remplissage.</summary>
    public uint Version;
    /// <summary>Paramètre attemptId de Fill (PublishedStep.Attempt).</summary>
    public uint AttemptId;
    /// <summary>Paramètre tick de Fill (PublishedStep.Tick).</summary>
    public long Tick;
    /// <summary>Paramètre simulatedSeconds de Fill (PublishedStep.SimulationTimeSeconds).</summary>
    public double SimulatedSeconds;
    /// <summary>VehicleFrame.State.PositionMeters et Orientation interpolés, convertis.</summary>
    public EngineTransform Body;
    public Wheels4 Wheels;
    public DynamicsView Dynamics;
    public TyresView Tyres;
    public DashboardView Dashboard;
    public StageView Stage;
    /// <summary>VehiclePresentation.Damage, DamageState.Intact sans dégâts.</summary>
    public DamageView Damage;
    public WipersView Wipers;
    public CameraView Camera;
    public WeatherView Weather;
    public ReplayView Replay;
    public InputsView Inputs;
    public GroundView Ground;
    /// <summary>Défaut de simulation, écrit par <c>FrameViewBuilder.Fill</c>.</summary>
    public HealthView Health;
}
