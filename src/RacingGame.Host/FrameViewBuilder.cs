using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>Valeurs que la publication du solveur ne porte pas (commandes, météo, tampons). Défaut = 0.</summary>
public readonly record struct FrameInputs(
    float Throttle01 = 0f, float Brake01 = 0f, float Clutch01 = 0f, float SteeringWheelRadians = 0f,
    float Rain01 = 0f, float Wetness01 = 0f,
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
        view.Camera.Position = coordinates.Position(camera.PositionIso);
        view.Camera.Rotation = coordinates.Rotation(camera.RotationIso);
        view.CameraFovDegrees = camera.FovDegrees;

        view.SpeedKph = presentation.Dashboard.TryGet(DashboardSignal.SpeedKph, out float kph)
            ? kph : state.LinearVelocityMps.Length() * 3.6f;
        view.EngineRpm = state.EngineRpm;
        view.Gear = state.Gear;
        view.SteeringWheelRadians = inputs.SteeringWheelRadians;
        view.Throttle01 = inputs.Throttle01;
        view.Brake01 = inputs.Brake01;
        view.Clutch01 = inputs.Clutch01;

        view.StageSeconds = (float)status.ElapsedSeconds;
        view.LapDeltaSeconds = status.DeltaSeconds is { } delta ? (float)delta : 0f;
        view.StageState = status.IsFinished ? 2 : status.IsRunning ? 1 : 0;
        view.Rain01 = inputs.Rain01;
        view.Wetness01 = inputs.Wetness01;
        view.SkidPointCount = inputs.SkidPointCount;
        view.RubberRevision = inputs.RubberRevision;
        view.WaterRevision = inputs.WaterRevision;

        FillWheels(in presentation, in state, coordinates, ref view);
        FillDamage(in presentation, ref view.Damage);
    }

    private static void FillWheels(in VehiclePresentation presentation, in VehicleState state, EngineCoordinates coordinates, ref FrameView view)
    {
        Vector4 steering = presentation.WheelSteeringAnglesRad ?? default;
        bool hasSteering = presentation.WheelSteeringAnglesRad.HasValue;
        float road = presentation.RoadWheelAngleRad ?? 0f;
        Vector4 compression = presentation.CompressionMeters ?? default;
        Vector4 slip = presentation.SlipRatio ?? default;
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
            wheel.SpinRadians = 0f;
            wheel.SteerRadians = steer;
            wheel.SuspensionMeters = compression[i];
            wheel.SlipRatio = slip[i];
            wheel.SlipAngleRadians = 0f;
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
