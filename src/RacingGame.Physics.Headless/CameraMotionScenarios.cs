using System.Numerics;
using RacingGame.Frontend;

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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
