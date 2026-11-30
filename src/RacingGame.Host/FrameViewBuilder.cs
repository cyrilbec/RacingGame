using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Valeurs que la publication du solveur ne porte pas (commandes, météo, tampons). Défaut = 0.</summary>
public readonly record struct FrameInputs(
    float Throttle01 = 0f, float Brake01 = 0f, float Clutch01 = 0f, float SteeringWheelRadians = 0f,
    uint SkidPointCount = 0, uint RubberRevision = 0, uint WaterRevision = 0,
    float WheelRadiusMeters = 0f, VehicleBodyMotion? BodyMotion = null);

/// <summary>Remplit une <see cref="FrameView"/> depuis la publication interpolée, sans allocation.</summary>
public static class FrameViewBuilder
{
    // Le contrat cite VehiclePresentation seul ; la caisse (State) est dans VehicleFrame, qui porte aussi VehiclePresentation.
    public static void Fill(in VehicleFrame interpolated, in StageStatus status, long tick, uint attemptId,
        double simulatedSeconds, in CameraPose camera, EngineCoordinates coordinates, ref FrameView view,
        in FrameInputs inputs = default)
    {
        VehicleState state = interpolated.State;
        VehiclePresentation presentation = interpolated.Presentation;

        view.Version = FrameView.CurrentVersion;
        view.AttemptId = attemptId;
        view.Tick = tick;
        view.SimulatedSeconds = simulatedSeconds;
        view.Body.Position = coordinates.Position(state.PositionMeters);
        view.Body.Rotation = coordinates.Rotation(state.Orientation);
        view.Camera.Pose.Position = coordinates.Position(camera.PositionIso);
        view.Camera.Pose.Rotation = coordinates.Rotation(camera.RotationIso);
        view.Camera.FovDegrees = camera.FovDegrees;

        view.Dynamics.SpeedMps = state.LinearVelocityMps.Length();
        view.Dynamics.EngineRpm = state.EngineRpm;
        view.Dynamics.Gear = state.Gear;
        view.Inputs.SteeringWheelRadians = inputs.SteeringWheelRadians;
        view.Inputs.Throttle01 = inputs.Throttle01;
        view.Inputs.Brake01 = inputs.Brake01;
        view.Inputs.Clutch01 = inputs.Clutch01;

        view.Stage.ElapsedSeconds = status.ElapsedSeconds;
        view.Stage.DeltaSeconds = status.DeltaSeconds ?? 0.0;
        view.Stage.State = status.IsFinished ? 2 : status.IsRunning ? 1 : 0;
        view.Ground.SkidPointCount = inputs.SkidPointCount;
        view.Ground.RubberRevision = inputs.RubberRevision;
        view.Ground.WaterRevision = inputs.WaterRevision;

        FillWheels(in presentation, in state, coordinates, inputs.WheelRadiusMeters, ref view);
        FillDynamics(in presentation, in state, inputs.BodyMotion, ref view.Dynamics);
        FillDamage(in presentation, ref view.Damage);
    }

    private static void FillWheels(in VehiclePresentation presentation, in VehicleState state, EngineCoordinates coordinates,
        float wheelRadiusMeters, ref FrameView view)
    {
        // Vitesse de rotation mesurée ; sinon vitesse avant de la caisse sur le rayon de roue.
        Vector4 wheelSpeeds;
        if (presentation.WheelSpeedsRadPerSec is { } measured) wheelSpeeds = measured;
        else
        {
            float forwardSpeed = Vector3.Transform(state.LinearVelocityMps, Quaternion.Inverse(state.Orientation)).X;
            wheelSpeeds = new Vector4(wheelRadiusMeters > 0f ? forwardSpeed / wheelRadiusMeters : 0f);
        }
        Vector4 camber = presentation.WheelCamberAnglesRad ?? default;
        Vector4 steering = presentation.WheelSteeringAnglesRad ?? default;
        bool hasSteering = presentation.WheelSteeringAnglesRad.HasValue;
        float road = presentation.RoadWheelAngleRad ?? 0f;
        Vector4 compression = presentation.CompressionMeters ?? default;
        bool hasHub = presentation.SuspensionHub.HasValue;
        SuspensionHubSnapshot hub = presentation.SuspensionHub ?? default;

        for (int i = 0; i < 4; i++)
        {
            float steer = hasSteering ? steering[i] : i < 2 ? road : 0f;
            ref WheelView wheel = ref view.Wheels[i];
            Vector3 hubIso = state.PositionMeters;
            if (hasHub) hubIso += Vector3.Transform(hub.Wheels[i].WheelCenter, state.Orientation);
            Quaternion rotationIso = Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, steer), state.Orientation);
            wheel.Hub.Position = coordinates.Position(hubIso);
            wheel.Hub.Rotation = coordinates.Rotation(rotationIso);
            wheel.SteerRadians = steer;
            wheel.SuspensionMeters = compression[i];
            wheel.AngularSpeedRadPerSec = wheelSpeeds[i];
            wheel.CamberRad = camber[i] * (i % 2 == 0 ? -1f : 1f);
        }
    }

    private static void FillDynamics(in VehiclePresentation presentation, in VehicleState state, VehicleBodyMotion? motion, ref DynamicsView dynamics)
    {
        dynamics.CenterOfMassFromAxleMidpoint = presentation.CenterOfMassFromAxleMidpointMeters;
        dynamics.BackfireActive = presentation.BackfireActive is true ? (byte)1 : (byte)0;
        dynamics.BrakeLightOn = presentation.BrakeLightOn is true ? (byte)1 : (byte)0;
        dynamics.HasWheelSpeeds = presentation.WheelSpeedsRadPerSec.HasValue ? (byte)1 : (byte)0;
        if (motion is not null)
        {
            dynamics.Motion.SpecificForce = motion.SpecificForce;
            dynamics.Motion.Velocity = motion.Velocity;
            dynamics.Motion.IsValid = motion.IsValid ? (byte)1 : (byte)0;
        }

        ref SuspensionHubView target = ref dynamics.Hub;
        target.OrientationIso = state.Orientation;
        if (presentation.SuspensionHub is not { } hub) { target.Present = 0; return; }
        target.Present = 1;
        target.WheelRadiusMeters = hub.WheelRadiusMeters;
        target.TireHalfWidthMeters = hub.TireHalfWidthMeters;
        for (int i = 0; i < 4; i++)
        {
            ref readonly SuspensionHubWheel source = ref hub.Wheels[i];
            ref SuspensionHubWheelView wheel = ref target.Wheels[i];
            wheel.Guided = source.Guided ? (byte)1 : (byte)0;
            wheel.WheelCenter = source.WheelCenter; wheel.Contact = source.Contact; wheel.WheelAxis = source.WheelAxis;
            wheel.UpperInner0 = source.UpperInner0; wheel.UpperInner1 = source.UpperInner1; wheel.UpperOuter = source.UpperOuter;
            wheel.LowerInner0 = source.LowerInner0; wheel.LowerInner1 = source.LowerInner1; wheel.LowerOuter = source.LowerOuter;
            wheel.TieRodInner = source.TieRodInner; wheel.TieRodOuter = source.TieRodOuter;
            wheel.SpringInner = source.SpringInner; wheel.SpringOuter = source.SpringOuter;
            wheel.RollCenterHeightMeters = source.RollCenterHeightMeters;
            wheel.Compression01 = source.Compression01;
        }
    }

    private static void FillDamage(in VehiclePresentation presentation, ref DamageView target)
    {
        DamageState damage = presentation.Damage ?? DamageState.Intact;
        target.CrushMeters = damage.CrushMeters;
        target.EngineDamage01 = damage.EngineDamage01;
        target.CoolantFraction01 = damage.CoolantFraction01;
        target.RackOffsetRad = damage.RackOffsetRad;
        target.BrokenWheelMask = damage.BrokenWheelMask;
        target.SplitterDetached = damage.SplitterDetached ? (byte)1 : (byte)0;
        target.WingDetached = damage.WingDetached ? (byte)1 : (byte)0;
        target.EngineSeized = damage.EngineSeized ? (byte)1 : (byte)0;
        target.DamageWarning = presentation.Dashboard.TryGet(DashboardSignal.DamageWarning, out float warning) && warning >= 0.5f ? (byte)1 : (byte)0;
    }
}
