using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Physics.Headless;

// Mouvement de caméra (CameraMotion) : cas de référence de contrat-mouvement.md, pas de 1/60 s.
internal static class CameraMotionScenarios
{
    private const float Dt = 1f / 60f;
    private const float G = 9.80665f;
    private static readonly Vector3 Rest = new(0f, 0f, G);

    public static void Verify()
    {
        VerifyRest();
        VerifyChaseDirections();
        VerifyCockpitBump();
        VerifyIntensity();
        VerifyFrameRateIndependence();
        VerifyNoAllocation();
    }

    private static CameraMotion Run(float seconds, Vector3 force, float intensity = 1f, float dt = Dt)
    {
        CameraMotion motion = new();
        Advance(motion, seconds, force, intensity, dt);
        return motion;
    }

    private static void Advance(CameraMotion motion, float seconds, Vector3 force, float intensity = 1f, float dt = Dt)
    {
        int steps = (int)MathF.Round(seconds / dt);
        for (int i = 0; i < steps; i++) motion.Step(dt, force, intensity);
    }

    private static void VerifyRest()
    {
        CameraShake s = Run(2f, Rest).Current;
        Require(s.CockpitOffsetIso.Length() < 1e-6f && MathF.Abs(s.CockpitPitchDownRad) < 1e-6f && s.ChaseOffsetBody.Length() < 1e-6f,
            "repos : la secousse doit être nulle à 1e-6 près");
    }

    private static void VerifyChaseDirections()
    {
        CameraShake brake = Run(3f, Rest + new Vector3(-10f, 0f, 0f)).Current;
        Require(MathF.Abs(brake.ChaseOffsetBody.X - 0.338f) <= 0.005f, $"freinage : poursuite X attendue 0.338 ({brake.ChaseOffsetBody.X:F4})");
        Require(brake.CockpitOffsetIso.Length() < 1e-4f, $"freinage : habitacle attendu nul ({brake.CockpitOffsetIso.Length():E2})");

        CameraShake side = Run(3f, Rest + new Vector3(0f, 10f, 0f)).Current;
        Require(MathF.Abs(side.ChaseOffsetBody.Y - -0.169f) <= 0.005f, $"latéral : poursuite Y attendue -0.169 ({side.ChaseOffsetBody.Y:F4})");

        CameraShake fall = Run(3f, Vector3.Zero).Current;
        Require(MathF.Abs(fall.ChaseOffsetBody.Z - 0.166f) <= 0.005f, $"chute libre : poursuite Z attendue 0.166 ({fall.ChaseOffsetBody.Z:F4})");
    }

    private static void VerifyCockpitBump()
    {
        CameraMotion motion = Run(1f, Rest);
        float peak = 0f;
        Vector3 bump = Rest + new Vector3(0f, 0f, 30f);
        for (int i = 0; i < 3; i++) // 0,05 s
        {
            motion.Step(Dt, bump, 1f);
            peak = MathF.Max(peak, MathF.Abs(motion.Current.CockpitOffsetIso.Z));
        }
        for (int i = 0; i < 57; i++)
        {
            motion.Step(Dt, Rest, 1f);
            peak = MathF.Max(peak, MathF.Abs(motion.Current.CockpitOffsetIso.Z));
        }
        Require(peak is >= 0.002f and <= 0.015f, $"choc : pic habitacle Z attendu entre 2 et 15 mm ({peak * 1000:F2} mm)");
        float after = MathF.Abs(motion.Current.CockpitOffsetIso.Z);
        Require(after < 0.0005f, $"choc : habitacle 1 s après < 0.5 mm ({after * 1000:F3} mm)");
    }

    private static void VerifyIntensity()
    {
        Vector3 force = Rest + new Vector3(-10f, 4f, 20f);
        CameraShake off = Run(1f, force, 0f).Current;
        Require(off.CockpitOffsetIso == Vector3.Zero && off.CockpitPitchDownRad == 0f && off.ChaseOffsetBody == Vector3.Zero,
            "intensité 0 : sortie nulle");
        CameraShake one = Run(1f, force, 1f).Current;
        CameraShake two = Run(1f, force, 2f).Current;
        Require((two.ChaseOffsetBody - 2f * one.ChaseOffsetBody).Length() < 1e-6f
            && (two.CockpitOffsetIso - 2f * one.CockpitOffsetIso).Length() < 1e-6f
            && MathF.Abs(two.CockpitPitchDownRad - 2f * one.CockpitPitchDownRad) < 1e-6f,
            "intensité 2 : double de l’intensité 1 à 1e-6 près");
    }

    private static void VerifyFrameRateIndependence()
    {
        Vector3 force = Rest + new Vector3(-10f, 0f, 0f);
        float at60 = Run(2f, force, 1f, 1f / 60f).Current.ChaseOffsetBody.X;
        float at240 = Run(2f, force, 1f, 1f / 240f).Current.ChaseOffsetBody.X;
        Require(MathF.Abs(at60 - at240) <= 0.002f, $"cadence : poursuite X à 60 ({at60:F4}) et 240 images/s ({at240:F4}) doivent coïncider à 0.002 près");
    }

    private static void VerifyNoAllocation()
    {
        CameraMotion motion = Run(1f, Rest + new Vector3(-10f, 3f, 5f));
        Vector3 force = Rest + new Vector3(-10f, 3f, 5f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) motion.Step(Dt, force, 1f);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"allocation : Step a alloué {allocated} octets (attendu 0)");
    }

    // ---- application et hôte (contrat-mouvement.md, « Application dans CameraRig ») ----

    private static readonly Vector3 RightAxis = new(0f, -1f, 0f);

    public static void VerifyHost()
    {
        VerifyRigApplication();
        VerifyZeroIntensityIsIdentical();
        VerifyHostStable();
    }

    private static CameraFrame ReferenceFrame(Quaternion carRotation) => new(new Vector3(10f, 2f, .3f), carRotation, new Vector3(25f, 3f, 0f),
        new Vector3(.6f, 0f, 1f), new Vector3(.1f, .35f, 1.1f), new Vector3(-2.2f, 0f, 1.1f));

    // Vue 0 poursuite, 1 capot, 2 habitacle. Deux images : la secousse ne doit pas entrer dans le lissage.
    private static CameraPose PoseOf(int view, CameraShake shake, Quaternion carRotation)
    {
        CameraRig rig = new();
        CameraFrame frame = ReferenceFrame(carRotation);
        FreeCameraInput none = default;
        rig.Update(in frame, in none, Dt);
        for (int i = 0; i < view; i++) rig.ToggleView();
        rig.Shake = shake;
        rig.Update(in frame, in none, Dt);
        return rig.Update(in frame, in none, Dt);
    }

    private static void VerifyRigApplication()
    {
        Quaternion car = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.4f);
        CameraShake shake = new(new Vector3(0.004f, -0.003f, 0.006f), 0.005f, new Vector3(0.3f, -0.1f, 0.12f));
        for (int view = 0; view < 3; view++)
        {
            CameraPose bare = PoseOf(view, default, car), shaken = PoseOf(view, shake, car);
            Vector3 expectedPosition = view == 0
                ? bare.PositionIso + Vector3.Transform(shake.ChaseOffsetBody, car)
                : bare.PositionIso + Vector3.Transform(shake.CockpitOffsetIso, car);
            Require(Vector3.Distance(shaken.PositionIso, expectedPosition) < 1e-5f, $"vue {view} : décalage de position {shaken.PositionIso} au lieu de {expectedPosition}");
            if (view == 0)
                Require(shaken.RotationIso != bare.RotationIso || shake.ChaseOffsetBody != Vector3.Zero, $"vue {view} : rotation");
            else
            {
                Quaternion expected = bare.RotationIso * Quaternion.CreateFromAxisAngle(RightAxis, -shake.CockpitPitchDownRad);
                Require(MathF.Abs(Quaternion.Dot(shaken.RotationIso, expected)) > 1f - 1e-6f, $"vue {view} : tangage de la secousse");
            }
            Require(shaken.FovDegrees == bare.FovDegrees, $"vue {view} : champ inchangé");
        }
    }

    private static void VerifyZeroIntensityIsIdentical()
    {
        Quaternion car = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.4f);
        CameraMotion motion = Run(1f, Rest + new Vector3(-10f, 4f, 20f), 0f);
        for (int view = 0; view < 3; view++)
        {
            CameraPose bare = PoseOf(view, default, car), off = PoseOf(view, motion.Current, car);
            Require(bare == off, $"intensité 0, vue {view} : pose différente de la pose sans secousse");
        }
    }

    // Hôte sans affichage, vitesse sans à-coup sur terrain plat : l'habitacle ne doit pas trembler (écart type < 1 mm).
    private static void VerifyHostStable()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-cammotion-"));
        Directory.CreateDirectory(userData);
        try
        {
            SteppedHost pace = new();
            DriverInputs[] script = new DriverInputs[20_000];
            for (int i = 0; i < script.Length; i++)
                script[i] = new DriverInputs { RequestedGear = 1, Throttle = i < 2000 ? .5f : 0f };
            GameHost host = GameHost.Create(new HostOptions
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Unreal),
                VehicleId = "2024_porsche_992_gt3_r",
                StageId = "sebring",
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(script),
            });
            try
            {
                using SteppedHost running = pace.Start(host);
                FrameView view = default;
                const double frame = 1d / 60d;
                int n = 0;
                double[] mean = new double[3], m2 = new double[3];
                for (int i = 0; i < 9 * 60; i++)
                {
                    host.Tick(frame, ref view);
                    pace.Advance(frame);
                    if (i < 4 * 60) continue; // 4 s de mise en route, puis 5 s mesurées
                    Vector3 o = host.Camera.Shake.CockpitOffsetIso;
                    n++;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double x = axis == 0 ? o.X : axis == 1 ? o.Y : o.Z, d = x - mean[axis];
                        mean[axis] += d / n;
                        m2[axis] += d * (x - mean[axis]);
                    }
                }
                for (int axis = 0; axis < 3; axis++)
                {
                    double sd = Math.Sqrt(m2[axis] / Math.Max(1, n - 1));
                    Require(sd < 0.001, $"hôte : écart type de la secousse d’habitacle axe {axis} = {sd * 1000:F3} mm (attendu < 1 mm)");
                }
            }
            finally { host.Dispose(); }
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
