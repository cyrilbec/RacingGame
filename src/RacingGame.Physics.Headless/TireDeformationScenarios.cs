using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class TireDeformationScenarios
{
    private const int Frequency = 400;
    private const float Dt = 1f / Frequency;

    /// <summary>Pure brush producer: contact rules, proportionality, bounds, sign of the ground inclination, NaN safety.</summary>
    public static void BrushEstimator()
    {
        Vector3 up = Vector3.UnitZ, left = Vector3.UnitY;
        BrushDeformationInput Base() => new(true, 4000f, 0f, 0f, 400000f, 400000f, .012f, up, left);

        Require(BrushTireDeformation.Estimate(Base() with { InContact = false }).Equals(default(TireDeformation)),
            "sans contact, la déformation doit être nulle");
        Require(BrushTireDeformation.Estimate(Base() with { NormalLoadNewtons = 0f }).Equals(default(TireDeformation)),
            "sans charge normale, la déformation doit être nulle");
        TireDeformation rest = BrushTireDeformation.Estimate(Base());
        Require(rest.InContact && rest.LateralDeflectionMeters == 0f && rest.LongitudinalDeflectionMeters == 0f &&
            rest.RadialDeflectionMeters == .012f && MathF.Abs(rest.GroundInclinationRad) < 1e-7f,
            "des efforts nuls ne déforment pas la carcasse et le radial suit l’entrée");
        Require(BrushTireDeformation.Estimate(Base() with { RadialDeflectionMeters = -.01f }).RadialDeflectionMeters == 0f,
            "le radial est borné à zéro");

        TireDeformation one = BrushTireDeformation.Estimate(Base() with { LateralForceNewtons = 2000f, LongitudinalForceNewtons = -1500f });
        TireDeformation two = BrushTireDeformation.Estimate(Base() with { LateralForceNewtons = 4000f, LongitudinalForceNewtons = -3000f });
        Require(one.LateralDeflectionMeters > 0f && MathF.Abs(one.LateralDeflectionMeters - 2000f / 400000f) < 1e-7f,
            "Fy > 0 doit donner un déport latéral positif Fy / k_y");
        Require(one.LongitudinalDeflectionMeters < 0f, "Fx < 0 doit donner un déport longitudinal négatif");
        Require(MathF.Abs(two.LateralDeflectionMeters / one.LateralDeflectionMeters - 2f) < 1e-5f &&
            MathF.Abs(two.LongitudinalDeflectionMeters / one.LongitudinalDeflectionMeters - 2f) < 1e-5f,
            "le déport est proportionnel à l’effort");
        TireDeformation huge = BrushTireDeformation.Estimate(Base() with { LateralForceNewtons = 1e6f, LongitudinalForceNewtons = -1e6f });
        Require(huge.LateralDeflectionMeters == BrushTireDeformation.MaxCarcassDeflectionMeters &&
            huge.LongitudinalDeflectionMeters == -BrushTireDeformation.MaxCarcassDeflectionMeters,
            "le déport est borné à ±0,05 m");
        TireDeformation soft = BrushTireDeformation.Estimate(Base() with
        {
            LateralForceNewtons = 2000f, LongitudinalForceNewtons = 2000f,
            LateralCarcassStiffnessNPerMeter = 0f, LongitudinalCarcassStiffnessNPerMeter = float.NaN
        });
        Require(soft.LateralDeflectionMeters == 0f && soft.LongitudinalDeflectionMeters == 0f,
            "une raideur nulle ou non finie donne un déport nul");

        Vector3 leaning = new(0f, MathF.Sin(.1f), MathF.Cos(.1f));
        Require(MathF.Abs(BrushTireDeformation.Estimate(Base() with { ContactNormal = leaning }).GroundInclinationRad + .1f) < 1e-5f,
            "une normale penchée vers +Y donne une inclinaison de −0,1 rad");
        Require(BrushTireDeformation.Estimate(Base() with { ContactNormal = new(0f, 1f, 0f) }).GroundInclinationRad ==
            -BrushTireDeformation.MaxGroundInclinationRad, "l’inclinaison est bornée à ±0,3 rad");

        TireDeformation nan = BrushTireDeformation.Estimate(new(true, 4000f, float.NaN, float.NaN, float.NaN, float.NaN, float.NaN,
            new Vector3(float.NaN, 0f, 1f), left));
        Require(float.IsFinite(nan.RadialDeflectionMeters) && float.IsFinite(nan.LateralDeflectionMeters) &&
            float.IsFinite(nan.LongitudinalDeflectionMeters) && float.IsFinite(nan.GroundInclinationRad),
            "des entrées NaN doivent donner des sorties finies");
    }

    /// <summary>The brush solver publishes the contract: straight line, steady left corner, braking, kerb, reset.</summary>
    public static void SolverPublishes(VehicleSpecs specs)
    {
        FlatTrack flat = new(SurfaceType.TarmacDry);

        // Straight line at ~20 m/s.
        VehicleSimulator car = Seed(specs, flat, 20f);
        for (int tick = 0; tick < 3 * Frequency; tick++) car.Step(Dt, BumpScenarios.Drive(car.ReadSnapshot().LinearVelocityMps.X, 20f));
        TireDeformationSet straight = Published(car);
        PhysicsTelemetry telemetry = car.ReadTelemetry();
        for (int wheel = 0; wheel < 4; wheel++)
        {
            TireDeformation d = straight[wheel];
            WheelTelemetry w = Wheel(telemetry, wheel);
            Require(d.InContact && d.RadialDeflectionMeters > 0f, $"ligne droite : roue {wheel} doit être en contact avec un écrasement");
            Require(MathF.Abs(d.RadialDeflectionMeters - w.TireDeflectionMeters) < 1e-6f,
                $"ligne droite : roue {wheel} radial {d.RadialDeflectionMeters} ≠ télémétrie {w.TireDeflectionMeters}");
            Require(MathF.Abs(d.LateralDeflectionMeters) < .001f,
                $"ligne droite : roue {wheel} déport latéral {d.LateralDeflectionMeters * 1000f:F2} mm (max 1 mm)");
        }
        Console.WriteLine($"  ligne droite 20 m/s : radial AVG {straight.FrontLeft.RadialDeflectionMeters * 1000f:F1} mm, latéral AVG {straight.FrontLeft.LateralDeflectionMeters * 1000f:F2} mm");

        // Steady left corner, constant steering, ~25 m/s for 4 s.
        car = Seed(specs, flat, 25f);
        float steer = MathF.Atan(specs.WheelbaseMeters / 100f) * specs.SteeringRatio;
        for (int tick = 0; tick < 4 * Frequency; tick++)
        {
            DriverInputs input = BumpScenarios.Drive(car.ReadSnapshot().LinearVelocityMps.Length(), 25f);
            input.SteeringWheelAngleRad = steer;
            car.Step(Dt, input);
        }
        TireDeformationSet corner = Published(car);
        float lateralFrontRight = corner.FrontRight.LateralDeflectionMeters * 1000f;
        float fy = car.ReadTelemetry().FrontRight.LateralForceNewtons;
        Console.WriteLine($"  virage gauche : Fy AVD {fy:F0} N, k_y effectif {fy / corner.FrontRight.LateralDeflectionMeters / 1000f:F0} kN/m, radial AVG {corner.FrontLeft.RadialDeflectionMeters * 1000f:F1} / AVD {corner.FrontRight.RadialDeflectionMeters * 1000f:F1} mm, " +
            $"latéral AVG {corner.FrontLeft.LateralDeflectionMeters * 1000f:F1} / AVD {lateralFrontRight:F1} mm, incl. AVD {corner.FrontRight.GroundInclinationRad * 1000f:F1} mrad");
        Require(corner.FrontRight.RadialDeflectionMeters > corner.FrontLeft.RadialDeflectionMeters,
            "virage à gauche : la roue extérieure (AVD) doit être plus écrasée que l’intérieure");
        Require(lateralFrontRight is >= 3f and <= 50f,
            $"virage à gauche : déport latéral AVD {lateralFrontRight:F2} mm hors de [3 ; 50] mm");

        // Hard straight-line braking.
        car = Seed(specs, flat, 40f);
        for (int tick = 0; tick < Frequency; tick++) car.Step(Dt, new DriverInputs { RequestedGear = 4, Brake = .8f });
        TireDeformationSet braking = Published(car);
        Console.WriteLine($"  freinage : longitudinal AVG {braking.FrontLeft.LongitudinalDeflectionMeters * 1000f:F1} / AVD {braking.FrontRight.LongitudinalDeflectionMeters * 1000f:F1} mm");
        Require(braking.FrontLeft.LongitudinalDeflectionMeters < 0f && braking.FrontRight.LongitudinalDeflectionMeters < 0f,
            "freinage : le déport longitudinal des roues avant doit être négatif");

        // Kerb on the left side only, 150 km/h.
        const float speed = 150f / 3.6f;
        BumpScenarios.BumpTrack track = new() { Height = .030f, Length = .25f, BothSides = false, Start = float.PositiveInfinity };
        car = Seed(specs, track, speed);
        for (int tick = 0; tick < 3 * Frequency; tick++) car.Step(Dt, BumpScenarios.Drive(car.ReadSnapshot().LinearVelocityMps.X, speed));
        float staticRadial = Published(car).FrontLeft.RadialDeflectionMeters;
        track.Start = car.ReadSnapshot().PositionMeters.X + 12f;
        float peakRadial = 0f, peakInclination = 0f;
        int ticks = (int)((24f / speed + 1f) * Frequency);
        for (int tick = 0; tick < ticks; tick++)
        {
            car.Step(Dt, BumpScenarios.Drive(car.ReadSnapshot().LinearVelocityMps.X, speed));
            if (car.ReadSnapshot().PositionMeters.X < track.Start - 1f) continue;
            TireDeformation fl = Published(car).FrontLeft;
            peakRadial = MathF.Max(peakRadial, fl.RadialDeflectionMeters);
            peakInclination = MathF.Max(peakInclination, MathF.Abs(fl.GroundInclinationRad));
        }
        Console.WriteLine($"  vibreur 30 mm à 150 km/h : radial AVG statique {staticRadial * 1000f:F1} mm, pic {peakRadial * 1000f:F1} mm, |inclinaison| max {peakInclination * 1000f:F1} mrad");
        Require(peakRadial >= staticRadial + .003f,
            $"vibreur : pic radial AVG {peakRadial * 1000f:F1} mm < statique {staticRadial * 1000f:F1} mm + 3 mm");

        // Reset clears every published deformation.
        car = Seed(specs, flat, 25f);
        for (int tick = 0; tick < Frequency; tick++)
        {
            DriverInputs input = BumpScenarios.Drive(car.ReadSnapshot().LinearVelocityMps.Length(), 25f);
            input.SteeringWheelAngleRad = steer;
            car.Step(Dt, input);
        }
        Require(Published(car).FrontRight.LateralDeflectionMeters != 0f, "reset : le virage doit avoir déformé la carcasse avant la réinitialisation");
        car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, 0));
        TireDeformationSet reset = Published(car);
        for (int wheel = 0; wheel < 4; wheel++)
            Require(reset[wheel].LateralDeflectionMeters == 0f && reset[wheel].LongitudinalDeflectionMeters == 0f &&
                reset[wheel].GroundInclinationRad == 0f,
                $"reset : roue {wheel} doit repartir sans déformation");
    }

    private static TireDeformationSet Published(VehicleSimulator car)
    {
        VehicleRenderSnapshot snapshot = car.ReadSnapshot();
        Require(snapshot.HasTireDeformations, "le solveur à brosses doit publier les déformations de pneus");
        return snapshot.TireDeformations;
    }

    private static WheelTelemetry Wheel(in PhysicsTelemetry t, int wheel) => wheel switch
    {
        0 => t.FrontLeft, 1 => t.FrontRight, 2 => t.RearLeft, _ => t.RearRight
    };

    private static VehicleSimulator Seed(VehicleSpecs specs, ITrackQuery track, float speed)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, track));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        car.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity, 0));
        for (int i = 0; i < Frequency / 2; i++) car.Step(Dt, new DriverInputs { Brake = 1f });
        Velocity(car) = new Vector3(speed, 0f, 0f);
        Array.Fill(Wheels(car), speed / specs.WheelRadiusMeters);
        return car;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_wheelAngularSpeed")]
    private static extern ref float[] Wheels(VehicleSimulator simulator);

    public static void ContractInterpolation()
    {
        TireDeformationSet older = Set(0f);
        TireDeformationSet newer = Set(1f);
        VehiclePresentationInterpolator interpolator = new();
        Require(interpolator.TrySample(1, Step(1, 2, 0f, older), 0, out _), "première déformation de pneus absente");
        Require(interpolator.TrySample(1, Step(1, 6, 0f, newer), 0, out var sample) &&
            sample.Vehicle.Presentation.TireDeformations.HasValue,
            "les déformations de pneus doivent être transmises à la présentation");
        TireDeformationSet blended = sample.Vehicle.Presentation.TireDeformations!.Value;

        // Ticks 2 and 6 with a zero delta: the render clock is clamped to 4 steps, so the blend is 0.5.
        for (int wheel = 0; wheel < 4; wheel++)
        {
            TireDeformation expected = Expected(older[wheel], newer[wheel], .5f);
            TireDeformation actual = blended[wheel];
            Require(actual.InContact == expected.InContact &&
                Close(actual.RadialDeflectionMeters, expected.RadialDeflectionMeters) &&
                Close(actual.LateralDeflectionMeters, expected.LateralDeflectionMeters) &&
                Close(actual.LongitudinalDeflectionMeters, expected.LongitudinalDeflectionMeters) &&
                Close(actual.GroundInclinationRad, expected.GroundInclinationRad),
                $"roue {wheel} : interpolation des quatre champs incorrecte");
        }

        VehiclePresentationInterpolator legacy = new();
        Require(legacy.TrySample(1, Step(1, 1, 0f, null), 0, out sample) &&
            sample.Vehicle.Presentation.TireDeformations is null,
            "une déformation indisponible doit rester explicitement absente");

        Require(newer[0].Equals(newer.FrontLeft) && newer[1].Equals(newer.FrontRight) &&
            newer[2].Equals(newer.RearLeft) && newer[3].Equals(newer.RearRight),
            "TireDeformationSet[i] doit suivre l’ordre AVG, AVD, ARG, ARD");
    }

    private const float R = .35f, Rb = .23f, W = .15f;

    private static readonly TireDeformationVisualSettings Plain = new(1f, 1f, 1f, .6f, 70f * MathF.PI / 180f, .45f, 0f);

    /// <summary>Visual engine alone (no solver, no Godot): geometry, displacement invariants, continuity, gains, bounds, smoothing.</summary>
    public static void Visualizer()
    {
        Vector3[] torus = Torus();
        Require(TireVisualGeometry.TryMeasure(torus, out TireVisualGeometry geometry), "la mesure du tore synthétique doit réussir");
        Require(MathF.Abs(geometry.OuterRadius - R) < 1e-4f && MathF.Abs(geometry.RimRadius - Rb) < 1e-4f && MathF.Abs(geometry.HalfWidth - W) < 1e-4f,
            $"mesure R/Rb/W = {geometry.OuterRadius}/{geometry.RimRadius}/{geometry.HalfWidth}, attendu {R}/{Rb}/{W}");
        Require(!TireVisualGeometry.TryMeasure(torus.AsSpan(0, 3), out _), "3 points ne suffisent pas à mesurer une géométrie");
        Require(!TireVisualGeometry.TryMeasure(Torus(nan: true), out _), "des points non finis doivent faire échouer la mesure");
        Vector3[] thin = new Vector3[32];
        for (int i = 0; i < thin.Length; i++)
        {
            float angle = i * MathF.Tau / thin.Length, radius = i % 2 == 0 ? R : .34f;
            thin[i] = new(0f, MathF.Sin(angle) * radius, MathF.Cos(angle) * radius);
        }
        Require(!TireVisualGeometry.TryMeasure(thin, out _), "une jante à plus de 95 % du rayon extérieur doit faire échouer la mesure");

        TireShapeParameters none = Shape(0f, 0f, 0f, 0f);
        float zero = 0f;
        foreach (Vector3 p in torus)
            zero = MathF.Max(zero, (TireDeformationVisualizer.Displace(p, none, geometry) - p).Length());
        Require(zero < 1e-7f, $"paramètres nuls : déplacement max {zero}");
        Require(TireDeformationVisualizer.Displace(new(0f, 0f, R), Shape(.01f, 0f, 0f, 0f) with { Enabled = false }, geometry) == new Vector3(0f, 0f, R),
            "désactivé : le point doit rester inchangé");

        TireShapeParameters press = Shape(.01f, 0f, 0f, 0f);
        Vector3 bottom = TireDeformationVisualizer.Displace(new(0f, 0f, R), press, geometry);
        Require(MathF.Abs(bottom.Z - (R - .01f)) < 1e-5f && MathF.Abs(bottom.X) < 1e-5f && MathF.Abs(bottom.Y) < 1e-5f,
            $"δ = 10 mm : le bas de la bande doit remonter de 10 mm, obtenu {bottom}");
        Require(TireDeformationVisualizer.Displace(new(0f, 0f, -R), press, geometry) == new Vector3(0f, 0f, -R), "le haut du pneu ne doit pas bouger");
        Vector3 inner = new(0f, .05f, .2f);
        Require(TireDeformationVisualizer.Displace(inner, press, geometry) == inner, "un point sous la jante ne doit pas bouger");
        foreach (Vector3 p in torus)
            if (MathF.Sqrt(p.Y * p.Y + p.Z * p.Z) <= Rb + 1e-6f)
                Require((TireDeformationVisualizer.Displace(p, Shape(.02f, .01f, -.01f, .1f), geometry) - p).Length() < 1e-6f, "la jante ne doit pas bouger (à 1 µm près)");

        Vector3 pushed = TireDeformationVisualizer.Displace(new(0f, 0f, R), Shape(0f, .02f, 0f, 0f), geometry);
        Require(MathF.Abs(pushed.X - .02f) < 1e-5f && MathF.Abs(pushed.Z - R) < 1e-5f, $"vy = 20 mm : la bande au contact doit glisser de +20 mm en a, obtenu {pushed}");
        Require(TireDeformationVisualizer.Displace(new(0f, 0f, -R), Shape(0f, .02f, .02f, 0f), geometry) == new Vector3(0f, 0f, -R),
            "le déport de carcasse ne doit pas bouger le haut du pneu");
        Vector3 forward = TireDeformationVisualizer.Displace(new(0f, 0f, R), Shape(0f, 0f, .015f, 0f), geometry);
        Require(MathF.Abs(forward.Y - .015f) < 1e-5f, $"vx = 15 mm : la bande au contact doit avancer de 15 mm, obtenu {forward}");

        TireShapeParameters bulge = Shape(.02f, 0f, 0f, 0f);
        float flankRadius = (R + Rb) / 2f;
        Vector3 left = TireDeformationVisualizer.Displace(new(W, 0f, flankRadius), bulge, geometry);
        Vector3 right = TireDeformationVisualizer.Displace(new(-W, 0f, flankRadius), bulge, geometry);
        Require(MathF.Abs(left.X) > W && MathF.Abs(right.X) > W, $"le flanc doit gonfler des deux côtés : {left.X} / {right.X}");

        TireShapeParameters lean = Shape(.02f, 0f, 0f, .1f);
        float liftLeft = R - TireDeformationVisualizer.Displace(new(W, 0f, R), lean, geometry).Z;
        float liftRight = R - TireDeformationVisualizer.Displace(new(-W, 0f, R), lean, geometry).Z;
        Require(liftLeft > liftRight && liftLeft > 0f, $"φ = 0,1 : le bord gauche doit remonter plus que le droit ({liftLeft * 1000f:F1} / {liftRight * 1000f:F1} mm)");

        float worst = 0f;
        foreach (TireShapeParameters shape in new[] { Shape(.02f, .01f, -.01f, .05f), Shape(.02f, -.015f, .01f, -.1f), Shape(.03f, .02f, .02f, 0f) })
            worst = MathF.Max(worst, WorstNeighbourGap(shape, geometry));
        Console.WriteLine($"  continuité : écart maximal de déplacement entre voisins à 1 mm {worst * 1000f:F2} mm");
        Require(worst < .002f, $"continuité : écart de déplacement {worst * 1000f:F2} mm ≥ 2 mm entre deux points voisins de 1 mm");

        TireDeformationVisualSettings gained = Plain with { RadialGain = 2f, LateralGain = 3f, LongitudinalGain = .5f, SmoothingSeconds = 0f };
        TireDeformationVisualizer visualizer = new(gained);
        TireShapeParameters shaped = visualizer.Update(1, new TireDeformation(true, .01f, .005f, -.01f, .05f), geometry, .01f);
        Require(shaped.Enabled && Close(shaped.Radial, .02f) && Close(shaped.Lateral, .015f) && Close(shaped.Longitudinal, -.005f) &&
            Close(shaped.GroundInclinationRad, .05f) && shaped.BulgeFactor == gained.BulgeFactor && Close(shaped.CosInfluence, MathF.Cos(gained.InfluenceAngleRad)),
            $"gains mal appliqués : {shaped}");
        float bound = .45f * (R - Rb);
        TireShapeParameters bounded = new TireDeformationVisualizer(Plain).Update(0, new TireDeformation(true, .2f, -.2f, .2f, .5f), geometry, .01f);
        Require(Close(bounded.Radial, bound) && Close(bounded.Lateral, -bound) && Close(bounded.Longitudinal, bound) && Close(bounded.GroundInclinationRad, .2f),
            $"bornes : attendu ±{bound} et 0,2 rad, obtenu {bounded}");
        Require(new TireDeformationVisualizer(Plain).Update(0, new TireDeformation(true, -.01f, 0f, 0f, 0f), geometry, .01f).Radial == 0f,
            "le radial est borné à zéro");
        TireShapeParameters noContact = new TireDeformationVisualizer(Plain).Update(0, new TireDeformation(false, .02f, .01f, .01f, .1f), geometry, .01f);
        Require(!noContact.Enabled && noContact.Radial == 0f, "sans contact, la cible est nulle");
        TireShapeParameters garbage = new TireDeformationVisualizer(Plain).Update(0, new TireDeformation(true, float.NaN, float.PositiveInfinity, float.NaN, float.NaN), geometry, .01f);
        Require(float.IsFinite(garbage.Radial) && float.IsFinite(garbage.Lateral) && float.IsFinite(garbage.Longitudinal) && float.IsFinite(garbage.GroundInclinationRad),
            "des valeurs publiées non finies doivent donner des paramètres finis");

        TireDeformationVisualizer smooth = new(Plain with { SmoothingSeconds = .015f });
        TireShapeParameters step = smooth.Update(2, new TireDeformation(true, .02f, 0f, 0f, 0f), geometry, .015f);
        float ratio = step.Radial / .02f;
        Console.WriteLine($"  lissage : {ratio * 100f:F2} % de la cible après dt = constante de temps");
        Require(MathF.Abs(ratio - .632f) < .01f, $"lissage : {ratio * 100f:F1} % de la cible après une constante de temps, attendu 63 % ± 1 %");
        TireShapeParameters other = smooth.Update(3, null, geometry, .015f);
        Require(!other.Enabled && other.Radial == 0f, "l’état est par roue : la roue 3 n’a pas été sollicitée");
        float previous = step.Radial;
        int frames = 0;
        TireShapeParameters relax = step;
        while (relax.Enabled && frames < 600)
        {
            relax = smooth.Update(2, null, geometry, 1f / 60f);
            Require(relax.Radial <= previous, "le retour au repos doit être monotone");
            previous = relax.Radial;
            frames++;
        }
        Require(!relax.Enabled && relax.Radial < 1e-5f && frames < 60, $"sans publication, le retour au repos doit désactiver la roue en moins d’une seconde ({frames} images)");
        smooth.Update(2, new TireDeformation(true, .02f, 0f, 0f, 0f), geometry, .1f);
        smooth.Reset();
        Require(!smooth.Update(2, null, geometry, .001f).Enabled, "Reset doit ramener les quatre roues au repos");
    }

    /// <summary><c>visual.tireDeformation</c> of the manifest: full block, unknown key, missing meshes, absent block, bounds.</summary>
    public static void Configuration(string porscheManifest)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        VehicleTireDeformationConfiguration declared = Load(root.ToJsonString()).Visual.TireDeformation
            ?? throw new InvalidOperationException("le véhicule doit déclarer visual.tireDeformation");
        Require(declared.Enabled && declared.TireMeshes is { } meshes && new[] { meshes.FrontLeft, meshes.FrontRight, meshes.RearLeft, meshes.RearRight }
            .Where(name => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.Ordinal).Count() == 4, "le véhicule doit nommer quatre pneus distincts");
        root["visual"]!.AsObject().Remove("tireDeformation");
        string absentText = root.ToJsonString();
        Require(Load(absentText).Visual.TireDeformation is null, "bloc absent : TireDeformation doit être null (fonction désactivée)");

        VehicleTireDeformationConfiguration full = Load(With(absentText, block => { })).Visual.TireDeformation!;
        Require(full.Enabled && full.TireMeshes?.FrontLeft == "GEO_TIRE_LF_12" && full.TireMeshes.RearRight == "GEO_TIRE_RR_12" &&
            full.RadialGain == 1f && full.LateralGain == 1f && full.LongitudinalGain == 1f && full.BulgeFactor == .6f &&
            full.InfluenceAngleDegrees == 70f && full.MaxDeflectionFraction == .45f && full.SmoothingSeconds == .015f,
            "le bloc minimal doit prendre les valeurs par défaut du prompt");
        TireDeformationVisualSettings settings = full.ToSettings();
        Require(settings.BulgeFactor == .6f && MathF.Abs(settings.InfluenceAngleRad - 70f * MathF.PI / 180f) < 1e-6f && settings.SmoothingSeconds == .015f,
            "ToSettings doit convertir l’angle en radians");

        VehicleTireDeformationConfiguration custom = Load(With(absentText, block =>
        {
            block["radialGain"] = 2; block["lateralGain"] = 0; block["longitudinalGain"] = 5; block["bulgeFactor"] = 3;
            block["influenceAngleDegrees"] = 120; block["maxDeflectionFraction"] = .9; block["smoothingSeconds"] = 0;
        })).Visual.TireDeformation!;
        Require(custom.RadialGain == 2f && custom.LateralGain == 0f && custom.LongitudinalGain == 5f && custom.BulgeFactor == 3f &&
            custom.InfluenceAngleDegrees == 120f && custom.MaxDeflectionFraction == .9f && custom.SmoothingSeconds == 0f, "les valeurs limites doivent être acceptées");
        Require(!Load(With(absentText, block => block["enabled"] = false)).Visual.TireDeformation!.Enabled, "enabled: false doit être lu");
        Require(Load(With(absentText, block => { block["enabled"] = false; block.Remove("tireMeshes"); })).Visual.TireDeformation is { Enabled: false },
            "enabled: false n’exige pas tireMeshes");

        try
        {
            Load(With(absentText, block => block["gainRadial"] = 1));
            throw new InvalidOperationException("une clé inconnue de visual.tireDeformation doit être refusée");
        }
        catch (System.Text.Json.JsonException)
        {
        }
        try
        {
            Load(With(absentText, block => block["tireMeshes"]!.AsObject()["middle"] = "GEO_TIRE"));
            throw new InvalidOperationException("une clé inconnue de tireMeshes doit être refusée");
        }
        catch (System.Text.Json.JsonException)
        {
        }
        Rejects(With(absentText, block => block.Remove("tireMeshes")), "tireMeshes");
        Rejects(With(absentText, block => block["tireMeshes"]!.AsObject().Remove("rearLeft")), "rearLeft");
        Rejects(With(absentText, block => block["tireMeshes"]!["frontRight"] = "Asset/../GEO"), "frontRight");
        Rejects(With(absentText, block => block["tireMeshes"]!["frontLeft"] = ""), "frontLeft");
        foreach ((string key, double value) in new (string, double)[]
                 { ("radialGain", -.1), ("radialGain", 5.1), ("lateralGain", -1), ("longitudinalGain", 6), ("bulgeFactor", -.5), ("bulgeFactor", 3.5),
                   ("influenceAngleDegrees", 9), ("influenceAngleDegrees", 121), ("maxDeflectionFraction", -.1), ("maxDeflectionFraction", .95),
                   ("smoothingSeconds", -.001), ("smoothingSeconds", .3) })
            Rejects(With(absentText, block => block[key] = value), key);
    }

    private static string With(string absentText, Action<JsonObject> change)
    {
        JsonNode root = JsonNode.Parse(absentText)!;
        JsonObject block = new()
        {
            ["tireMeshes"] = new JsonObject
            {
                ["frontLeft"] = "GEO_TIRE_LF_12", ["frontRight"] = "GEO_TIRE_RF_12", ["rearLeft"] = "GEO_TIRE_LR_12", ["rearRight"] = "GEO_TIRE_RR_12"
            }
        };
        root["visual"]!["tireDeformation"] = block;
        change(block);
        return root.ToJsonString();
    }

    private static void Rejects(string json, string field)
    {
        try
        {
            Load(json);
        }
        catch (InvalidDataException exception)
        {
            Require(exception.Message.Contains("visual.tireDeformation") && exception.Message.Contains(field),
                $"message d’erreur peu clair pour {field} : {exception.Message}");
            return;
        }
        throw new InvalidOperationException($"visual.tireDeformation : {field} invalide doit être rejeté");
    }

    private static VehiclePackageDefinition Load(string json)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(json));
        return VehicleConfigLoader.LoadPackage(stream);
    }

    /// <summary>
    /// HUD outlines (<see cref="TireHudProfile"/>) against the 3D shape: same <c>Displace</c>, one magnification for every channel,
    /// bounded, finite, and at rest the tire is a circle, a flat tread and a ground line at the outer radius.
    /// </summary>
    public static void HudProfile()
    {
        TireVisualGeometry geometry = TireHudProfile.DefaultGeometry;
        float R = geometry.OuterRadius, W = geometry.HalfWidth, k = TireHudProfile.Magnification;
        Vector2[] side = new Vector2[TireHudProfile.SidePointCount];
        Vector2[] section = new Vector2[TireHudProfile.SectionPointCount];
        const int bottom = TireHudProfile.SidePointCount / 2, centre = TireHudProfile.SectionPointCount / 2;

        TireHudProfile.Side(default, geometry, side);
        TireHudProfile.Section(default, geometry, section);
        foreach (Vector2 p in side)
            Require(MathF.Abs(p.Length() - R) < 1e-5f, $"au repos, la vue de côté doit être un arc de rayon {R} m, obtenu {p.Length()}");
        Require(MathF.Abs(side[bottom].X) < 1e-6f && MathF.Abs(side[bottom].Y - R) < 1e-6f && side[0].X < 0f && side[^1].X > 0f,
            "au repos, le milieu de l'arc est le point de contact, l'arrière à gauche et l'avant à droite");
        Require(MathF.Abs(section[centre].Y - R) < 1e-6f && MathF.Abs(section[0].Y - geometry.RimRadius) < 1e-6f &&
            MathF.Abs(section[0].X - W) < 1e-6f && MathF.Abs(section[^1].X + W) < 1e-6f,
            "au repos, la coupe doit être la section rectangulaire de la géométrie");
        Require(TireHudProfile.GroundDepth(default, geometry, .05f) == R, "au repos, le sol touche le rayon extérieur");

        // Radial: the contact point rises by the magnified compression, in step with the 3D tread through the same Displace.
        TireShapeParameters ten = Shape(.01f, 0f, 0f, 0f);
        TireHudProfile.Side(ten, geometry, side);
        Require(MathF.Abs((R - side[bottom].Y) - k * .01f) < 1e-4f, $"10 mm : le bas de l'arc doit remonter de {k * 10f} mm, obtenu {(R - side[bottom].Y) * 1000f:F1}");
        Vector3 tread3D = TireDeformationVisualizer.Displace(new(0f, 0f, R), TireHudProfile.Magnify(ten, geometry), geometry);
        Require(MathF.Abs(tread3D.Z - side[bottom].Y) < 1e-6f, "la bande du HUD doit être celle que Displace donne au pneu 3D");
        Require(TireHudProfile.GroundDepth(ten, geometry, 0f) == R - k * .01f, "le sol doit suivre la compression magnifiée");
        TireHudProfile.Side(Shape(.005f, 0f, 0f, 0f), geometry, side);
        Require(MathF.Abs((R - side[bottom].Y) / (k * .005f) - 1f) < 1e-3f, "la déflexion du HUD doit rester proportionnelle à la compression publiée");
        TireHudProfile.Side(Shape(.05f, 0f, 0f, 0f), geometry, side);
        float bound = .6f * (R - geometry.RimRadius);
        Require(MathF.Abs((R - side[bottom].Y) - bound) < 1e-4f, "la déformation magnifiée doit rester bornée à 60 % du flanc");

        // Longitudinal carcass shift: the contact area slides forward in the side view.
        TireHudProfile.Side(Shape(.01f, 0f, .005f, 0f), geometry, side);
        Require(MathF.Abs(side[bottom].X - k * .005f) < 1e-5f, $"déport longitudinal 5 mm : {k * 5f} mm attendus, obtenu {side[bottom].X * 1000f:F1}");
        TireHudProfile.Side(Shape(.01f, 0f, -.005f, 0f), geometry, side);
        Require(side[bottom].X < 0f, "un déport longitudinal négatif doit reculer l'empreinte");

        // Lateral carcass shift: the tread slides toward the left in the section (a > 0), the rim does not move.
        TireHudProfile.Section(Shape(.01f, .004f, 0f, 0f), geometry, section);
        Require(MathF.Abs(section[centre].X - k * .004f) < 1e-5f, $"déport latéral 4 mm : {k * 4f} mm attendus, obtenu {section[centre].X * 1000f:F1}");
        Require(section[0] == new Vector2(W, geometry.RimRadius) && section[^1] == new Vector2(-W, geometry.RimRadius), "la jante ne doit pas bouger dans la coupe");

        // Ground inclination: the ground line tilts, the left side sits higher than the right for a positive angle.
        TireShapeParameters lean = Shape(.01f, 0f, 0f, .008f);
        float tilt = TireHudProfile.GroundDepth(lean, geometry, -W) - TireHudProfile.GroundDepth(lean, geometry, W);
        Require(MathF.Abs(tilt - 2f * W * MathF.Tan(k * .008f)) < 1e-5f, $"l'inclinaison doit incliner le sol de {k * 8f} mrad, écart {tilt * 1000f:F1} mm");

        // Magnification and bounds: finite output for hostile input, and the same factor for every channel.
        TireShapeParameters hostile = Shape(float.MaxValue, 1e9f, -1e9f, 1e9f);
        TireHudProfile.Side(hostile, geometry, side);
        TireHudProfile.Section(hostile, geometry, section);
        Require(side.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y)) && section.All(p => float.IsFinite(p.X) && float.IsFinite(p.Y)),
            "des paramètres extrêmes doivent donner des contours finis");
        Require(TireHudProfile.Magnify(Shape(0f, 0f, 0f, 0f) with { Enabled = false }, geometry).Enabled == false, "une forme désactivée reste désactivée");
        bool rejected = false;
        try { TireHudProfile.Side(ten, geometry, new Vector2[3]); } catch (ArgumentException) { rejected = true; }
        Require(rejected, "un tampon trop petit doit être refusé");
        Console.WriteLine($"  profil HUD : magnification ×{k}, flanc borné à {bound * 1000f:F0} mm, 10 mm radial → arc −{k * 10f:F0} mm");
    }

    private static TireShapeParameters Shape(float radial, float lateral, float longitudinal, float inclination) =>
        new(true, radial, lateral, longitudinal, inclination, Plain.BulgeFactor, MathF.Cos(Plain.InfluenceAngleRad));

    /// <summary>Rectangular-section torus in (a, f, d): tread at R, both sidewalls from Rb to R, every 2 degrees and ~5 mm.</summary>
    private static Vector3[] Torus(bool nan = false)
    {
        List<Vector3> points = [];
        for (int i = 0; i < 180; i++)
        {
            float angle = i * MathF.Tau / 180f, sin = MathF.Sin(angle), cos = MathF.Cos(angle);
            for (float a = -W; a <= W + 1e-6f; a += .005f) points.Add(new(a, sin * R, cos * R));
            for (float rho = Rb; rho <= R + 1e-6f; rho += .005f)
            {
                points.Add(new(W, sin * rho, cos * rho));
                points.Add(new(-W, sin * rho, cos * rho));
            }
        }
        if (nan) points[7] = new(float.NaN, 0f, R);
        return [.. points];
    }

    /// <summary>Largest gap between the displacements of two surface points 1 mm apart, around the contact (±0.4 rad), on the tread
    /// (a and arc steps) and on both sidewalls (radius and arc steps).</summary>
    private static float WorstNeighbourGap(in TireShapeParameters shape, in TireVisualGeometry geometry)
    {
        float worst = 0f;
        const float step = .001f;
        TireShapeParameters local = shape;
        TireVisualGeometry measured = geometry;
        Vector3 Move(float a, float rho, float angle)
        {
            Vector3 p = new(a, MathF.Sin(angle) * rho, MathF.Cos(angle) * rho);
            return TireDeformationVisualizer.Displace(p, local, measured) - p;
        }
        for (float angle = -.4f; angle <= .4f; angle += step / R)
            for (float a = -W; a <= W; a += step)
            {
                Vector3 here = Move(a, R, angle);
                worst = MathF.Max(worst, (Move(a + step, R, angle) - here).Length());
                worst = MathF.Max(worst, (Move(a, R, angle + step / R) - here).Length());
            }
        foreach (float side in new[] { -W, W })
            for (float angle = -.4f; angle <= .4f; angle += step / R)
                for (float rho = Rb; rho <= R; rho += step)
                {
                    Vector3 here = Move(side, rho, angle);
                    worst = MathF.Max(worst, (Move(side, rho + step, angle) - here).Length());
                    worst = MathF.Max(worst, (Move(side, rho, angle + step / rho) - here).Length());
                }
        return worst;
    }

    private static TireDeformationSet Set(float offset) => new(
        Tire(true, .010f + offset * .001f, .002f + offset * .003f, -.003f - offset * .002f, .004f + offset * .005f),
        Tire(true, .020f + offset * .002f, -.004f + offset * .001f, .005f - offset * .004f, -.006f + offset * .002f),
        Tire(false, .030f + offset * .003f, .006f - offset * .005f, -.007f + offset * .001f, .008f - offset * .003f),
        Tire(true, .040f + offset * .004f, -.008f + offset * .006f, .009f + offset * .002f, -.010f - offset * .004f));

    private static TireDeformation Tire(bool inContact, float radial, float lateral, float longitudinal, float inclination) =>
        new(inContact, radial, lateral, longitudinal, inclination);

    private static TireDeformation Expected(in TireDeformation a, in TireDeformation b, float t) =>
        TireDeformation.Lerp(a, b, t);

    private static PublishedStep Step(long attempt, long tick, float x, TireDeformationSet? tireDeformations)
    {
        double time = tick * PhysicsSession.ReferenceStepSeconds;
        return new(attempt, tick, time,
            new VehicleFrame(new VehicleState(new Vector3(x, 0, 0), Quaternion.Identity, Vector3.Zero, Vector3.Zero, 0f, 1),
                new VehiclePresentation { TireDeformations = tireDeformations }),
            new(true, false, 0, 3, time, null, 0f));
    }

    private static bool Close(float actual, float expected) => MathF.Abs(actual - expected) < 1e-6f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
