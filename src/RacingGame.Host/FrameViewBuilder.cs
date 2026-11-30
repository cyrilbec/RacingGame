using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Valeurs que la publication du solveur ne porte pas (commandes, météo, tampons). Défaut = 0.</summary>
public readonly record struct FrameInputs(
    float Throttle01 = 0f, float Brake01 = 0f, float Clutch01 = 0f, float SteeringWheelRadians = 0f,
    uint SkidPointCount = 0, uint RubberRevision = 0, uint WaterRevision = 0);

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

        FillWheels(in presentation, in state, coordinates, ref view);
        FillDamage(in presentation, ref view.Damage);
    }

    private static void FillWheels(in VehiclePresentation presentation, in VehicleState state, EngineCoordinates coordinates, ref FrameView view)
    {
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
