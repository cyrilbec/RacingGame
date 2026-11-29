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
    /// <summary>Sans source dans la publication (seule la vitesse angulaire est publiée) : 0, à intégrer par le moteur.</summary>
    public float SpinRadians;
    /// <summary>VehiclePresentation.WheelSteeringAnglesRad[i], sinon RoadWheelAngleRad pour les roues avant, sinon 0.</summary>
    public float SteerRadians;
    /// <summary>VehiclePresentation.CompressionMeters[i].</summary>
    public float SuspensionMeters;
    /// <summary>VehiclePresentation.SlipRatio[i].</summary>
    public float SlipRatio;
    /// <summary>Sans source dans la publication (télémétrie seulement) : 0.</summary>
    public float SlipAngleRadians;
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
    public DamageZoneValues CrushMeters;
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
}

/// <summary>Image présentée au moteur : structure plate sans référence managée (contrat-frameview.md).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct FrameView
{
    /// <summary>Version de la disposition. Le contrat nomme la constante « Version » ; le champ du même nom l'interdit en C#.</summary>
    public const uint CurrentVersion = 1;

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
    /// <summary>CameraPose.PositionIso et RotationIso convertis.</summary>
    public EngineTransform Camera;
    /// <summary>CameraPose.FovDegrees.</summary>
    public float CameraFovDegrees;
    /// <summary>Signal speedKph de VehiclePresentation.Dashboard, sinon norme de State.LinearVelocityMps * 3,6.</summary>
    public float SpeedKph;
    /// <summary>VehicleFrame.State.EngineRpm.</summary>
    public float EngineRpm;
    /// <summary>FrameInputs.SteeringWheelRadians (PublishedStep.SteeringWheelAngleRad).</summary>
    public float SteeringWheelRadians;
    /// <summary>FrameInputs.Throttle01 (PublishedStep.Throttle01).</summary>
    public float Throttle01;
    /// <summary>FrameInputs.Brake01 (commandes ; absent de la publication).</summary>
    public float Brake01;
    /// <summary>FrameInputs.Clutch01 (commandes ; absent de la publication).</summary>
    public float Clutch01;
    /// <summary>VehicleFrame.State.Gear.</summary>
    public int Gear;
    /// <summary>StageStatus.ElapsedSeconds.</summary>
    public float StageSeconds;
    /// <summary>StageStatus.DeltaSeconds, 0 sans référence.</summary>
    public float LapDeltaSeconds;
    /// <summary>0 = non démarrée, 1 = en cours (IsRunning), 2 = terminée (IsFinished).</summary>
    public int StageState;
    /// <summary>FrameInputs.Rain01 (météo ; absent de la publication).</summary>
    public float Rain01;
    /// <summary>FrameInputs.Wetness01 (météo ; absent de la publication).</summary>
    public float Wetness01;
    /// <summary>FrameInputs.SkidPointCount (HostBuffers).</summary>
    public uint SkidPointCount;
    /// <summary>FrameInputs.RubberRevision (HostBuffers).</summary>
    public uint RubberRevision;
    /// <summary>FrameInputs.WaterRevision (HostBuffers).</summary>
    public uint WaterRevision;
    /// <summary>VehiclePresentation.Damage, DamageState.Intact sans dégâts.</summary>
    public DamageView Damage;
}
