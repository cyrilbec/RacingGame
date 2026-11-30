using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence de la caisse, des roues et du mouvement (plan 22, prompt 06) : sur 600 images pilotées (gaz 0,5, braquage sinusoïdal),
/// la vitesse angulaire et le carrossage de chaque roue égalent l'ancienne expression de VehicleView.cs, le mouvement de caisse égale
/// <see cref="VehicleBodyMotion"/> mis à jour sur les mêmes états et pas, et les drapeaux, le centre de masse et le hub sont recopiés.
/// </summary>
internal static class FrontiereCaisseScenarios
{
    private const int Frames = 600, SubSteps = 16;
    private const float SimStep = 1f / 1000f, FrameDelta = SubSteps * SimStep;

    public static void Verify(VehicleSpecs specs)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity));
        VehicleBodyMotion hostMotion = new(), referenceMotion = new();
        EngineCoordinates coordinates = new(EngineAxes.Godot);
        CameraPose camera = new(Vector3.Zero, Quaternion.Identity, 60f);
        FrameView view = default;
        float maxSpeed = 0f, maxCamber = 0f;
        int measuredFrames = 0;
        for (int frame = 0; frame < Frames; frame++)
        {
            DriverInputs inputs = new() { RequestedGear = 2, Throttle = 0.5f, SteeringWheelAngleRad = 0.4f * MathF.Sin(frame * 0.03f) };
            VehicleFrame published = default;
            for (int i = 0; i < SubSteps; i++) published = sim.Step(SimStep, in inputs);
            VehicleState state = published.State;
            VehiclePresentation presentation = published.Presentation;

            hostMotion.Update(in state, FrameDelta);
            FrameViewBuilder.Fill(in published, default, frame, 1, frame * FrameDelta, in camera, coordinates, ref view,
                new FrameInputs(WheelRadiusMeters: specs.WheelRadiusMeters, BodyMotion: hostMotion));

            // Ancienne expression de VehicleView.Present.
            Vector4 wheelSpeeds;
            if (presentation.WheelSpeedsRadPerSec is { } measured) { wheelSpeeds = measured; measuredFrames++; }
            else
            {
                float forwardSpeed = Vector3.Transform(state.LinearVelocityMps, Quaternion.Inverse(state.Orientation)).X;
                wheelSpeeds = new Vector4(forwardSpeed / specs.WheelRadiusMeters);
            }
            referenceMotion.Update(in state, FrameDelta);
            for (int i = 0; i < 4; i++)
            {
                float camber = presentation.WheelCamberAnglesRad.GetValueOrDefault()[i] * (i % 2 == 0 ? -1f : 1f);
                Require(Bits(view.Wheels[i].AngularSpeedRadPerSec) == Bits(wheelSpeeds[i]), $"image {frame}, roue {i} : vitesse angulaire {view.Wheels[i].AngularSpeedRadPerSec:R} au lieu de {wheelSpeeds[i]:R}");
                Require(Bits(view.Wheels[i].CamberRad) == Bits(camber), $"image {frame}, roue {i} : carrossage {view.Wheels[i].CamberRad:R} au lieu de {camber:R}");
                maxSpeed = MathF.Max(maxSpeed, MathF.Abs(wheelSpeeds[i]));
                maxCamber = MathF.Max(maxCamber, MathF.Abs(camber));
            }
            BodyMotionView motion = view.Dynamics.Motion;
            Require(motion.SpecificForce == referenceMotion.SpecificForce && motion.Velocity == referenceMotion.Velocity
                && (motion.IsValid != 0) == referenceMotion.IsValid, $"image {frame} : Motion différent de VehicleBodyMotion");
            DynamicsView dynamics = view.Dynamics;
            Require(dynamics.CenterOfMassFromAxleMidpoint == presentation.CenterOfMassFromAxleMidpointMeters, $"image {frame} : centre de masse");
            Require((dynamics.BackfireActive != 0) == (presentation.BackfireActive is true) && (dynamics.BrakeLightOn != 0) == (presentation.BrakeLightOn is true)
                && (dynamics.HasWheelSpeeds != 0) == presentation.WheelSpeedsRadPerSec.HasValue, $"image {frame} : drapeaux de caisse");
            Require(dynamics.Hub.OrientationIso == state.Orientation && (dynamics.Hub.Present != 0) == presentation.SuspensionHub.HasValue, $"image {frame} : hub");
            if (presentation.SuspensionHub is { } hub)
            {
                Require(dynamics.Hub.WheelRadiusMeters == hub.WheelRadiusMeters && dynamics.Hub.TireHalfWidthMeters == hub.TireHalfWidthMeters, $"image {frame} : rayon du hub");
                for (int i = 0; i < 4; i++)
                {
                    ref readonly SuspensionHubWheel source = ref hub.Wheels[i];
                    ref readonly SuspensionHubWheelView copy = ref dynamics.Hub.Wheels[i];
                    Require(copy.WheelCenter == source.WheelCenter && copy.Contact == source.Contact && copy.WheelAxis == source.WheelAxis
                        && copy.SpringInner == source.SpringInner && copy.SpringOuter == source.SpringOuter && copy.TieRodOuter == source.TieRodOuter
                        && copy.Compression01 == source.Compression01 && (copy.Guided != 0) == source.Guided, $"image {frame}, roue {i} : hub recopié");
                }
            }
        }
        Require(maxSpeed > 10f, $"la suite ne roule pas (vitesse angulaire max {maxSpeed:F1} rad/s)");
        Console.WriteLine($"  caisse : {Frames} images, vitesse angulaire max {maxSpeed:F1} rad/s, carrossage max {maxCamber * 180f / MathF.PI:F2} deg, vitesses mesurées {measuredFrames}/{Frames}");

        // Repli sans vitesse mesurée : vitesse avant de la caisse sur le rayon, identique aux quatre roues.
        VehicleState rolling = new(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f), Vector3.Transform(new Vector3(20f, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f)), default, 3000f, 3);
        VehicleFrame fallback = new(rolling, default);
        FrameView fallbackView = default;
        FrameViewBuilder.Fill(in fallback, default, 1, 1, 0, in camera, coordinates, ref fallbackView, new FrameInputs(WheelRadiusMeters: 0.5f));
        for (int i = 0; i < 4; i++)
            Require(MathF.Abs(fallbackView.Wheels[i].AngularSpeedRadPerSec - 40f) < 1e-3f, $"repli : roue {i} = {fallbackView.Wheels[i].AngularSpeedRadPerSec} rad/s (attendu 40)");
        Require(fallbackView.Dynamics.HasWheelSpeeds == 0, "repli : HasWheelSpeeds doit valoir 0");
    }

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
