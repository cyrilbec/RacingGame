using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Suspension;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du prompt 11 du plan 109 : trains liés. L'essieu semi-rigide (poutre de torsion, deux coordonnées de roue) et le pont rigide
/// (pompage et roulis d'essieu, masse et inertie d'essieu, guidage Panhard, Watt ou quatre barres) passent par <see cref="LinkedAxle"/>
/// et sa configuration (<see cref="LinkedAxleConfiguration"/>) ; les références restent celles de <see cref="ParcAnalytique"/>.
/// </summary>
public static class ParcLies
{
    private static LinkedAxle Beam(float maxTwist = .025f) => new(new LinkedAxleConfiguration
    {
        Kind = "semiRigid", TrackMeters = 1.5f, TorsionStiffnessNmPerRad = 45000f, MaxTwistMeters = maxTwist
    }.ToSpec());

    private static LinkedAxle Panhard() => new(new LinkedAxleConfiguration
    {
        Kind = "rigid", TrackMeters = 1.5f, AxleMassKg = 90f, AxleRollInertiaKgM2 = 40f, Guidance = "panhard",
        AxleEndHeightMeters = .28f, BodyEndHeightMeters = .34f, RodLengthMeters = 1.2f
    }.ToSpec());

    /// <summary>K2 : effort de torsion par roue, signes, symétrie, énergie passive et absence d'historique ; barres de couplage conservées.</summary>
    public static void K2()
    {
        PhysiqueAnalytique.Ecarts e = new("K2");
        LinkedAxle beam = Beam();
        e.Near("effort roue gauche, gauche comprimée de 10 mm (N)", beam.TorsionForce(.010f, 0f), 200, 1e-5);
        e.Near("effort roue droite, sens opposé (N)", beam.TorsionForce(0f, .010f), -200, 1e-5);
        e.Is("somme des efforts nulle (poutre libre en pompage)", beam.TorsionForce(.010f, 0f) + beam.TorsionForce(0f, .010f) == 0f);
        e.Is("effort nul à débattements égaux, quel que soit le pompage", beam.TorsionForce(.03f, .03f) == 0f && beam.TorsionForce(-.02f, -.02f) == 0f);
        e.Is("symétrie gauche/droite : l'échange des roues inverse l'effort", beam.TorsionForce(.007f, -.004f) == -beam.TorsionForce(-.004f, .007f));
        e.Near("raideur tangente par roue (N/m)", beam.TorsionTangent, 45000 / 2.25, 1e-6);
        // Énergie passive et sans historique : torsion progressive puis retour, l'énergie stockée suit l'état seul et revient à zéro.
        double work = 0, previousDifference = 0;
        for (int i = 1; i <= 400; i++)
        {
            float difference = .02f * MathF.Sin(i * MathF.PI / 200f);
            float mid = .5f * (difference + (float)previousDifference);
            // travail des deux roues sur la poutre : F_G dq_G + F_D dq_D avec q_G = d/2, q_D = -d/2
            work += beam.TorsionForce(mid / 2, -mid / 2) * ((difference - previousDifference) / 2) * 2;
            previousDifference = difference;
        }
        e.Is($"travail sur un cycle fermé nul, sans hystérésis ({work:G3} J)", Math.Abs(work) < 1e-3);
        e.Near("énergie à 20 mm de torsion (J)", beam.TorsionEnergy(.010f, -.010f), .5 * 45000 * (.02 / 1.5) * (.02 / 1.5), 1e-6);
        e.Is("énergie nulle à débattements égaux", beam.TorsionEnergy(.02f, .02f) == 0.0);
        Console.WriteLine($"  poutre : {beam.TorsionForce(.010f, 0f):F2} N par roue pour 10 mm de différence, énergie à 20 mm {beam.TorsionEnergy(.010f, -.010f):F4} J");
        e.Verify();
    }

    /// <summary>K3 : pont rigide, Panhard incliné (centre de roulis, déplacement latéral signé), Watt et quatre barres, 2×2 de masse d'essieu.</summary>
    public static void K3()
    {
        PhysiqueAnalytique.Ecarts e = new("K3");
        LinkedAxle axle = Panhard();
        e.Near("centre de roulis du Panhard (m)", axle.RollCenterHeightMeters, .31, 1e-6);
        float shift = (axle.LateralShiftMeters(-.05f) - axle.LateralShiftMeters(.05f)) / 2;
        e.Near("déplacement latéral par ±50 mm de pompage (mm)", shift * 1e3, 2.5, 3e-3);
        e.Is("signe : la compression rapproche l'essieu du côté de la caisse, la détente l'écarte",
            axle.LateralShiftMeters(.05f) < 0 && axle.LateralShiftMeters(-.05f) > 0 && axle.LateralShiftMeters(0f) == 0f);
        Console.WriteLine($"  Panhard : centre de roulis {axle.RollCenterHeightMeters * 1000:F1} mm, déplacement latéral {shift * 1e6:F0} µm par ±50 mm");
        foreach (string guidance in new[] { "watt", "fourBar" })
        {
            LinkedAxle symmetric = new(new LinkedAxleConfiguration
            {
                Kind = "rigid", AxleMassKg = 90f, AxleRollInertiaKgM2 = 40f, Guidance = guidance, BodyEndHeightMeters = .33f
            }.ToSpec());
            e.Near($"{guidance} : centre de roulis au pivot (m)", symmetric.RollCenterHeightMeters, .33, 1e-6);
            e.Is($"{guidance} : aucun déplacement latéral au pompage", symmetric.LateralShiftMeters(.05f) == 0f && symmetric.LateralShiftMeters(-.05f) == 0f);
        }
        // Matrice de masse 2x2 en coordonnées de roue : M^-1 M = I, pompage pur ne met pas le roulis en mouvement.
        (float d, float o) = axle.InverseMass();
        const double m = 90, inertia = 40, t2 = 2.25;
        double a = m / 4 + inertia / t2, b = m / 4 - inertia / t2;
        e.Near("M^-1 M, terme diagonal", d * a + o * b, 1, 1e-5);
        e.Is("M^-1 M, terme hors diagonale nul", Math.Abs(d * b + o * a) < 1e-6);
        e.Near("pompage pur : accélération de pompage = effort total / masse (m/s²)", (d + o) * 100f, 200 / m, 1e-5);
        (float heave, float roll) = axle.ToAxleCoordinates(.02f, .02f);
        e.Is("débattements égaux : pompage pur", heave == .02f && roll == 0f);
        (_, float rollOpposite) = axle.ToAxleCoordinates(.01f, -.01f);
        e.Near("débattements opposés : roulis = différence / voie (rad)", rollOpposite, .02 / 1.5, 1e-6);
        e.Verify();
    }

    /// <summary>KL1 : butée de torsion par impulsion, moyenne (pompage) conservée, symétrique, sans effet sous le maximum.</summary>
    public static void KL1()
    {
        PhysiqueAnalytique.Ecarts e = new("KL1");
        LinkedAxle beam = Beam();
        float left = .0325f, right = -.0075f;
        bool acted = beam.LimitTwist(ref left, ref right);
        e.Is("la butée agit à 40 mm de différence", acted);
        e.Near("différence ramenée à 25 mm (mm)", (left - right) * 1e3, 25, 1e-4);
        e.Near("pompage conservé (mm)", (left + right) / 2 * 1e3, 12.5, 1e-4);
        left = -.0075f; right = .0325f;
        beam.LimitTwist(ref left, ref right);
        e.Near("différence de −40 mm ramenée à −25 mm (mm)", (left - right) * 1e3, -25, 1e-4);
        left = .010f; right = 0f;
        e.Is("10 mm de différence conservés", !beam.LimitTwist(ref left, ref right) && left == .010f && right == 0f);
        float a = .02f, b = .02f;
        e.Is("sans butée déclarée, aucune limite", !Beam(0f).LimitTwist(ref a, ref b) && !Beam(0f).LimitTwist(ref left, ref right));
        e.Verify();
    }
}
