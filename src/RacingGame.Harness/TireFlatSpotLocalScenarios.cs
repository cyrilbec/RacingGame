using System.Globalization;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Effets locaux d'un plat profond (profil de rayon sous l'empreinte, chaleur de la gomme amincie) : échantillonnage sans repliement, énergie, brosse
/// (ampleur selon la profondeur, neutralité sans plat, adhérence locale), roulage une fois par tour de roue, instantané et arrêt.
/// </summary>
public static class TireFlatSpotLocalScenarios
{
    private const float HalfPatchRad = .06f, PatchAreaM2 = .02f;
    private const float WheelRadius = .3475f, StaticLoad = 4200f, NominalRate = 275000f;
    private const int Stride = 2 * DiscreteBrushModel.MaxElements;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private static readonly TireModelSettings Settings = TireModelSettings.Generic with { FlatSpotDepthMmPerMJ = 3f, FlatSpotMaxDepthMm = 3f };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static double[] ElementPositions(int count)
    {
        double[] xi = new double[DiscreteBrushModel.MaxElements];
        for (int i = 0; i < count; i++) xi[i] = -1d + (2d * i + 1d) / count;
        return xi;
    }

    private static float EnergyFor(float depthMeters) => depthMeters / (Settings.FlatSpotDepthMmPerMJ * 1e-9f);

    /// <summary>Un plat de la profondeur donnée, centré sur l'angle matière donné.</summary>
    private static TireFlatSpotState FlatAt(float angle, float depthMeters)
    {
        TireFlatSpotState state = new();
        state.Deposit(0, angle, angle, HalfPatchRad, EnergyFor(depthMeters), Settings, PatchAreaM2);
        return state;
    }

    /// <summary>Chauffe un plat comme un blocage de <paramref name="seconds"/> s à 140 kW sur place ; renvoie l'énergie détournée.</summary>
    private static double Lock(TireFlatSpotState state, float angle, float seconds, double dt, out double toBulk, out double toAir, double power = 140_000d)
    {
        double diverted = 0d;
        toBulk = toAir = 0d;
        for (double t = 0d; t < seconds - 1e-9; t += dt)
        {
            diverted += state.StepHeat(0, dt, angle, angle, HalfPatchRad, (float)(power * dt * TireSpatialState.SlipHeatShare), 750f, 400f, 8f,
                Settings.FlatSpotMaxDepthMm, out float bulk, out float air);
            toBulk += bulk; toAir += air;
        }
        return diverted;
    }

    /// <summary>Lecture du profil sous l'empreinte : neutralité sous 0,02 mm, sens du plat, ampleur, moyenne, absence de repliement à 300 km/h.</summary>
    public static void Sampling()
    {
        double[] xi = ElementPositions(32), relief = new double[32], excess = new double[32];
        Require(!new TireFlatSpotState().SampleElements(0, 1f, 1f, 0f, HalfPatchRad, xi, 32, relief, excess), "sans plat, aucun échantillon");
        TireFlatSpotState shallow = FlatAt(2f, 1.5e-5f);
        Require(!shallow.SampleElements(0, 2f, 2f, 0f, HalfPatchRad, xi, 32, relief, excess), "un plat de 0,015 mm n'agit pas sur l'empreinte");

        // Le bord d'attaque (xi = +1) voit le plat avant le bord de fuite : l'angle matière du centre décroît quand la roue avance.
        TireFlatSpotState flat = FlatAt(2f, 1.2e-3f);
        int leadingAt = 0, trailingAt = 0, acting = 0;
        double leadingMin = 0d, trailingMin = 0d;
        for (int k = 0; k <= 400; k++)
        {
            float centre = 2.4f - k * .002f;
            float mean = flat.MeanDeficitMeters(0, centre, centre, HalfPatchRad);
            // Loin du plat (arc sans case creusée) rien n'est lu : relief nul.
            if (!flat.SampleElements(0, centre, centre, mean, HalfPatchRad, xi, 32, relief, excess))
            {
                Array.Clear(relief);
                Array.Clear(excess);
                Require(k != 200, "un plat de 1,2 mm doit agir quand l'empreinte est dessus");
            }
            else acting++;
            if (relief[31] < leadingMin) { leadingMin = relief[31]; leadingAt = k; }
            if (relief[0] < trailingMin) { trailingMin = relief[0]; trailingAt = k; }
        }
        Require(!flat.SampleElements(0, 2.4f, 2.4f, 0f, HalfPatchRad, xi, 32, relief, excess) && !flat.SampleElements(0, 1.6f, 1.6f, 0f, HalfPatchRad, xi, 32, relief, excess),
            "loin du plat, aucune lecture");
        Require(acting > 40 && acting < 300, $"le plat n'agit que sur une partie du tour ({acting} positions sur 401)");
        Require(leadingMin < -2e-4 && trailingMin < -2e-4 && leadingAt < trailingAt,
            $"le plat doit atteindre le bord d'attaque (pas {leadingAt}) avant le bord de fuite (pas {trailingAt}) en creusant le relief ({leadingMin:E2}, {trailingMin:E2} m)");

        // Ampleur croissante avec la profondeur, moyenne du relief nulle (la charge totale est celle du solveur).
        double previous = 0d;
        foreach (float depth in new[] { .3e-3f, .6e-3f, 1.2e-3f, 2.4e-3f })
        {
            TireFlatSpotState state = FlatAt(2f, depth);
            double peak = 0d, meanRelief = 0d;
            for (int k = 0; k <= 400; k++)
            {
                float centre = 2.4f - k * .002f;
                if (!state.SampleElements(0, centre, centre, state.MeanDeficitMeters(0, centre, centre, HalfPatchRad), HalfPatchRad, xi, 32, relief, excess)) Array.Clear(relief);
                for (int i = 0; i < 32; i++) { peak = Math.Max(peak, Math.Abs(relief[i])); meanRelief += relief[i] / 32 / 401; }
            }
            Require(peak > previous && peak > .3 * depth, $"profondeur {depth * 1e3f:F1} mm : relief maximal {peak * 1e3:F3} mm, au-dessus de {previous * 1e3:F3} mm");
            Require(Math.Abs(meanRelief) < .05 * depth, $"profondeur {depth * 1e3f:F1} mm : relief moyen {meanRelief * 1e3:E2} mm, attendu nul");
            previous = peak;
        }

        // Pas de repliement : des arcs contigus de 0,251 rad (300 km/h à 1 000 Hz) couvrent un tour, et leur somme pondérée ne dépend pas de la phase ;
        // l'échantillon ponctuel du même pas, lui, saute des cases (écart de somme en dernière ligne, pour mémoire).
        TireFlatSpotState hot = FlatAt(3f, 2e-3f);
        Lock(hot, 3f, .3f, .004, out _, out _);
        double total = 0d;
        for (int b = 0; b < TireFlatSpotState.Bins; b++) total += hot.ExcessCelsius(0, (b + .5f) * (2f * MathF.PI / TireFlatSpotState.Bins)) * (2d * Math.PI / TireFlatSpotState.Bins);
        Require(total > 1d, $"le plat chauffé doit porter une surchauffe (intégrale {total:F2} K·rad)");
        const int steps = 25;
        float sweep = 2f * MathF.PI / steps;
        double[] one = [0d], x0 = [0d];
        double minSum = double.MaxValue, maxSum = double.MinValue, minPoint = double.MaxValue, maxPoint = double.MinValue;
        foreach (float phase in new[] { 0f, .037f, .071f, .113f, .17f })
        {
            double sum = 0d, point = 0d;
            for (int k = 0; k < steps; k++)
            {
                float from = phase + k * sweep, to = from + sweep;
                excess[0] = 0d;
                hot.SampleElements(0, to, from, 0f, 1e-6f, x0, 1, one, excess);
                sum += excess[0] * sweep;
                point += hot.ExcessCelsius(0, .5f * (from + to)) * sweep;
            }
            minSum = Math.Min(minSum, sum); maxSum = Math.Max(maxSum, sum); minPoint = Math.Min(minPoint, point); maxPoint = Math.Max(maxPoint, point);
        }
        Require(Math.Abs(minSum - total) < 2e-3 * total && Math.Abs(maxSum - total) < 2e-3 * total,
            $"somme des arcs {minSum:F4} à {maxSum:F4} pour {total:F4} K·rad (repliement)");
        Console.WriteLine(string.Create(C, $"  échantillonnage : relief maximal {previous * 1e3:F2} mm à 2,4 mm ; arcs de {sweep:F3} rad : somme {minSum:F3} à {maxSum:F3} K·rad pour {total:F3} (échantillon ponctuel : {minPoint:F3} à {maxPoint:F3})"));
    }

    /// <summary>Énergie de la chaleur locale : tout ce qui est détourné se retrouve en stock, dans la masse ou à l'air ; la chaleur n'est pas comptée deux fois.</summary>
    public static void Heat()
    {
        TireFlatSpotState none = new();
        none.Deposit(0, 1f, 1f, HalfPatchRad, 1e5f, Settings with { FlatSpotDepthMmPerMJ = 0f }, PatchAreaM2);
        Require(Lock(none, 1f, 1f, .004, out double b0, out double a0) == 0d && b0 == 0d && a0 == 0d && none.StoredHeatJoules(0) == 0d, "sans plat, aucune chaleur détournée");
        Require(Lock(FlatAt(1f, 4e-3f), 1f, 0f, .004, out _, out _) == 0d, "durée nulle");

        TireFlatSpotState flat = FlatAt(1f, 1.8e-3f);
        double diverted = Lock(flat, 1f, 1f, .004, out double toBulk, out double toAir);
        double input = 140_000d * 1d * TireSpatialState.SlipHeatShare, stored = flat.StoredHeatJoules(0);
        float peakExcess = flat.ExcessCelsius(0, 1f);
        Require(diverted > .05 * input && diverted < .9 * input, $"part détournée {diverted / input:P0} de la chaleur de glissement ({diverted:F0} J sur {input:F0})");
        Require(Math.Abs(diverted - (stored + toBulk + toAir)) < 1e-4 * diverted, $"énergie : détourné {diverted:F2} J, stock {stored:F2} + masse {toBulk:F2} + air {toAir:F2}");
        Require(peakExcess > 30f, $"un plat de 1,8 mm bloqué 1 s doit surchauffer sa case ({peakExcess:F1} K)");
        // Une case sans plat ne retient rien : un angle loin du plat reste froid.
        Require(flat.ExcessCelsius(0, 1f + MathF.PI) == 0f, "une case sans plat doit rester sans surchauffe");
        // Refroidissement : le stock revient à la masse (conduction) bien plus qu'à l'air, puis disparaît.
        double afterLock = stored;
        double bulkAfter = 0d, airAfter = 0d;
        for (int i = 0; i < 1500; i++)
        {
            flat.StepHeat(0, .004, 1f, 1f, HalfPatchRad, 0f, 750f, 400f, 8f, Settings.FlatSpotMaxDepthMm, out float bulk, out float air);
            bulkAfter += bulk; airAfter += air;
        }
        Require(Math.Abs(afterLock - (flat.StoredHeatJoules(0) + bulkAfter + airAfter)) < 1e-4 * afterLock, "énergie au refroidissement");
        Require(flat.StoredHeatJoules(0) < .02 * afterLock && bulkAfter > 10d * airAfter, $"refroidissement : reste {flat.StoredHeatJoules(0):F2} J de {afterLock:F0}, masse {bulkAfter:F0} J, air {airAfter:F1} J");
        Require(flat.ExcessCelsius(0, 1f) < .01f * peakExcess, $"la surchauffe doit retomber ({flat.ExcessCelsius(0, 1f):F2} K après {peakExcess:F0} K)");

        // Indépendance du pas : 2, 4 et 8 ms donnent la même chaleur rendue à la masse à 3 % près ; un pas de 2 s reste fini et conservatif.
        double[] bulkOver = new double[3];
        int index = 0;
        foreach (double dt in new[] { .002, .004, .008 })
        {
            TireFlatSpotState state = FlatAt(1f, 1.8e-3f);
            Lock(state, 1f, .5f, dt, out double bulk, out double air);
            bulkOver[index++] = bulk + state.StoredHeatJoules(0);
        }
        Require(bulkOver.Max() - bulkOver.Min() < .03 * bulkOver.Max(), $"chaleur à 0,5 s : {bulkOver[0]:F0} / {bulkOver[1]:F0} / {bulkOver[2]:F0} J selon le pas (2, 4, 8 ms)");
        TireFlatSpotState large = FlatAt(1f, 1.8e-3f);
        double largeDiverted = Lock(large, 1f, 2f, 2d, out double largeBulk, out double largeAir);
        Require(double.IsFinite(largeBulk + largeAir) && Math.Abs(largeDiverted - (large.StoredHeatJoules(0) + largeBulk + largeAir)) < 1e-4 * largeDiverted, "pas de 2 s");
        Console.WriteLine(string.Create(C, $"  chaleur : {diverted / input:P0} détourné ({diverted:F0} J), surchauffe {peakExcess:F0} K, refroidi en 6 s vers la masse {bulkAfter:F0} J et l'air {airAfter:F1} J ; pas 2/4/8 ms : {bulkOver[0]:F0}/{bulkOver[1]:F0}/{bulkOver[2]:F0} J"));
    }

    private static readonly SurfacePhysicsProfile Profile = new(1.6f, 1.6f, .08f, 0f, 0f, 0f, 0f, 0f) { LateralSlidingGripFraction = .7f, SlidingVelocityScaleMps = 4f };

    private static PhysicsModelAxleSpecs Axle() => new()
    {
        BrushStiffnessLongitudinalNPerM2 = 6.3e6f, BrushStiffnessLateralNPerM2 = 9.3e6f, CarcassLongitudinalStiffnessNPerM = 480000f,
        CarcassLateralStiffnessNPerM = 515000f, CarcassTorsionalStiffnessNmPerRad = 600f, BrakeInboard = false,
    };

    private sealed record Turns(double[] Fx, double[] Fy, double[] Mz, double[] PreviousFy, double[] PreviousMz);

    /// <summary>Quatre tours de roue au pas de 1 ms (120 pas par tour) ; renvoie le dernier tour.</summary>
    private static Turns RunTurns(TireFlatSpotState? flat, float lateralSpeed, float slipX, float meanTemperatureC, bool fast = true, int elements = 20)
    {
        const int perTurn = 120, turns = 4;
        const float dt = .001f;
        float dTheta = 2f * MathF.PI / perTurn, speed = WheelRadius * dTheta / dt;
        float[] carcass = new float[8], twist = new float[4], brush = new float[4 * Stride];
        int[] mask = new int[4];
        DiscreteBrushModel model = new(carcass, twist, brush, mask, elements, fastKernels: fast);
        TireSurfaceContact[] surfaces = [new() { Weight = 1f, Profile = Profile, GripScale = 1f, Paved = true }];
        TireModelSettings tire = TireModelSettings.Generic with { OptimalMinC = 80f, OptimalMaxC = 100f };
        PhysicsModelAxleSpecs axle = Axle();
        float half = (float)(Math.Sqrt(2d * WheelRadius * Math.Min(StaticLoad / NominalRate, .5d * WheelRadius)) / WheelRadius);
        Turns last = new(new double[perTurn], new double[perTurn], new double[perTurn], new double[perTurn], new double[perTurn]);
        for (int step = 0; step < perTurn * turns; step++)
        {
            float spinTo = -step * dTheta, spinFrom = spinTo + dTheta;
            float mean = flat?.MeanDeficitMeters(0, spinFrom, spinTo, half) ?? 0f;
            TireTangentInput input = new(surfaces, StaticLoad, speed, lateralSpeed, speed, slipX, 0f, 1f, 0f, 0f, dt, WheelRadius, NominalRate, false,
                tire: tire, flatSpots: flat, flatSpinFrom: spinFrom, flatSpinTo: spinTo, flatMeanDeficit: mean, meanTemperatureC: meanTemperatureC);
            TangentResult r = model.Step(0, in input, axle);
            int k = step - perTurn * (turns - 1);
            if (k >= -perTurn && k < 0) { last.PreviousFy[k + perTurn] = r.ForceY; last.PreviousMz[k + perTurn] = r.AligningMoment - r.TwistMoment; }
            if (k < 0) continue;
            last.Fx[k] = r.ForceX; last.Fy[k] = r.ForceY; last.Mz[k] = r.AligningMoment - r.TwistMoment;
        }
        return last;
    }

    private static double PeakToPeak(double[] x) => x.Max() - x.Min();

    /// <summary>Brosse sur un tour de roue : ampleur selon la profondeur, harmonique de roue, neutralité sans plat, adhérence locale à chaud, chemin de référence.</summary>
    public static void Brush()
    {
        // Neutralité : sans plat, avec un plat sous 0,02 mm, et sans l'état, la brosse rend les mêmes bits.
        Turns none = RunTurns(null, -1.5f, .4f, 90f), empty = RunTurns(new TireFlatSpotState(), -1.5f, .4f, 90f), shallow = RunTurns(FlatAt(.5f, 1.5e-5f), -1.5f, .4f, 90f);
        Require(none.Fx.SequenceEqual(empty.Fx) && none.Fy.SequenceEqual(empty.Fy) && none.Mz.SequenceEqual(empty.Mz), "sans plat : la brosse doit rendre les mêmes bits");
        Require(none.Fx.SequenceEqual(shallow.Fx) && none.Fy.SequenceEqual(shallow.Fy) && none.Mz.SequenceEqual(shallow.Mz), "plat de 0,015 mm : la brosse doit rendre les mêmes bits");
        Require(PeakToPeak(none.Mz) < 1e-3, "sans plat, la réponse de la brosse est stationnaire");

        // Ampleur croissante avec la profondeur : effort longitudinal, latéral et moment d'auto-alignement varient une fois par tour.
        double[] previous = [0d, 0d, 0d];
        string line = "";
        foreach (float depth in new[] { .5e-3f, 1e-3f, 2e-3f })
        {
            Turns turn = RunTurns(FlatAt(.5f, depth), -1.5f, .4f, 90f);
            double[] now = [PeakToPeak(turn.Fx), PeakToPeak(turn.Fy), PeakToPeak(turn.Mz)];
            Require(now[0] > previous[0] && now[1] > previous[1] && now[2] > previous[2] && now[0] > 1d && now[1] > 5d && now[2] > .05,
                $"profondeur {depth * 1e3f:F1} mm : variations Fx {now[0]:F1} N, Fy {now[1]:F1} N, Mz {now[2]:F2} N·m, au-dessus de {previous[0]:F1} / {previous[1]:F1} / {previous[2]:F2}");
            // La réponse se répète à chaque tour de roue (fréquence de roue et ses harmoniques seulement) : le tour précédent redonne le dernier à 2 % de l'ampleur près.
            double repeatFy = turn.Fy.Zip(turn.PreviousFy, (x, y) => Math.Abs(x - y)).Max(), repeatMz = turn.Mz.Zip(turn.PreviousMz, (x, y) => Math.Abs(x - y)).Max();
            Require(repeatFy < .02 * now[1] && repeatMz < .02 * now[2], $"profondeur {depth * 1e3f:F1} mm : le tour précédent diffère de {repeatFy:F2} N et {repeatMz:F3} N·m");
            previous = now;
            line += string.Create(C, $" {depth * 1e3f:F1} mm : Fx {now[0]:F0} Fy {now[1]:F0} N Mz {now[2]:F2} N·m ;");
        }

        // Chemin de référence (fastKernels: false) : même résultat que les noyaux rapides au bit près, plat compris.
        Turns referenceTurn = RunTurns(FlatAt(.5f, 2e-3f), -1.5f, .4f, 90f, fast: false), fastTurn = RunTurns(FlatAt(.5f, 2e-3f), -1.5f, .4f, 90f);
        Require(referenceTurn.Fy.SequenceEqual(fastTurn.Fy) && referenceTurn.Mz.SequenceEqual(fastTurn.Mz), "avec un plat, le calcul de référence et le calcul rapide doivent concorder au bit près");

        // Adhérence locale : une case surchauffée (gomme plus mince et plus chaude) perd de l'adhérence quand elle passe sous l'empreinte.
        TireFlatSpotState cold = FlatAt(.5f, 2e-3f), heated = FlatAt(.5f, 2e-3f);
        Lock(heated, .5f, .6f, .004, out _, out _);
        float peak = heated.ExcessCelsius(0, .5f);
        Turns coldTurn = RunTurns(cold, -6f, .4f, 90f), hotTurn = RunTurns(heated, -6f, .4f, 90f);
        Require(peak > 60f, $"surchauffe du plat {peak:F0} K");
        double coldLow = coldTurn.Fy.Select(Math.Abs).Min(), hotLow = hotTurn.Fy.Select(Math.Abs).Min();
        Require(hotLow < .97 * coldLow, $"à chaud, l'effort latéral minimal du tour doit baisser : {hotLow:F0} N contre {coldLow:F0} N à froid");
        Console.WriteLine(string.Create(C, $"  brosse, un tour :{line} adhérence à chaud {hotLow:F0} N contre {coldLow:F0} N (surchauffe {peak:F0} K)"));
    }

    private sealed record Tone(float Depth, float Frequency, float Fz, float Fx, float Fy, float Mz, float PeakFx, float PeakFy, float PeakMz);

    private static float PeakFrequency(float[] x, float dt, float f)
    {
        float best = f, amplitude = 0f;
        for (float g = f * .8f; g <= f * 1.2f; g += f * .005f)
        {
            float a = TireFlatSpotScenarios.ToneAmplitude(x, dt, g);
            if (a > amplitude) { amplitude = a; best = g; }
        }
        return best;
    }

    /// <summary>Roulage libre (point mort) à environ 42 m/s sur un plat posé sur la roue avant gauche : signaux de la roue sur 0,8 s.</summary>
    private static Tone Roll(VehicleSpecs baseSpecs, int hz, float depthMeters)
    {
        VehicleSpecs specs = baseSpecs;
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        RollingStart.Drive(sim, specs, 42f, hz, limitWheelspin: true);
        TireModelSettings tire = specs.GetTireModel(true);
        if (depthMeters > 0f)
            sim.TireFlatSpots.Deposit(0, 1f, 1f, specs.ContactPatchHalfLengthMeters / specs.WheelRadius(true),
                depthMeters / (tire.FlatSpotDepthMmPerMJ * 1e-9f), in tire, 2f * specs.ContactPatchHalfLengthMeters * tire.WidthMeters);
        float dt = 1f / hz;
        void Coast(int count, Action<PhysicsTelemetry>? sample)
        {
            for (int i = 0; i < count; i++)
            {
                VehicleRenderSnapshot s = sim.ReadSnapshot();
                Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
                float steer = .8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y;
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, SteeringWheelAngleRad = steer * specs.SteeringRatio });
                sim.Step(dt);
                sample?.Invoke(sim.ReadTelemetry());
            }
        }
        Coast((int)(.4f * hz), null);
        int count = (int)(.8f * hz), n = 0;
        float[] fz = new float[count], fx = new float[count], fy = new float[count], mz = new float[count];
        float speed = 0f;
        Coast(count, t =>
        {
            fz[n] = t.FrontLeft.NormalLoadNewtons; fx[n] = t.FrontLeft.LongitudinalForceNewtons; fy[n] = t.FrontLeft.LateralForceNewtons;
            mz[n] = t.FrontLeft.AligningMomentNm;
            speed += sim.ReadSnapshot().LinearVelocityMps.Length() / count;
            n++;
        });
        float f = speed / specs.WheelRadius(true) / MathF.Tau;
        return new Tone(sim.TireFlatSpots.LocalDepth(0), f, TireFlatSpotScenarios.ToneAmplitude(fz, dt, f), TireFlatSpotScenarios.ToneAmplitude(fx, dt, f),
            TireFlatSpotScenarios.ToneAmplitude(fy, dt, f), TireFlatSpotScenarios.ToneAmplitude(mz, dt, f), PeakFrequency(fx, dt, f), PeakFrequency(fy, dt, f),
            PeakFrequency(mz, dt, f));
    }

    /// <summary>Roulage sur un plat à une fréquence de pas donnée : les efforts et le couple d'auto-alignement varient à la fréquence de la roue, bien au-dessus du roulage sans plat.</summary>
    public static void Rolling(VehicleSpecs specs, int hz, float depthMeters = 1.5e-3f)
    {
        Tone clean = Roll(specs, hz, 0f), flat = Roll(specs, hz, depthMeters);
        Console.WriteLine(string.Create(C,
            $"  {hz} Hz, plat {flat.Depth * 1e3f:F2} mm, roue {flat.Frequency:F2} Hz : charge {flat.Fz:F1} N (sans plat {clean.Fz:F2}), Fx {flat.Fx:F1} ({clean.Fx:F2}), Fy {flat.Fy:F1} ({clean.Fy:F2}), Mz {flat.Mz:F3} ({clean.Mz:F4}) N·m ; pics {flat.PeakFx:F2}/{flat.PeakFy:F2}/{flat.PeakMz:F2} Hz"));
        Require(flat.Depth > .9f * depthMeters, $"le plat posé doit rester (profondeur {flat.Depth * 1e3f:F2} mm)");
        Require(flat.Fz > 10f * clean.Fz && flat.Fx > 5f * clean.Fx && flat.Mz > 4.5f * clean.Mz,
            $"tonalités à la fréquence de roue : Fz {flat.Fz:F1}/{clean.Fz:F2} N, Fx {flat.Fx:F1}/{clean.Fx:F2} N, Mz {flat.Mz:F3}/{clean.Mz:F4} N·m (au moins 10, 5 et 4,5 fois le roulage sans plat)");
        foreach (float peak in new[] { flat.PeakFx, flat.PeakMz, flat.PeakFy })
            Require(MathF.Abs(peak - flat.Frequency) <= .05f * flat.Frequency, $"pic à {peak:F2} Hz, attendu {flat.Frequency:F2} Hz à 5 %");
    }

    /// <summary>L'ampleur des variations croît avec la profondeur du plat.</summary>
    public static void RollingDepths(VehicleSpecs specs, int hz)
    {
        Tone shallow = Roll(specs, hz, .5e-3f), medium = Roll(specs, hz, 1e-3f), deep = Roll(specs, hz, 2e-3f);
        Console.WriteLine(string.Create(C,
            $"  {hz} Hz, profondeurs 0,5/1/2 mm : Fx {shallow.Fx:F1}/{medium.Fx:F1}/{deep.Fx:F1} N, Mz {shallow.Mz:F3}/{medium.Mz:F3}/{deep.Mz:F3} N·m, charge {shallow.Fz:F1}/{medium.Fz:F1}/{deep.Fz:F1} N"));
        Require(shallow.Fx < medium.Fx && medium.Fx < deep.Fx && shallow.Mz < medium.Mz && medium.Mz < deep.Mz && shallow.Fz < medium.Fz && medium.Fz < deep.Fz,
            "les tonalités à la fréquence de roue doivent croître avec la profondeur");
    }

    /// <summary>Blocage, plat et chaleur retenue réels, puis instantané (aller-retour et reprise identiques), zéro allocation, arrêt stable sur le plat.</summary>
    public static void Snapshot(VehicleSpecs baseSpecs, int hz = 1000)
    {
        VehicleSpecs specs = baseSpecs;
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        TireModelSettings front = specs.GetTireModel(true), rear = specs.GetTireModel(false);
        specs.FrontTireModel = front with { FlatSpotDepthMmPerMJ = 12f, FlatSpotMaxDepthMm = 3f };
        specs.RearTireModel = rear with { FlatSpotDepthMmPerMJ = 12f, FlatSpotMaxDepthMm = 3f };
        VehicleSimulator sim = AbsModulatorScenarios.Spawn(specs, SurfaceType.TarmacDry, hz);
        RollingStart.Drive(sim, specs, 38f, hz, limitWheelspin: true);
        float dt = 1f / hz;
        void Brake(int count)
        {
            for (int i = 0; i < count; i++)
            {
                sim.SetDriverInputs(new DriverInputs { RequestedGear = 0, Brake = 1f, Cockpit = new CockpitSelection { AbsLevel = 0 } });
                sim.Step(dt);
            }
        }
        Brake((int)(.7f * hz));
        int wheel = 0;
        float deepest = 0f;
        for (int w = 0; w < 4; w++) if (sim.TireFlatSpots.LocalDepth(w) > deepest) { deepest = sim.TireFlatSpots.LocalDepth(w); wheel = w; }
        double heat = sim.TireFlatSpots.StoredHeatJoules(wheel);
        Require(deepest > 5e-4f && heat > 1d, $"le blocage doit creuser un plat et retenir de la chaleur (plat {deepest * 1e3f:F2} mm, chaleur {heat:F1} J)");

        byte[] a = new byte[sim.StateSizeBytes], b = new byte[sim.StateSizeBytes], c = new byte[sim.StateSizeBytes];
        sim.SaveState(a);
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        Brake((int)(.3f * hz));
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        sim.SaveState(b);
        sim.LoadState(a);
        Brake((int)(.3f * hz));
        sim.SaveState(c);
        Require(b.AsSpan().SequenceEqual(c), "après LoadState, la reprise doit redonner le même état (plat, chaleur, surchauffe)");
        Require(!a.AsSpan().SequenceEqual(b), "l'état doit avoir changé pendant la reprise");
        Require(allocated == 0, $"un pas avec plat et chaleur ne doit pas allouer ({allocated} octets)");

        // Arrêt sur le plat : la voiture reste posée, les efforts finis et la charge stable.
        Brake(12 * hz);
        float lo = float.MaxValue, hi = float.MinValue;
        float z0 = sim.ReadSnapshot().PositionMeters.Z, zChange = 0f;
        for (int i = 0; i < hz; i++)
        {
            Brake(1);
            PhysicsTelemetry t = sim.ReadTelemetry();
            WheelTelemetry w = wheel switch { 0 => t.FrontLeft, 1 => t.FrontRight, 2 => t.RearLeft, _ => t.RearRight };
            Require(float.IsFinite(w.NormalLoadNewtons) && float.IsFinite(w.LongitudinalForceNewtons) && float.IsFinite(w.LateralForceNewtons) && float.IsFinite(w.AligningMomentNm), "efforts finis à l'arrêt");
            lo = MathF.Min(lo, w.NormalLoadNewtons); hi = MathF.Max(hi, w.NormalLoadNewtons);
            zChange = MathF.Max(zChange, MathF.Abs(sim.ReadSnapshot().PositionMeters.Z - z0));
        }
        float speed = sim.ReadSnapshot().LinearVelocityMps.Length();
        Require(speed < .05f && (hi - lo) / MathF.Max(1f, .5f * (hi + lo)) < .01f && zChange < .002f,
            $"arrêt sur le plat : vitesse {speed:F3} m/s, écart de charge {(hi - lo) / MathF.Max(1f, .5f * (hi + lo)):P2}, hauteur {zChange * 1e3f:F2} mm");
        Console.WriteLine(string.Create(C, $"  instantané : plat {deepest * 1e3f:F2} mm, chaleur {heat:F0} J, {a.Length} octets, reprise identique, {allocated} octet alloué ; arrêt : vitesse {speed:F3} m/s, charge ±{(hi - lo) / MathF.Max(1f, .5f * (hi + lo)):P2}"));
    }
}
