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

    public static void AerodynamicLift()
    {
        float previous = 0f;
        foreach (float kmh in new[] { 150f, 200f, 250f, 300f })
        {
            WiperDynamics wiper = Run(6f, new Vector3(0f, 0f, kmh / 3.6f), new Vector3(0f, 8.7f, 0f));
            Require(wiper.LiftRad >= previous - 0.004f, $"le soulèvement doit croître avec la vitesse ({kmh} km/h : {wiper.LiftRad:F3} rad)");
            previous = wiper.LiftRad;
        }
        Require(previous is > 0.05f and < 0.35f, $"soulèvement à 300 km/h hors de 3°–20° : {previous * 57.3f:F1}°");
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
        // The body falls (free fall of the specific force) for 50 ms: the arm leaves the glass, then settles again.
        float peak = settled;
        for (int i = 0; i < 6; i++) { a.Step(Dt, new Vector3(0f, 0f, 40f), new Vector3(0f, -10f, 0f)); peak = MathF.Max(peak, a.LiftRad); }
        Require(peak > settled + 0.01f, $"un décrochage vertical doit soulever l’arme (pic {peak:F3}, repos {settled:F3})");
        for (int i = 0; i < 360; i++) a.Step(Dt, new Vector3(0f, 0f, 40f), new Vector3(0f, 8.7f, 0f));
        Require(MathF.Abs(a.LiftRad - settled) < 0.01f, "l’arme ne revient pas à sa position d’équilibre");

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
