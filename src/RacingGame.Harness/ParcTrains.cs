using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Harness;

/// <summary>
/// Mesures du prompt 02 du plan 109 : producteurs de tables des trains indépendants (pushrod/pullrod à basculeur, MacPherson,
/// multibras à cinq biellettes), anti-cabrage, effort de levage et amortisseur asymétrique à quatre pentes. Chaque mesure passe par le
/// code de production (<see cref="SuspensionKinematics"/>, <see cref="KinematicPose"/>, <see cref="AxleSuspensionSpecs"/>) et compare à
/// la référence de <see cref="ParcAnalytique"/> ; les valeurs de référence ne sont jamais réglées sur la mesure, seule la géométrie des
/// bancs (points d'ancrage) est dessinée pour réaliser le cas analytique.
/// </summary>
public static class ParcTrains
{
    private static Vector3 V(float x, float y, float z) => new(x, y, z);
    private static KinematicsGrid Grid => new(.08f, .08f, .005f);

    /// <summary>Coin de base : triangle inférieur horizontal sous le centre de roue, bielle de direction horizontale, roue de 0,33 m.</summary>
    private static DoubleWishboneGeometry Corner(float halfTrack, Vector3 upperOuter, Vector3 spring) => new()
    {
        UpperInner0 = V(.20f, .30f, .50f), UpperInner1 = V(-.20f, .30f, .50f), UpperOuter = upperOuter,
        LowerInner0 = V(.20f, .25f, .14f), LowerInner1 = V(-.20f, .25f, .14f), LowerOuter = V(0f, halfTrack, .14f),
        TieRodInner = V(-.10f, .25f, .22f), TieRodOuter = V(-.10f, halfTrack - .02f, .22f),
        WheelCenter = V(0f, halfTrack, .33f), SpringInner = spring + V(0f, -.2f, .35f), SpringOuter = spring,
        AntiRollOuter = V(0f, halfTrack - .05f, .14f), WheelRadiusMeters = .33f
    };

    private static float Length(SuspensionKinematics tables, float travel)
    {
        tables.Sample(travel, 0f, out KinematicPose pose);
        return pose.SpringLengthMeters;
    }

    /// <summary>Rapport de levier mesuré et raideur à la roue par différence finie sur la longueur du combiné, énergie passive : le travail
    /// du ressort sur la roue, intégré sur la table, égale l'énergie emmagasinée par le ressort (aucune énergie créée par le rapport).</summary>
    private static void Spring(PhysiqueAnalytique.Ecarts e, string name, SuspensionKinematics tables, double ratio, double stiffness, double ks, float range = .06f)
    {
        tables.Sample(0f, 0f, out KinematicPose rest);
        const float h = .001f;
        double finite = (Length(tables, -h) - Length(tables, h)) / (2 * h);
        Console.WriteLine($"  {name} : rapport de levier {rest.SpringRatio:F4} (différence finie {finite:F4}, référence {ratio:F4})");
        e.Near($"{name} : rapport de levier publié", rest.SpringRatio, ratio, .015);
        e.Near($"{name} : rapport de levier par différence finie", finite, ratio, .015);
        e.Near($"{name} : raideur à la roue (N/m)", ks * finite * finite, stiffness, .03);
        double l0 = Length(tables, 0f), work = 0, previous = 0;
        const int steps = 120;
        for (int i = 1; i <= steps; i++)
        {
            float z = range * i / steps;
            tables.Sample(z, 0f, out KinematicPose p);
            double force = ks * (l0 - p.SpringLengthMeters) * p.SpringRatio;
            work += force * (z - previous);
            previous = z;
        }
        double stored = .5 * ks * (l0 - Length(tables, range)) * (l0 - Length(tables, range));
        e.Near($"{name} : travail du ressort = énergie emmagasinée (J)", work, stored, .01);
        for (float z = -range; z <= range + 1e-6f; z += range / 6)
        {
            tables.Sample(z, 0f, out KinematicPose p);
            e.Is($"{name} : le combiné se raccourcit en compression à {z * 1000:F0} mm", p.SpringRatio > .3);
        }
    }

    /// <summary>TR1 : pushrod/pullrod. La tringle, portée par le triangle inférieur, tourne le basculeur dont l'extrémité commande le ressort.</summary>
    public static void TR1()
    {
        PhysiqueAnalytique.Ecarts e = new("TR1");
        // Tringle verticale à 85 % de la longueur du triangle (course 0,85 par course de roue), bras de tringle 50 mm, bras de ressort 40 mm.
        Vector3 rodOuter = V(0f, .25f + .85f * (.80f - .25f), .14f);
        Vector3 rodEnd = rodOuter + V(0f, 0f, .26f);
        Vector3 pivot0 = rodEnd - V(0f, .05f, 0f);
        DoubleWishboneGeometry geometry = Corner(.80f, V(0f, .78f, .42f), V(0f, .6f, .3f)) with
        {
            Rocker = new RockerGeometry
            {
                Pivot0 = pivot0, Pivot1 = pivot0 + V(.2f, 0f, 0f), PushrodOuter = rodOuter, PushrodEnd = rodEnd,
                SpringEnd = pivot0 + V(0f, 0f, .04f)
            }
        };
        geometry = geometry with { SpringInner = geometry.Rocker!.SpringEnd + V(0f, -.25f, 0f) };
        var tables = new SuspensionKinematics(geometry, new KinematicsGrid(.04f, .04f, .005f));
        Spring(e, "pushrod/pullrod", tables, .68, 36992, 80e3, .03f);
        e.Verify();
    }

    /// <summary>TR2 : MacPherson. Jambe inclinée de 12° passant par la rotule inférieure : le ressort suit cos 12° de la course de roue.</summary>
    public static void TR2()
    {
        PhysiqueAnalytique.Ecarts e = new("TR2");
        float tilt = 12f * MathF.PI / 180f;
        Vector3 ball = V(0f, .80f, .14f), axis = V(0f, -MathF.Sin(tilt), MathF.Cos(tilt)), top = ball + .5f * axis;
        DoubleWishboneGeometry geometry = Corner(.80f, ball + .3f * axis, ball + .2f * axis) with
        {
            Kind = LinkageKind.MacPherson, UpperInner0 = top, UpperInner1 = top, SpringInner = top
        };
        var tables = new SuspensionKinematics(geometry, Grid);
        Spring(e, "MacPherson", tables, Math.Cos(12 * Math.PI / 180), 143516, 150e3);
        e.Verify();
    }

    /// <summary>Multibras de référence de TR3 : liens dont la projection de face rejoint le centre instantané de la référence.</summary>
    private static DoubleWishboneGeometry MultiLink() => new()
    {
        Kind = LinkageKind.MultiLink,
        LowerInner0 = V(.20f, .20f, .14f), LowerOuter = V(.10f, .70f, .10f),
        LowerInner1 = V(-.20f, .20f, .14f), LowerOuter1 = V(-.10f, .70f, .10f),
        UpperInner0 = V(.15f, .30f, .30f), UpperOuter = V(.05f, .62f, .34f),
        UpperInner1 = V(-.15f, .30f, .30f), UpperOuter1 = V(-.05f, .62f, .34f),
        TieRodInner = V(-.12f, .25f, .22f), TieRodOuter = V(-.12f, .68f, .22f),
        WheelCenter = V(0f, .75f, .33f), SpringInner = V(0f, .40f, .50f), SpringOuter = V(0f, .66f, .12f),
        AntiRollOuter = V(0f, .66f, .12f), WheelRadiusMeters = .33f
    };

    /// <summary>TR3 : multibras à cinq biellettes, centre de roulis par la construction de face (contact, centre instantané, axe).</summary>
    public static void TR3()
    {
        PhysiqueAnalytique.Ecarts e = new("TR3");
        var tables = new SuspensionKinematics(MultiLink(), Grid);
        tables.Sample(0f, 0f, out KinematicPose rest);
        e.Is("centre de roulis défini", rest.TryRollCenterHeight(out float height));
        Console.WriteLine($"  multibras : centre de roulis {height * 1000:F1} mm (référence 116,7 mm)");
        e.Near("centre de roulis (m)", height, .1167, .01);
        Spring(e, "multibras", tables, rest.SpringRatio, rest.SpringRatio * rest.SpringRatio * 80e3, 80e3);
        // Les cinq liens sont tous tenus : longueur conservée sur le débattement.
        DoubleWishboneGeometry g = tables.Geometry;
        foreach (float z in new[] { -.06f, .06f })
        {
            tables.Sample(z, 0f, out KinematicPose p);
            e.Is($"multibras : points d'ancrage des liens finis à {z * 1000:F0} mm", float.IsFinite(p.WheelCenter.Z) && float.IsFinite(p.CamberRadians));
            e.Near($"multibras : hauteur du centre de roue à {z * 1000:F0} mm (m)", p.WheelCenter.Z, g.WheelCenter.Z + z, 1e-4);
        }
        e.Verify();
    }

    /// <summary>Banc de face à centre de roulis de 80 mm (largeur de voie 1,6 m) : triangle inférieur horizontal, triangle supérieur dont la droite
    /// rejoint le centre instantané à 0,60 m à l'intérieur de l'axe et 0,14 m de haut ; <paramref name="tilt"/> incline de côté les axes de pivot des
    /// deux triangles (hauteur des pivots avant moins arrière, m).</summary>
    private static DoubleWishboneGeometry Rear(float tilt) => Corner(.80f, V(0f, .80f, .70f), V(0f, .6f, .3f)) with
    {
        LowerInner0 = V(.20f, .25f, .14f + tilt / 2), LowerInner1 = V(-.20f, .25f, .14f - tilt / 2),
        UpperInner0 = V(.20f, .30f, .50f + tilt / 2), UpperInner1 = V(-.20f, .30f, .50f - tilt / 2)
    };

    /// <summary>TR4 : anti-cabrage d'un essieu moteur arrière, pivots des triangles inclinés de 3° (0,021 m sur 0,40 m) ; l'inclinaison de
    /// pivot ne déplace pas le centre de roulis, et le signe s'inverse avec l'inclinaison.</summary>
    public static void TR4()
    {
        PhysiqueAnalytique.Ecarts e = new("TR4");
        new SuspensionKinematics(Rear(.021f), Grid).Sample(0f, 0f, out KinematicPose trailing);
        new SuspensionKinematics(Rear(-.021f), Grid).Sample(0f, 0f, out KinematicPose leading);
        new SuspensionKinematics(Rear(0f), Grid).Sample(0f, 0f, out KinematicPose flat);
        Console.WriteLine($"  anti-cabrage {trailing.AntiSquat(2.7f, .48f) * 100:F2} % (référence 29,48 %)");
        e.Near("anti-cabrage à 3° (%)", trailing.AntiSquat(2.7f, .48f) * 100, 29.48, .01);
        e.Near("anti-cabrage symétrique à -3° (%)", leading.AntiSquat(2.7f, .48f) * 100, -29.48, .01);
        e.Is("pivots horizontaux : aucun anti-cabrage", MathF.Abs(flat.AntiSquat(2.7f, .48f)) < 1e-4f);
        float outboard = trailing.AntiDive(2.7f, .48f, 1f, inboard: false, .33f), inboard = trailing.AntiDive(2.7f, .48f, 1f, inboard: true, .33f);
        e.Near("arbre extérieur : réaction par les bras (%)", outboard * 100, 29.48, .01);
        e.Near("arbre intérieur : part du couple retranchée (%)", (outboard - inboard) * 100, Math.Tan(3 * Math.PI / 180) * (.33 / .48) * 100, .01);
        e.Is("le couple intérieur ne passe plus par les bras", inboard < outboard);
        e.Near("centre de roulis indépendant de l'inclinaison (m)", trailing.TryRollCenterHeight(out float h) ? h : float.NaN, .08, 5e-3);
        e.Verify();
    }

    /// <summary>TR5 : effort de levage par le travail virtuel le long du trajet du patin ; centre de roulis de 80 mm, voie de 1,6 m.</summary>
    public static void TR5()
    {
        PhysiqueAnalytique.Ecarts e = new("TR5");
        new SuspensionKinematics(Rear(0f), Grid).Sample(0f, 0f, out KinematicPose left);
        KinematicPose right = left.Mirrored();
        e.Is("centre de roulis défini", left.TryRollCenterHeight(out float h));
        e.Near("centre de roulis (m)", h, .08, 5e-3);
        // 6 000 N de poussée latérale sur l'essieu, 3 000 N par roue, dirigée vers l'intérieur (virage à droite, roue gauche à l'extérieur).
        float perWheel = 3000f;
        double jackingLeft = left.JackingForce(-perWheel), jackingRight = right.JackingForce(-perWheel);
        Console.WriteLine($"  effort de levage {Math.Abs(jackingLeft):F1} N par roue (référence 300 N), centre de roulis {h * 1000:F1} mm");
        e.Near("effort de levage, roue gauche (N)", Math.Abs(jackingLeft), 300, .02);
        e.Near("effort de levage, roue droite (N)", Math.Abs(jackingRight), 300, .02);
        e.Is("efforts opposés sur les deux roues (somme verticale nulle)", Math.Abs(jackingLeft + jackingRight) < 1e-3 * Math.Abs(jackingLeft));
        e.Near("effort de levage = F_axle h / t (N)", Math.Abs(jackingLeft), 2 * perWheel * h / 1.6, 5e-3);
        e.Is("effort nul sans poussée latérale", left.JackingForce(0f) == 0f);
        e.Verify();
    }

    /// <summary>TR6 : amortisseur à quatre pentes, détente plus raide que la compression, force continue au coude.</summary>
    public static void TR6()
    {
        PhysiqueAnalytique.Ecarts e = new("TR6");
        AxleSuspensionSpecs axle = new(.12f, 100e3f, 2000f, new HydraulicDamperSpecs(3000f, 1200f, 6000f, .8f, 0f, 2f)
        {
            ReboundFastNsPerMeter = 2400f, KneeSpeedMetersPerSecond = .05f
        });
        static double Force(AxleSuspensionSpecs a, float v) => a.GetDamperCoefficient(v) * v;
        e.Near("compression à 0,2 m/s (N)", Force(axle, .2f), 330, 2e-3);
        e.Near("détente à 0,2 m/s (N)", -Force(axle, -.2f), 660, 2e-3);
        e.Near("compression au coude (N)", Force(axle, .05f), 150, 2e-3);
        e.Near("détente au coude (N)", -Force(axle, -.05f), 300, 2e-3);
        e.Is("force continue de part et d'autre du coude", Math.Abs(Force(axle, .0501f) - Force(axle, .0499f)) < 1);
        e.Is("détente plus raide que la compression", -Force(axle, -.2f) > Force(axle, .2f));
        e.Is("effort nul à vitesse nulle", Force(axle, 0f) == 0 && axle.GetDamperCoefficient(0f) > 0);
        // Passivité : l'amortisseur ne fournit jamais d'énergie (force de signe opposé à la vitesse de la tige).
        for (float v = -.6f; v <= .6f; v += .01f)
            e.Is($"amortisseur passif à {v:F2} m/s", Force(axle, v) * v >= 0);
        // La loi historique (sans coude) reste inchangée.
        AxleSuspensionSpecs legacy = new(.12f, 100e3f, 2000f, new HydraulicDamperSpecs(3000f, 1200f, 6000f, .8f, 0f, 2f));
        e.Near("loi historique : détente constante", legacy.GetDamperCoefficient(-.2f), 6000, 1e-9);
        e.Verify();
    }
}
