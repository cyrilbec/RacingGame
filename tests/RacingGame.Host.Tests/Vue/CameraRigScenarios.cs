using RacingGame.Physics;
using System.Numerics;
using RacingGame.Controls;
using RacingGame.Frontend;

namespace RacingGame.Host.Tests;

// CameraRig sans moteur : cycle des vues, poursuite, convergence du lissage, FOV, zéro allocation.
internal static class CameraRigScenarios
{
    private const float Dt = 1f / 60f;
    private const float CarSpeed = 30f;
    private const float InteriorFov = 55f;

    public static void Verify()
    {
        VerifyViewCycle();
        VerifyChasePlacement();
        VerifySmoothingConvergence();
        VerifyFov();
        VerifyRotationConversion();
        VerifyHoodMount();
        VerifyNoAllocation();
    }

    private static CameraPose HoodPose(CameraRig rig)
    {
        CameraFrame frame = Frame(0f, 0f, false);
        Step(rig, in frame);
        rig.ToggleView();
        return Step(rig, in frame);
    }

    // Vue capot : support, inclinaison et FOV du manifeste.
    private static void VerifyHoodMount()
    {
        CameraPose rest = HoodPose(NewRig());
        float restDown = MathF.Asin(-Vector3.Transform(Vector3.UnitX, rest.RotationIso).Z);

        CameraRig pitched = NewRig();
        pitched.HoodMountPitchRad = 0.01f;
        float pitchedDown = MathF.Asin(-Vector3.Transform(Vector3.UnitX, HoodPose(pitched).RotationIso).Z);
        Require(MathF.Abs(pitchedDown - restDown - 0.01f) < 1e-5f, $"capot : tangage du support, descente supplémentaire {pitchedDown - restDown:E4} rad, attendu 0,01");

        CameraRig rolled = NewRig();
        rolled.HoodMountRollRad = 0.01f;
        Vector3 right = Vector3.Transform(new Vector3(0f, -1f, 0f), HoodPose(rolled).RotationIso);
        // Contrat : le roulis s'applique en dernier, autour de l'axe de visée déjà incliné de restDown.
        float expectedRightZ = -MathF.Sin(0.01f) * MathF.Cos(restDown);
        Require(MathF.Abs(right.Z - expectedRightZ) < 1e-5f, $"capot : roulis du support, composante Z de l'axe droit {right.Z:E4}, attendu {expectedRightZ:E4}");

        CameraRig heaved = NewRig();
        heaved.HoodMountHeaveMeters = 0.02f;
        Require(MathF.Abs(HoodPose(heaved).PositionIso.Z - rest.PositionIso.Z - 0.02f) < 1e-6f, "capot : ressaut vertical du support");

        CameraRig wide = NewRig();
        wide.HoodFovDegrees = 60f;
        Require(HoodPose(wide).FovDegrees == 60f, "capot : FOV du manifeste publié (60)");

        CameraRig tilted = NewRig();
        tilted.HoodPitchDownDegrees = 10f;
        float tiltedDown = MathF.Asin(-Vector3.Transform(Vector3.UnitX, HoodPose(tilted).RotationIso).Z);
        Require(MathF.Abs(tiltedDown - 10f * MathF.PI / 180f) < 1e-5f, $"capot : inclinaison de 10° ({tiltedDown * 180f / MathF.PI:F4}°)");
    }

    private static CameraFrame Frame(float x, float speed, bool interior) => new(
        new Vector3(x, 0f, 0.3f), Quaternion.Identity, new Vector3(speed, 0f, 0f),
        new Vector3(0.6f, 0f, 1.0f), interior ? new Vector3(0.1f, 0.35f, 1.1f) : null, new Vector3(-2.2f, 0f, 1.1f));

    private static CameraRig NewRig(float interiorFov = InteriorFov) => new() { InteriorFovDegrees = interiorFov };

    private static CameraPose Step(CameraRig rig, in CameraFrame frame) => rig.Update(in frame, default, Dt);

    private static void VerifyViewCycle()
    {
        CameraRig rig = NewRig();
        CameraFrame withInterior = Frame(0f, 0f, true);
        Step(rig, in withInterior);
        Require(rig.View == CameraRig.CameraView.Chase, "cycle : la première vue est la poursuite");
        CameraRig.CameraView[] expected = [CameraRig.CameraView.Hood, CameraRig.CameraView.Interior, CameraRig.CameraView.Chase,
            CameraRig.CameraView.Hood];
        foreach (CameraRig.CameraView view in expected)
        {
            rig.ToggleView();
            Step(rig, in withInterior);
            Require(rig.View == view, $"cycle : vue {view} attendue, obtenue {rig.View}");
        }

        CameraRig bare = NewRig();
        CameraFrame withoutInterior = Frame(0f, 0f, false);
        Step(bare, in withoutInterior);
        bare.ToggleView();
        Step(bare, in withoutInterior);
        bare.ToggleView();
        Step(bare, in withoutInterior);
        Require(bare.View == CameraRig.CameraView.Chase, "cycle : sans habitacle, capot puis retour à la poursuite");
    }

    private static void VerifyChasePlacement()
    {
        CameraRig rig = NewRig();
        CameraFrame frame = Frame(100f, 0f, false);
        CameraPose pose = Step(rig, in frame);
        Vector3 relative = pose.PositionIso - frame.CarPositionIso;
        Require(relative.X < 0f, $"poursuite : la caméra doit être derrière la caisse (X ISO relatif {relative.X:F2})");
        Require(relative.Z > 0f, $"poursuite : la caméra doit être au-dessus de la caisse (Z ISO relatif {relative.Z:F2})");
        Vector3 forward = Vector3.Transform(Vector3.UnitX, pose.RotationIso);
        Require(forward.X > 0.9f && forward.Z < 0f, $"poursuite : la caméra regarde vers l'avant et vers le bas ({forward})");
    }

    private static void VerifySmoothingConvergence()
    {
        CameraRig rig = NewRig();
        float x = 0f;
        CameraPose pose = default;
        Vector3 atTwoSeconds = default;
        float fovAtTwoSeconds = 0f;
        for (int i = 1; i <= 360; i++)
        {
            x += CarSpeed * Dt;
            CameraFrame frame = Frame(x, CarSpeed, false);
            pose = Step(rig, in frame);
            if (i == 120)
            {
                atTwoSeconds = pose.PositionIso - frame.CarPositionIso;
                fovAtTwoSeconds = pose.FovDegrees;
            }
        }
        Vector3 steady = pose.PositionIso - new Vector3(x, 0f, 0.3f);
        Require(-steady.X < 6.5f, $"poursuite : à vitesse constante la caméra reste proche de la voiture (recul {-steady.X:F2} m, attendu < 6,5)");
        float positionError = (atTwoSeconds - steady).Length() / steady.Length();
        Require(positionError < 0.01f, $"lissage : écart de position {positionError:P3} après 2 s à 60 images/s (attendu < 1 %)");
        float desiredFov = CameraRig.BaseFov + CarSpeed / 42f * 11f;
        float fovError = MathF.Abs(fovAtTwoSeconds - desiredFov) / desiredFov;
        Require(fovError < 0.01f, $"lissage : écart de FOV {fovError:P3} après 2 s (attendu < 1 %)");
    }

    private static void VerifyFov()
    {
        CameraRig rig = NewRig();
        CameraFrame frame = Frame(0f, 0f, true);
        float[] expected = [CameraRig.BaseFov, CameraRig.BaseFov, InteriorFov];
        for (int view = 0; view < expected.Length; view++)
        {
            CameraPose pose = Step(rig, in frame);
            Require(rig.ViewIndex == view, $"FOV : vue {view} attendue, obtenue {rig.ViewIndex}");
            Require(pose.FovDegrees == expected[view], $"FOV : vue {view} à {pose.FovDegrees}, attendu {expected[view]}");
            rig.ToggleView();
        }
    }

    private static void VerifyRotationConversion()
    {
        // Les rotations de la caméra en ISO retournent au même résultat que la conversion du préréglage Godot.
        EngineCoordinates godot = new(EngineAxes.Godot);
        Quaternion iso = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.7f, -0.3f, 0.2f));
        Quaternion back = CameraRig.IsoFromGodot(godot.Rotation(iso));
        float same = MathF.Abs(Quaternion.Dot(iso, back));
        Require(same > 1f - 1e-6f, $"repère : aller-retour ISO, Godot, ISO de la rotation (|dot| = {same})");
    }

    private static void VerifyNoAllocation()
    {
        CameraFrame frame = Frame(0f, CarSpeed, true);
        for (int view = 0; view < 3; view++)
        {
            CameraRig rig = NewRig();
            for (int i = 0; i < view; i++)
            {
                Step(rig, in frame);
                rig.ToggleView();
            }
            for (int i = 0; i < 300; i++) Step(rig, in frame);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Step(rig, in frame);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Require(allocated == 0, $"allocation : Update de la vue {view} a alloué {allocated} octets (attendu 0)");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
