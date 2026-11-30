using System.Numerics;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>Driver head motion in the vehicle model axes: +X right, +Y up, +Z backwards.</summary>
internal static class DriverBodyScenarios
{
    private const float Dt = 1f / 120f;
    private static readonly Vector3 Rest = new(0f, DriverBodyDynamics.Gravity, 0f);

    public static void RestAndDirections()
    {
        DriverBodyDynamics rest = Settle(3f, Rest);
        Require(rest.HeadOffsetMeters.Length() < 1e-5f, "la tête ne doit pas bouger sur sol plat à vitesse constante");

        // Braking at 1.5 g: the car decelerates, the specific force points backwards (+Z) and the head goes forward (-Z), dipping.
        DriverBodyDynamics braking = Settle(2f, Rest + new Vector3(0f, 0f, 14.7f));
        Require(braking.HeadOffsetMeters.Z is < -0.02f and > -0.10f && braking.HeadAnglesRad.X > 0f,
            $"freinage : la tête doit avancer de 2 à 10 cm en piquant ({braking.HeadOffsetMeters.Z * 100:F1} cm)");
        // Acceleration: the head goes back.
        Require(Settle(2f, Rest + new Vector3(0f, 0f, -8f)).HeadOffsetMeters.Z > 0.01f, "accélération : la tête doit reculer");
        // Left-hand corner at 1.5 g: the specific force points left (-X), the head goes right (outwards) and leans left, into the corner.
        DriverBodyDynamics corner = Settle(2f, Rest + new Vector3(-14.7f, 0f, 0f));
        Require(corner.HeadOffsetMeters.X > 0.02f && corner.HeadAnglesRad.Z > 0f,
            $"virage à gauche : la tête doit partir vers l’extérieur ({corner.HeadOffsetMeters.X * 100:F1} cm)");
        Require(MathF.Abs(corner.TorsoOffsetMeters.X - 0.6f * corner.HeadOffsetMeters.X) < 1e-6f, "le buste doit suivre 60 % de la tête");
    }

    public static void BumpLimitAndSafety()
    {
        DriverBodyDynamics body = Settle(1f, Rest);
        float peak = 0f;
        for (int i = 0; i < 24; i++)
        {
            body.Step(Dt, Rest + new Vector3(0f, i < 6 ? 30f : 0f, 0f)); // 0.05 s of 3 g bump
            peak = MathF.Max(peak, MathF.Abs(body.HeadOffsetMeters.Y));
        }
        Require(peak > 0.002f, $"un choc vertical doit déplacer la tête ({peak * 1000:F1} mm)");
        for (int i = 0; i < 480; i++) body.Step(Dt, Rest);
        Require(body.HeadOffsetMeters.Length() < 1e-3f, "la tête doit revenir au repos après le choc");

        DriverBodyDynamics extreme = Settle(3f, Rest + new Vector3(500f, 500f, 500f));
        Require(extreme.HeadOffsetMeters.X <= 0.1201f && MathF.Abs(extreme.HeadOffsetMeters.Z) <= 0.1201f,
            "le déplacement de la tête doit être borné à 12 cm");
        Require(Settle(2f, Rest + new Vector3(-14.7f, 0f, 0f)).HeadOffsetMeters == Settle(2f, Rest + new Vector3(-14.7f, 0f, 0f)).HeadOffsetMeters,
            "le modèle doit être reproductible");
        extreme.Step(Dt, new Vector3(float.NaN, 0f, 0f));
        Require(extreme.HeadOffsetMeters == Vector3.Zero, "une entrée non finie doit réinitialiser la tête");
    }

    public static void WindowNetSway()
    {
        WindowNetDynamics rest = SettleNet(3f, Rest);
        Require(rest.CenterOffsetMeters.Length() < 1e-5f && MathF.Abs(rest.Ripple) < 1e-5f, "le filet ne doit pas bouger sur sol plat à vitesse constante");

        // Left-hand corner at 1.5 g: the force points left, the net swings to the right (outwards), within its 2 cm stop.
        WindowNetDynamics corner = SettleNet(2f, Rest + new Vector3(-14.7f, 0f, 0f));
        Require(corner.CenterOffsetMeters.X is > 0.005f and <= 0.009f,$"virage : le filet doit gonfler vers l’extérieur ({corner.CenterOffsetMeters.X * 100:F1} cm)");

        // After the corner it keeps swinging: the lightly damped net overshoots the rest position.
        WindowNetDynamics net = SettleNet(2f, Rest + new Vector3(-14.7f, 0f, 0f));
        float minimum = float.MaxValue;
        for (int i = 0; i < 240; i++)
        {
            net.Step(Dt, Rest);
            minimum = MathF.Min(minimum, net.CenterOffsetMeters.X);
        }
        Require(minimum < -0.001f, $"le filet doit osciller après le virage ({minimum * 1000:F1} mm)");
        for (int i = 0; i < 1200; i++) net.Step(Dt, Rest);
        Require(net.CenterOffsetMeters.Length() < 1e-3f, "le filet doit revenir au repos");

        // A kerb strike sets a ripple off that dies out.
        WindowNetDynamics bump = SettleNet(1f, Rest);
        float ripple = 0f;
        for (int i = 0; i < 24; i++)
        {
            bump.Step(Dt, Rest + new Vector3(0f, i < 3 ? 40f : 0f, 0f));
            ripple = MathF.Max(ripple, MathF.Abs(bump.Ripple));
        }
        Require(ripple > 0.0005f && ripple <= 0.0061f, $"un choc doit faire onduler le filet ({ripple * 1000:F1} mm)");
        for (int i = 0; i < 600; i++) bump.Step(Dt, Rest);
        Require(MathF.Abs(bump.Ripple) < 1e-3f, "l’ondulation doit s’éteindre");

        WindowNetDynamics extreme = SettleNet(3f, Rest + new Vector3(500f, 500f, 500f));
        Require(MathF.Abs(extreme.CenterOffsetMeters.X) <= 0.0201f && MathF.Abs(extreme.CenterOffsetMeters.Z) <= 0.0201f, "le filet doit être borné à 2 cm");
        extreme.Step(Dt, new Vector3(float.NaN, 0f, 0f));
        Require(extreme.CenterOffsetMeters == Vector3.Zero && extreme.Ripple == 0f, "une entrée non finie doit réinitialiser le filet");
    }

    private static WindowNetDynamics SettleNet(float seconds, Vector3 force)
    {
        WindowNetDynamics net = new();
        for (int i = 0; i < (int)(seconds / Dt); i++) net.Step(Dt, force);
        return net;
    }

    private static DriverBodyDynamics Settle(float seconds, Vector3 force)
    {
        DriverBodyDynamics body = new();
        for (int i = 0; i < (int)(seconds / Dt); i++) body.Step(Dt, force);
        return body;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
