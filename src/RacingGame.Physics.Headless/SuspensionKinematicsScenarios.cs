using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Headless;

/// <summary>Pure kinematic solver of the double wishbone (plan 08, prompt 02): invariants of the linkage compared with analytic
/// constructions (parallelogram, static angles, planar steering trapezoid, instant centre, lever ratios), derivatives against
/// finite differences, continuity of the tables, no allocation when reading.</summary>
internal static class SuspensionKinematicsScenarios
{
    private const float Deg = MathF.PI / 180f;

    private static string F(double value, string format = "F3") => value.ToString(format, CultureInfo.InvariantCulture);
    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public static void Verify()
    {
        Parallelogram();
        StaticAngles();
        Steering();
        BumpSteerAndRollCenter();
        Levers();
        Derivatives();
        Tables();
        Allocation();
        Refusals();
    }

    // ---- geometries ----------------------------------------------------------------------------------------------

    /// <summary>Corner from its main points; the wheel centre, the coil-over (60 % of the lower arm) and the anti-roll link
    /// (90 %) are derived. <paramref name="lowerInner"/> and <paramref name="upperInner"/> carry the half-spacing in X.</summary>
    private static DoubleWishboneGeometry Make(Vector3 upperInner, Vector3 upperOuter, Vector3 lowerInner, Vector3 lowerOuter, Vector3 tieInner, Vector3 tieOuter)
    {
        Vector3 middle = new(0f, lowerInner.Y, lowerInner.Z);
        Vector3 spring = Vector3.Lerp(middle, lowerOuter, .6f);
        return new DoubleWishboneGeometry
        {
            UpperInner0 = upperInner, UpperInner1 = upperInner with { X = -upperInner.X }, UpperOuter = upperOuter,
            LowerInner0 = lowerInner, LowerInner1 = lowerInner with { X = -lowerInner.X }, LowerOuter = lowerOuter,
            TieRodInner = tieInner, TieRodOuter = tieOuter, WheelCenter = V(0f, .80f, .33f),
            SpringInner = spring + V(0f, 0f, .35f), SpringOuter = spring, AntiRollOuter = Vector3.Lerp(middle, lowerOuter, .9f), WheelRadiusMeters = .33f
        };
    }

    /// <summary>Parallel and equal arms (translation of the upright), the tie rod a third parallel arm: nothing rotates.</summary>
    private static DoubleWishboneGeometry Parallel()
    {
        Vector3 d = V(0f, -.04f, .28f), lowerOuter = V(0f, .78f, .15f), d2 = V(-.12f, 0f, .10f);
        return Make(V(.20f, .21f, .43f), lowerOuter + d, V(.20f, .25f, .15f), lowerOuter, V(0f, .25f, .15f) + d2, lowerOuter + d2);
    }

    /// <summary>Intersection of the lines (y1,z1)-(y2,z2) and (y3,z3)-(y4,z4) of the front view.</summary>
    private static (double Y, double Z) Intersect(Vector3 a1, Vector3 a2, Vector3 b1, Vector3 b2)
    {
        double d1y = a2.Y - a1.Y, d1z = a2.Z - a1.Z, d2y = b2.Y - b1.Y, d2z = b2.Z - b1.Z;
        double t = ((b1.Y - a1.Y) * d2z - (b1.Z - a1.Z) * d2y) / (d1y * d2z - d1z * d2y);
        return (a1.Y + t * d1y, a1.Z + t * d1z);
    }

    /// <summary>Planar linkage in the front view (pivot axes along X, kingpin in the YZ plane, KPI 8 deg). The tie rod lies
    /// in the plane X = -0.10: aligned on the front-view instant centre (no bump steer) or tilted.</summary>
    private static DoubleWishboneGeometry Planar(bool aligned)
    {
        Vector3 lower = V(0f, .78f, .14f), upper = lower + .28f * V(0f, -MathF.Sin(8f * Deg), MathF.Cos(8f * Deg));
        Vector3 upperInner = V(.15f, .30f, .50f), lowerInner = V(.20f, .25f, .12f), tieOuter = V(-.10f, .78f, .22f);
        Vector3 tieInner = V(-.10f, .25f, .40f);
        if (aligned)
        {
            (double iy, double iz) = Intersect(lowerInner, lower, upperInner, upper);
            Vector3 n = Vector3.Normalize(V(0f, (float)iy - tieOuter.Y, (float)iz - tieOuter.Z));
            tieInner = tieOuter - .55f * n;
        }
        return Make(upperInner, upper, lowerInner, lower, tieInner, tieOuter);
    }

    private static KinematicsGrid Grid(float rack = .06f) => new(RackLimitMeters: rack);

    // ---- scenarios -----------------------------------------------------------------------------------------------

    private static void Parallelogram()
    {
        var kinematics = new SuspensionKinematics(Parallel(), Grid(0f));
        Require(kinematics.RackNodes == 1 && kinematics.TravelNodes == 33, $"grille sans crémaillère : {kinematics.TravelNodes} x {kinematics.RackNodes}");
        kinematics.Sample(0f, 0f, out KinematicPose rest);
        Require(Vector3.Distance(rest.WheelCenter, V(0f, .80f, .33f)) < 1e-6f && Vector3.Distance(rest.WheelAxis, Vector3.UnitY) < 1e-6f,
            "la pose de repos doit retrouver le centre de roue et l'axe du manifeste");
        float maxCamber = 0f, maxToe = 0f, maxHeave = 0f, maxSwing = 0f;
        for (float z = kinematics.TravelMinMeters; z <= kinematics.TravelMaxMeters + 1e-6f; z += .005f)
        {
            kinematics.Sample(z, 0f, out KinematicPose p);
            maxCamber = MathF.Max(maxCamber, MathF.Abs(p.CamberRadians));
            maxToe = MathF.Max(maxToe, MathF.Abs(p.ToeInRadians));
            maxHeave = MathF.Max(maxHeave, MathF.Abs(p.WheelCenter.Z - .33f - z));
            maxSwing = MathF.Max(maxSwing, MathF.Abs(p.WheelCenter.Y - .80f));
        }
        Console.WriteLine($"  bras parallèles et égaux, ±80 mm : carrossage max {F(maxCamber / Deg, "F5")} deg, pincement max {F(maxToe / Deg, "F5")} deg, déport latéral du centre {F(maxSwing * 1000, "F2")} mm");
        Require(maxCamber < 2e-6f && maxToe < 2e-6f, $"bras parallèles et égaux : carrossage {maxCamber / Deg:F5} deg et pincement {maxToe / Deg:F5} deg doivent rester nuls");
        Require(maxHeave < 1e-6f, $"le débattement est la montée du centre de roue (écart {maxHeave:E1} m)");
        Require(maxSwing > .004f, "le centre de roue doit décrire l'arc des bras (déport latéral nul = cinématique inopérante)");

        // Contrast: converging arms give a camber gain; their instant centre is outboard of the wheel here, so the top leans outwards in bump.
        var converging = new SuspensionKinematics(Planar(aligned: true), Grid(0f));
        converging.Sample(.05f, 0f, out KinematicPose bump);
        converging.Sample(-.05f, 0f, out KinematicPose rebound);
        Console.WriteLine($"  triangles convergents : carrossage {F(bump.CamberRadians / Deg)} deg à +50 mm, {F(rebound.CamberRadians / Deg)} deg à -50 mm");
        Require(bump.CamberRadians > .02f && rebound.CamberRadians < -.02f, "des triangles convergents (centre instantané extérieur) doivent incliner le haut de la roue vers l'extérieur en compression");
    }

    private static void StaticAngles()
    {
        const float caster = 6f * Deg, kpi = 7.5f * Deg, length = .30f;
        Vector3 lower = V(.03f, .78f, .14f), k = Vector3.Normalize(V(-MathF.Tan(caster), -MathF.Tan(kpi), 1f));
        DoubleWishboneGeometry geometry = Make(V(.15f, .30f, .50f), lower + length * k, V(.20f, .25f, .12f), lower, V(-.10f, .25f, .22f), V(-.10f, .78f, .22f));
        var kinematics = new SuspensionKinematics(geometry, Grid(0f));
        kinematics.Sample(0f, 0f, out KinematicPose p);
        // Analytic construction from the points: the kingpin line z = 0 meets the ground at x = Lo.x + Lo.z tan(caster), y = Lo.y + Lo.z tan(KPI).
        float axisX = lower.X + lower.Z * MathF.Tan(caster), axisY = lower.Y + lower.Z * MathF.Tan(kpi);
        float scrub = .80f - axisY, trail = axisX - 0f;
        Console.WriteLine($"  statique : chasse {F(p.CasterRadians / Deg)} deg, inclinaison {F(p.KingpinInclinationRadians / Deg)} deg, déport {F(p.ScrubRadiusMeters * 1000, "F1")} mm, chasse au sol {F(p.MechanicalTrailMeters * 1000, "F1")} mm");
        Require(MathF.Abs(p.CasterRadians - caster) < 2e-6f, $"chasse retrouvée {p.CasterRadians / Deg:F4} deg au lieu de 6");
        Require(MathF.Abs(p.KingpinInclinationRadians - kpi) < 2e-6f, $"inclinaison de pivot retrouvée {p.KingpinInclinationRadians / Deg:F4} deg au lieu de 7,5");
        Require(MathF.Abs(p.ScrubRadiusMeters - scrub) < 2e-6f, $"déport {p.ScrubRadiusMeters * 1000:F3} mm au lieu de {scrub * 1000:F3}");
        Require(MathF.Abs(p.MechanicalTrailMeters - trail) < 2e-6f, $"chasse au sol {p.MechanicalTrailMeters * 1000:F3} mm au lieu de {trail * 1000:F3}");
        Require(MathF.Abs(p.CamberRadians) < 1e-6f && MathF.Abs(p.ToeInRadians) < 1e-6f, "axe de roue du manifeste : carrossage et pincement statiques nuls");

        // A rest axis with static camber and toe is carried through the solver.
        DoubleWishboneGeometry set = geometry with { WheelAxis = Vector3.Normalize(V(.01f, 1f, -.02f)) };
        new SuspensionKinematics(set, Grid(0f)).Sample(0f, 0f, out KinematicPose s);
        Require(MathF.Abs(s.CamberRadians - MathF.Asin(.02f / MathF.Sqrt(1.0005f))) < 2e-6f && s.ToeInRadians > 0f, "carrossage et pincement statiques du manifeste");
    }

    /// <summary>Independent planar solution of the steering trapezoid: yaw (counter-clockwise, rad) of the upright pivoting about
    /// K = (0, 0.78) whose tie-rod arm (length ra, angle phi towards the rear and the centreline) is pushed by the rack end.</summary>
    private static double PlanarYaw(double phi, double rack)
    {
        const double ra = .13, kx = 0, ky = .78, rx = -.10, ri = .25;
        double tx = kx - ra * Math.Cos(phi), ty = ky - ra * Math.Sin(phi);
        double length = Math.Sqrt((tx - rx) * (tx - rx) + (ty - ri) * (ty - ri));
        double F(double yaw)
        {
            double x = kx + (tx - kx) * Math.Cos(yaw) - (ty - ky) * Math.Sin(yaw), y = ky + (tx - kx) * Math.Sin(yaw) + (ty - ky) * Math.Cos(yaw);
            return Math.Sqrt((x - rx) * (x - rx) + (y - ri - rack) * (y - ri - rack)) - length;
        }
        double d = 0;
        for (int i = 0; i < 40; i++)
        {
            double f = F(d), slope = (F(d + 1e-7) - f) / 1e-7;
            d -= f / slope;
        }
        return d;
    }

    private static DoubleWishboneGeometry Trapezoid(float phi)
    {
        Vector3 lower = V(0f, .78f, .14f), upper = V(0f, .78f, .42f);
        return Make(V(.15f, .30f, .50f), upper, V(.20f, .25f, .12f), lower, V(-.10f, .25f, .14f), V(-.13f * MathF.Cos(phi), .78f - .13f * MathF.Sin(phi), .14f));
    }

    private static double Ackermann(SuspensionKinematics kinematics, float rack, out double inner, out double outer)
    {
        kinematics.Sample(0f, rack, out KinematicPose left);
        kinematics.Sample(0f, -rack, out KinematicPose right);
        inner = -left.ToeInRadians;
        outer = right.ToeInRadians; // yaw of the right wheel in the vehicle frame
        const double wheelbase = 2.46, track = 1.56;
        double perfectInner = Math.Atan(1 / (1 / Math.Tan(outer) - track / wheelbase));
        return (inner - outer) / (perfectInner - outer);
    }

    private static void Steering()
    {
        float[] angles = [0f, 17.6f * Deg];
        var shares = new double[angles.Length];
        for (int i = 0; i < angles.Length; i++)
        {
            float phi = angles[i];
            var kinematics = new SuspensionKinematics(Trapezoid(phi), Grid());
            double worst = 0;
            foreach (float rack in new[] { -.04f, -.02f, .015f, .03f })
            {
                KinematicPose p = kinematics.Solve(0f, rack);
                worst = Math.Max(worst, Math.Abs(-p.ToeInRadians - PlanarYaw(phi, rack)));
            }
            Require(worst < 3e-6, $"trapèze de direction (bras {phi / Deg:F1} deg) : écart au calcul plan indépendant {worst:E2} rad");
            shares[i] = Ackermann(kinematics, -.03f, out double inner, out double outer);
            Console.WriteLine($"  Ackermann issu de la biellette (bras {F(phi / Deg, "F1")} deg, crémaillère -30 mm) : roue intérieure {F(inner / Deg)} deg, extérieure {F(outer / Deg)} deg, taux {F(shares[i] * 100, "F0")} %");
            Require(inner > 0 && outer > 0 && (i == 0 || inner > outer), "en virage à gauche, les deux roues braquent à gauche, la roue intérieure davantage avec des bras inclinés");
        }
        Require(shares[0] < .25, $"bras parallèles à l'axe : Ackermann {shares[0] * 100:F0} % attendu faible");
        Require(shares[1] > shares[0] + .4, $"bras dirigés vers l'essieu arrière : Ackermann {shares[1] * 100:F0} % attendu nettement plus élevé");
    }

    private static void BumpSteerAndRollCenter()
    {
        var aligned = new SuspensionKinematics(Planar(aligned: true), Grid());
        var tilted = new SuspensionKinematics(Planar(aligned: false), Grid());
        KinematicPose a = aligned.Solve(0f, 0f), t = tilted.Solve(0f, 0f);
        // toe rate = -wz for a wheel axis along +Y
        float alignedRate = -a.RotationPerTravel.Z, tiltedRate = -t.RotationPerTravel.Z;
        float alignedToe = MathF.Max(MathF.Abs(aligned.Solve(.04f, 0f).ToeInRadians), MathF.Abs(aligned.Solve(-.04f, 0f).ToeInRadians));
        float tiltedToe = MathF.Max(MathF.Abs(tilted.Solve(.04f, 0f).ToeInRadians), MathF.Abs(tilted.Solve(-.04f, 0f).ToeInRadians));
        Console.WriteLine($"  braquage induit : biellette alignée {F(alignedRate / Deg * .001f, "F5")} deg/mm (±40 mm : {F(alignedToe / Deg, "F4")} deg), biellette inclinée {F(tiltedRate / Deg * .001f, "F4")} deg/mm (±40 mm : {F(tiltedToe / Deg, "F3")} deg)");
        Require(MathF.Abs(alignedRate) < 1e-6f, $"biellette alignée sur le centre instantané : braquage induit {alignedRate:E2} rad/m attendu nul");
        Require(alignedToe < .2f * tiltedToe, $"braquage induit à ±40 mm {alignedToe / Deg:F4} deg attendu du second ordre (inclinée : {tiltedToe / Deg:F4} deg)");
        Require(MathF.Abs(tiltedRate) > 1e-2f && tiltedToe > 5e-4f, $"biellette inclinée : braquage induit {tiltedRate:E2} rad/m attendu mesurable");

        foreach (float travel in new[] { 0f, .03f, -.03f })
        {
            KinematicPose p = aligned.Solve(travel, 0f);
            Vector3 innerUpper = V(0f, .30f, .50f), innerLower = V(0f, .25f, .12f);
            (double iy, double iz) = Intersect(innerLower, p.LowerBallJoint, innerUpper, p.UpperBallJoint);
            double t0 = -p.Contact.Y / (iy - p.Contact.Y);
            double expected = p.Contact.Z + t0 * (iz - p.Contact.Z);
            bool found = p.TryFrontViewInstantCenter(out float y, out float z), foundRoll = p.TryRollCenterHeight(out float height);
            Require(found && foundRoll, "centre instantané introuvable");
            double tolerance = travel == 0f ? 2e-5 : 2e-3;
            Console.WriteLine($"  centre de roulis à {F(travel * 1000, "F0")} mm : {F(height * 1000, "F2")} mm (construction classique {F(expected * 1000, "F2")} mm), centre instantané ({F(y)}, {F(z)}) m contre ({F(iy)}, {F(iz)})");
            Require(Math.Abs(y - iy) < tolerance * 10 && Math.Abs(z - iz) < tolerance * 10, $"centre instantané ({y:F4}, {z:F4}) au lieu de ({iy:F4}, {iz:F4})");
            Require(Math.Abs(height - expected) < tolerance, $"centre de roulis {height:F5} m au lieu de {expected:F5} m (travail {travel * 1000:F0} mm)");
        }
        Require(!new SuspensionKinematics(Parallel(), Grid(0f)).Solve(.02f, 0f).TryRollCenterHeight(out _), "bras parallèles : centre de roulis à l'infini attendu (aucune intersection)");
    }

    private static void Levers()
    {
        var kinematics = new SuspensionKinematics(Parallel(), Grid(0f));
        kinematics.Sample(0f, 0f, out KinematicPose p);
        // Horizontal lower arm, vertical coil-over at 60 % and anti-roll link at 90 % of the arm: the ratios are the fractions.
        Console.WriteLine($"  rapports de levier (bras horizontal) : ressort {F(p.SpringRatio, "F5")}, barre {F(p.AntiRollRatio, "F5")}, longueur du combiné {F(p.SpringLengthMeters, "F4")} m");
        Require(MathF.Abs(p.SpringRatio - .6f) < 2e-5f && MathF.Abs(p.DamperRatio - .6f) < 2e-5f, $"rapport du combiné {p.SpringRatio:F5} au lieu de 0,6");
        Require(MathF.Abs(p.AntiRollRatio - .9f) < 2e-5f, $"rapport de la barre {p.AntiRollRatio:F5} au lieu de 0,9");
        Require(MathF.Abs(p.SpringLengthMeters - .35f) < 1e-5f, $"longueur du combiné {p.SpringLengthMeters:F5} au lieu de 0,35 m");
        for (float z = -.07f; z <= .071f; z += .02f)
        {
            float step = 1e-4f;
            KinematicPose hi = kinematics.Solve(z + step, 0f), lo = kinematics.Solve(z - step, 0f), mid = kinematics.Solve(z, 0f);
            float finite = -(hi.SpringLengthMeters - lo.SpringLengthMeters) / (2f * step);
            Require(MathF.Abs(finite - mid.SpringRatio) < 5e-4f, $"rapport du combiné {mid.SpringRatio:F5} contre différence finie {finite:F5} (débattement {z * 1000:F0} mm)");
        }
    }

    /// <summary>Implicit-differentiation rates against central finite differences of the direct solution.</summary>
    private static void Derivatives()
    {
        var kinematics = new SuspensionKinematics(Planar(aligned: false), Grid());
        const float h = 1e-4f;
        double worst = 0;
        foreach ((float z, float s) in new[] { (0f, 0f), (.03f, .02f), (-.04f, -.03f), (.06f, -.01f) })
        {
            KinematicPose p = kinematics.Solve(z, s);
            KinematicPose zp = kinematics.Solve(z + h, s), zm = kinematics.Solve(z - h, s), sp = kinematics.Solve(z, s + h), sm = kinematics.Solve(z, s - h);
            Compare("centre/débattement", p.WheelCenterPerTravel, (zp.WheelCenter - zm.WheelCenter) / (2 * h));
            Compare("centre/crémaillère", p.WheelCenterPerRack, (sp.WheelCenter - sm.WheelCenter) / (2 * h));
            Compare("contact/débattement", p.ContactPerTravel, (zp.Contact - zm.Contact) / (2 * h));
            Compare("contact/crémaillère", p.ContactPerRack, (sp.Contact - sm.Contact) / (2 * h));
            Compare("axe/débattement", Vector3.Cross(p.RotationPerTravel, p.WheelAxis), (zp.WheelAxis - zm.WheelAxis) / (2 * h));
            Compare("axe/crémaillère", Vector3.Cross(p.RotationPerRack, p.WheelAxis), (sp.WheelAxis - sm.WheelAxis) / (2 * h));
        }
        Console.WriteLine($"  dérivées analytiques contre différences finies : écart maximal {F(worst, "E2")}");

        void Compare(string name, Vector3 analytic, Vector3 numeric)
        {
            double error = Vector3.Distance(analytic, numeric);
            worst = Math.Max(worst, error);
            Require(error < 2e-3, $"dérivée {name} : {analytic} contre {numeric}");
        }
    }

    private static void Tables()
    {
        DoubleWishboneGeometry geometry = Planar(aligned: true);
        var kinematics = new SuspensionKinematics(geometry, Grid());
        Require(kinematics.TravelNodes == 33 && kinematics.RackNodes == 25 && MathF.Abs(kinematics.TravelMinMeters + .08f) < 1e-6f && MathF.Abs(kinematics.RackLimitMeters - .06f) < 1e-6f,
            $"grille {kinematics.TravelNodes} x {kinematics.RackNodes}");
        kinematics.Sample(0f, 0f, out KinematicPose rest);
        Require(Vector3.Distance(rest.WheelCenter, geometry.WheelCenter) < 1e-6f && Vector3.Distance(rest.WheelAxis, Vector3.UnitY) < 1e-6f,
            "la pose de repos des tables doit retrouver le manifeste");

        // Interpolation error against the direct solution at pseudo-random points.
        uint seed = 12345;
        float Next() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
        double worstCenter = 0, worstAxis = 0, worstSpring = 0;
        for (int i = 0; i < 300; i++)
        {
            float z = (Next() * 2f - 1f) * .08f, s = (Next() * 2f - 1f) * .06f;
            kinematics.Sample(z, s, out KinematicPose sampled);
            KinematicPose exact = kinematics.Solve(z, s);
            worstCenter = Math.Max(worstCenter, Vector3.Distance(sampled.WheelCenter, exact.WheelCenter));
            worstAxis = Math.Max(worstAxis, Vector3.Distance(sampled.WheelAxis, exact.WheelAxis));
            worstSpring = Math.Max(worstSpring, Math.Abs(sampled.SpringRatio - exact.SpringRatio));
            Require(MathF.Abs(sampled.WheelAxis.Length() - 1f) < 1e-5f, "l'axe de roue interpolé doit rester unitaire");
        }
        Console.WriteLine($"  tables 33 x 25 : erreur d'interpolation max centre {F(worstCenter * 1000, "F4")} mm, axe {F(worstAxis, "E2")} rad, rapport de ressort {F(worstSpring, "E2")}");
        Require(worstCenter < 1e-4 && worstAxis < 1e-3 && worstSpring < 2e-3, "erreur d'interpolation des tables hors tolérance");

        // Continuity: no kink along the travel and the rack (second differences of a piecewise-linear table stay at node curvature).
        double kink = 0;
        const float eps = 5e-4f;
        for (int line = 0; line < 2; line++)
        for (float u = -.079f; u < .079f; u += eps)
        {
            Vector3 p0 = Probe(line, u - eps), p1 = Probe(line, u), p2 = Probe(line, u + eps);
            kink = Math.Max(kink, (p0 - 2f * p1 + p2).Length());
        }
        Console.WriteLine($"  continuité : plus grande variation de pente entre points à 0,5 mm {F(kink, "E2")} m");
        Require(kink < 1e-4, $"discontinuité des tables ({kink:E2})");

        // Table derivatives agree with the finite differences of the table itself.
        double worstRate = 0;
        for (float z = -.07f; z <= .07f; z += .0175f)
        {
            kinematics.Sample(z, .017f, out KinematicPose p);
            kinematics.Sample(z + .0025f, .017f, out KinematicPose hi);
            kinematics.Sample(z - .0025f, .017f, out KinematicPose lo);
            worstRate = Math.Max(worstRate, Vector3.Distance(p.WheelCenterPerTravel, (hi.WheelCenter - lo.WheelCenter) / .005f));
        }
        Require(worstRate < 1e-2, $"dérivée tabulée contre différence finie de la table : {worstRate:E2}");

        // Determinism: a second build gives the same tables to the bit; edges are clamped.
        var again = new SuspensionKinematics(geometry, Grid());
        for (int i = 0; i < 50; i++)
        {
            float z = (Next() * 2f - 1f) * .1f, s = (Next() * 2f - 1f) * .08f;
            kinematics.Sample(z, s, out KinematicPose x);
            again.Sample(z, s, out KinematicPose y);
            Require(x.WheelCenter == y.WheelCenter && x.WheelAxis == y.WheelAxis && x.SpringRatio == y.SpringRatio, "deux constructions donnent des tables différentes");
        }
        kinematics.Sample(1f, 1f, out KinematicPose clampedHigh);
        kinematics.Sample(.08f, .06f, out KinematicPose edge);
        Require(clampedHigh.WheelCenter == edge.WheelCenter, "les arguments hors table doivent être bornés au bord");

        Vector3 Probe(int line, float u)
        {
            kinematics.Sample(line == 0 ? u : .01f, line == 0 ? .013f : u * .75f, out KinematicPose p);
            return p.WheelCenter + p.WheelAxis * .1f;
        }
    }

    private static void Allocation()
    {
        var kinematics = new SuspensionKinematics(Planar(aligned: true), Grid());
        float sink = 0f;
        for (int i = 0; i < 1000; i++) sink += Read(kinematics, i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200000; i++) sink += Read(kinematics, i);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(sink != 0f, "lecture optimisée à vide");
        Require(bytes == 0, $"la lecture des tables a alloué {bytes} octets en 200 000 appels");
        Console.WriteLine("  lecture des tables : 0 octet alloué sur 200 000 appels");
    }

    private static float Read(SuspensionKinematics kinematics, int i)
    {
        kinematics.Sample(((i % 97) - 48) * .0016f, ((i % 53) - 26) * .0023f, out KinematicPose p);
        p.TryRollCenterHeight(out float height);
        return p.CamberRadians + p.ToeInRadians + p.CasterRadians + p.ScrubRadiusMeters + p.SpringRatio + p.DamperRatio + p.AntiRollRatio + (float.IsNaN(height) ? 0f : height) + p.Mirrored().WheelCenter.Y;
    }

    private static void Refusals()
    {
        DoubleWishboneGeometry good = Planar(aligned: true);
        Throws<ArgumentException>("point non fini", () => new SuspensionKinematics(good with { WheelCenter = V(float.NaN, 0f, 0f) }, Grid()));
        Throws<ArgumentException>("pivots confondus", () => new SuspensionKinematics(good with { LowerInner1 = good.LowerInner0 }, Grid()));
        Throws<ArgumentException>("rotule sur l'axe de pivot", () => new SuspensionKinematics(good with { UpperOuter = V(0f, .30f, .50f) }, Grid()));
        Throws<ArgumentException>("rayon de roue nul", () => new SuspensionKinematics(good with { WheelRadiusMeters = 0f }, Grid()));
        Throws<ArgumentException>("pas de débattement nul", () => new SuspensionKinematics(good, new KinematicsGrid(TravelStepMeters: 0f)));
        Throws<ArgumentException>("butée de crémaillère négative", () => new SuspensionKinematics(good, Grid(-.01f)));
        Throws<InvalidOperationException>("crémaillère hors d'atteinte de la biellette", () => new SuspensionKinematics(good, new KinematicsGrid(RackLimitMeters: .3f, RackStepMeters: .01f)));
    }

    private static void Throws<T>(string what, Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"{what} : une exception {typeof(T).Name} était attendue");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
