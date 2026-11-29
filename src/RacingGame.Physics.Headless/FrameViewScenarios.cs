using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

// FrameView (contrat-frameview.md) : tailles, absence de référence, cas Unreal, ordre des roues, version, zéro allocation.
internal static class FrameViewScenarios
{
    public static void Verify()
    {
        Require(Unsafe.SizeOf<EngineTransform>() == 28, $"taille : EngineTransform = {Unsafe.SizeOf<EngineTransform>()} (attendu 28)");
        Require(Unsafe.SizeOf<WheelView>() == 48, $"taille : WheelView = {Unsafe.SizeOf<WheelView>()} (attendu 48)");
        Require(!RuntimeHelpers.IsReferenceOrContainsReferences<FrameView>(), "FrameView ne doit contenir aucune référence managée");
        Require(!RuntimeHelpers.IsReferenceOrContainsReferences<SkidPointView>(), "SkidPointView ne doit contenir aucune référence managée");

        VerifyUnrealReference();
        VerifyWheelOrderAndVersion();
        VerifyNoAllocation();
    }

    private static VehicleFrame Frame(Vector3 position, Vector4? compression = null)
    {
        VehiclePresentation presentation = new(CompressionMeters: compression, SlipRatio: new Vector4(0.1f, 0.2f, 0.3f, 0.4f))
        {
            WheelSteeringAnglesRad = new Vector4(0.01f, 0.02f, 0f, 0f)
        };
        return new VehicleFrame(new VehicleState(position, Quaternion.Identity, new Vector3(10f, 0f, 0f), default, 5000f, 3), presentation);
    }

    private static void VerifyUnrealReference()
    {
        FrameView view = default;
        CameraPose camera = new(new Vector3(1f, 2f, 3f), Quaternion.Identity, 70f);
        VehicleFrame frame = Frame(new Vector3(10f, 2f, 0.5f));
        FrameViewBuilder.Fill(in frame, default, 7, 2, 1.5, in camera, new EngineCoordinates(EngineAxes.Unreal), ref view);
        Require(Near(view.Body.Position, new Vector3(1000f, -200f, 50f)), $"cas Unreal : Body.Position = {view.Body.Position} (attendu (1000, -200, 50))");
        Require(Near(new Vector3(view.Body.Rotation.X, view.Body.Rotation.Y, view.Body.Rotation.Z), Vector3.Zero) && MathF.Abs(view.Body.Rotation.W - 1f) < 1e-6f,
            $"cas Unreal : Body.Rotation = {view.Body.Rotation} (attendu (0, 0, 0, 1))");
        Require(Near(view.Camera.Position, new Vector3(100f, -200f, 300f)), "cas Unreal : position de la caméra");
        Require(view.Tick == 7 && view.AttemptId == 2 && view.SimulatedSeconds == 1.5 && view.Gear == 3 && view.CameraFovDegrees == 70f,
            "champs d'identification et de caméra recopiés");
        Require(MathF.Abs(view.SpeedKph - 36f) < 1e-4f, $"vitesse : {view.SpeedKph} kph (attendu 36)");
    }

    private static void VerifyWheelOrderAndVersion()
    {
        FrameView view = default;
        view.Version = 99;
        VehicleFrame frame = Frame(Vector3.Zero, new Vector4(0.001f, 0.002f, 0.003f, 0.004f));
        FrameViewBuilder.Fill(in frame, default, 1, 1, 0, new CameraPose(Vector3.Zero, Quaternion.Identity, 60f),
            new EngineCoordinates(EngineAxes.Godot), ref view);
        Require(view.Version == FrameView.CurrentVersion, "Version doit être écrit à chaque remplissage");
        for (int i = 0; i < 4; i++)
        {
            Require(MathF.Abs(view.Wheels[i].SuspensionMeters - 0.001f * (i + 1)) < 1e-7f, $"ordre des roues : débattement de la roue {i} = {view.Wheels[i].SuspensionMeters}");
            Require(MathF.Abs(view.Wheels[i].SlipRatio - 0.1f * (i + 1)) < 1e-6f, $"ordre des roues : glissement de la roue {i} = {view.Wheels[i].SlipRatio}");
        }
        Require(view.Wheels[0].SteerRadians == 0.01f && view.Wheels[1].SteerRadians == 0.02f, "braquage des roues avant");
    }

    private static void VerifyNoAllocation()
    {
        FrameView view = default;
        VehicleFrame frame = Frame(new Vector3(5f, 1f, 0.3f), new Vector4(0.001f));
        CameraPose camera = new(new Vector3(1f, 2f, 3f), Quaternion.Identity, 70f);
        EngineCoordinates coordinates = new(EngineAxes.Unreal);
        StageStatus status = default;
        for (int i = 0; i < 1000; i++) FrameViewBuilder.Fill(in frame, in status, i, 1, i * 0.001, in camera, coordinates, ref view);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) FrameViewBuilder.Fill(in frame, in status, i, 1, i * 0.001, in camera, coordinates, ref view);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"allocation : Fill a alloué {allocated} octets (attendu 0)");
    }

    private static bool Near(Vector3 a, Vector3 b) => (a - b).Length() < 1e-4f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
