using System.Numerics;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>Passive wiper: glass frame is +X right, +Y normal, +Z along the parked arm (air flows along +Z when moving forward).</summary>
internal static class WiperScenarios
{
    private const float Dt = 1f / 120f;
    private static readonly Vector3 RestForce = new(0f, 8.7f, 4.6f); // gravity on a 28° glass, plus 0.5 g of acceleration along it

    public static void ParkedAndStationary()
    {
        WiperDynamics wiper = Run(3f, Vector3.Zero, new Vector3(0f, 8.7f, 0f));
        Require(wiper.LiftRad == 0f && MathF.Abs(wiper.YawRad) < 1e-4f,
            $"essuie-glace à l’arrêt : lift {wiper.LiftRad}, lacet {wiper.YawRad}");
        wiper = Run(5f, new Vector3(0f, 0f, 20f), RestForce); // 72 km/h
        Require(wiper.LiftRad < 0.005f, $"l’essuie-glace ne doit pas se soulever à 72 km/h (lift {wiper.LiftRad:F4} rad)");
    }

    /// <summary>The blade never leaves the glass: top speed, hard braking and the worst sampled bumps only lighten its contact.</summary>
    public static void StaysOnGlass()
    {
        // Body specific force of a 3 g braking seen by a 28° windscreen (normal 0.47 forward, 0.88 up).
        Vector3 braking = new(0f, -5.2f, 30f);
        float previousLoad = 1f;
        foreach (float kmh in new[] { 0f, 150f, 200f, 250f, 300f, 340f })
            foreach (Vector3 force in new[] { new Vector3(0f, 8.7f, 0f), braking, new Vector3(0f, -60f, 0f) })
            {
                WiperDynamics wiper = new();
                float peak = 0f;
                for (int i = 0; i < 720; i++) { wiper.Step(Dt, new Vector3(0f, 0f, kmh / 3.6f), force); peak = MathF.Max(peak, wiper.LiftRad); }
                Require(peak == 0f && wiper.ContactLoadFraction > 0f,
                    $"l’essuie-glace décolle à {kmh} km/h (force normale {force.Y} m/s²) : {peak * 57.3f:F2}°, charge {wiper.ContactLoadFraction:F2}");
            }
        foreach (float kmh in new[] { 0f, 150f, 250f, 340f })
        {
            float load = Run(2f, new Vector3(0f, 0f, kmh / 3.6f), braking, new WiperSettings { BuffetAtReferencePressure = 0f }).ContactLoadFraction;
            Require(load <= previousLoad && load > .5f, $"la portance doit alléger le contact sans le rompre ({kmh} km/h : {load:F2})");
            previousLoad = load;
        }
    }

    public static void CrosswindAndLateralForce()
    {
        Vector3 level = new(0f, 8.7f, 0f);
        // Sideslip to the right: air comes from the right, the arm weathervanes toward -X.
        WiperDynamics slide = Run(4f, new Vector3(-6f, 0f, 60f), level);
        Require(slide.YawRad < -0.01f && slide.YawRad >= -0.17f, $"lacet sous dérapage : {slide.YawRad:F4} rad");
        // Without buffeting, which is not mirrored, the response is antisymmetric.
        WiperSettings calm = new() { BuffetAtReferencePressure = 0f };
        WiperDynamics right = Run(4f, new Vector3(-6f, 0f, 60f), level, calm);
        WiperDynamics left = Run(4f, new Vector3(6f, 0f, 60f), level, calm);
        Require(MathF.Abs(right.YawRad + left.YawRad) < 1e-4f && right.YawRad < 0f, "lacet non symétrique entre dérapage gauche et droit");
        // Lateral acceleration of the body to the right: the arm lags toward -X.
        WiperDynamics corner = Run(3f, new Vector3(0f, 0f, 30f), new Vector3(8f, 8.7f, 0f));
        Require(corner.YawRad < -0.005f, $"le lacet doit s’opposer à l’accélération latérale : {corner.YawRad:F4} rad");
    }

    public static void BumpAndDeterminism()
    {
        WiperDynamics a = Run(2f, new Vector3(0f, 0f, 40f), new Vector3(0f, 8.7f, 0f));
        float settled = a.LiftRad;
        // The body falls for 50 ms: the arm stays on the glass.
        for (int i = 0; i < 6; i++) { a.Step(Dt, new Vector3(0f, 0f, 40f), new Vector3(0f, -10f, 0f)); Require(a.LiftRad == 0f, "un décrochage vertical ne doit pas décoller le bras"); }
        for (int i = 0; i < 360; i++) a.Step(Dt, new Vector3(0f, 0f, 40f), new Vector3(0f, 8.7f, 0f));

        WiperDynamics b = Run(2f, new Vector3(0f, 0f, 40f), new Vector3(0f, 8.7f, 0f));
        Require(b.LiftRad == settled && b.YawRad == Run(2f, new Vector3(0f, 0f, 40f), new Vector3(0f, 8.7f, 0f)).YawRad,
            "le modèle d’essuie-glace doit être reproductible");

        WiperDynamics bad = Run(1f, new Vector3(0f, 0f, 70f), new Vector3(0f, 8.7f, 0f));
        bad.Step(Dt, new Vector3(float.NaN, 0f, 0f), Vector3.Zero);
        Require(bad.LiftRad == 0f && bad.YawRad == 0f, "une entrée non finie doit réinitialiser l’essuie-glace");
    }

    private static WiperDynamics Run(float seconds, Vector3 air, Vector3 force, WiperSettings? settings = null)
    {
        WiperDynamics wiper = new(settings);
        for (int i = 0; i < (int)(seconds / Dt); i++) wiper.Step(Dt, air, force);
        return wiper;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
