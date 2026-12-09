using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Checks of the optimal-lap mode of <c>RacingGame.AI</c>: track-limits rules, the speed coefficients of the profile, the
/// line optimiser, and the search itself (<see cref="OptimalLapSearch"/>) on the synthetic oval and open stage, then on
/// Sebring. The measured gains are printed; the thresholds sit well below what was measured.
/// </summary>
internal static class OptimalLapScenarios
{
    /// <summary>Options dont l'horloge est figée : la recherche ne s'arrête jamais sur la durée, seulement sur ses itérations ou sa convergence.</summary>
    private static OptimalLapOptions Timeless(OptimalLapOptions? options = null) => (options ?? new OptimalLapOptions()) with { Clock = new VirtualClock() };

    private static void Show(string label, OptimalLapResult r) =>
        Console.WriteLine($"  {label} : {r.LapSeconds:F2} s contre {r.RegularSeconds:F2} s régulier (gain {r.GainSeconds:F2} s, {r.GainSeconds / r.RegularSeconds:P1}), " +
            $"référence quasi-statique {r.QuasiStaticSeconds:F2} s (écart {r.GapToQuasiStaticSeconds:F2} s), {r.Iterations} itérations, {r.Evaluations} tours simulés, " +
            $"arrêt « {r.StopReason} », écart de ligne {r.MaxOffLineMeters:F2} m, marge aux limites {-r.MaxLimitExcessMeters:F2} m, pneus {r.MaxFrontTireC:F0}/{r.MaxRearTireC:F0} °C");

    /// <summary>Records how far the car centre gets from the road axis, from the road alignment alone (no corridor, no driver).</summary>
    private sealed class AxisRecorder(AiDriver driver, StageSetup stage, int firstLoop) : IDriverCommandSource
    {
        public float MaxAxisOffsetMeters { get; private set; }
        public void Reset() => driver.Reset();
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            DriverInputs command = driver.GetCommand(in step, in observation);
            if (driver.LoopsCompleted >= firstLoop && observation.Kinematics is { } body)
                MaxAxisOffsetMeters = MathF.Max(MaxAxisOffsetMeters,
                    MathF.Abs(stage.Course.Road.Project(new Vector2(body.PositionMeters.X, body.PositionMeters.Y)).Offset));
            return command;
        }
    }

    public static void VerifyLimitsAndScale(string id, in VehicleSpecs specs)
    {
        float half = TrackLimitsExtensions.CarHalfWidthMeters(in specs);
        float expected = MathF.Max(specs.FrontTrackMeters, specs.RearTrackMeters) * .5f + (specs.TireWidthMeters ?? specs.WheelRadiusMeters * .64f) * .5f;
        Require(MathF.Abs(half - expected) < 1e-6f && half > .8f && half < 1.6f,
            $"{id} : la demi-largeur de la voiture doit valoir la moitié de la plus large voie plus la moitié du pneu ({half:F3} m pour {expected:F3} m)");
        CorridorOptions strict = TrackLimits.Strict.ToCorridorOptions(in specs), curbs = TrackLimits.Curbs.ToCorridorOptions(in specs),
            free = TrackLimits.Free.ToCorridorOptions(in specs);
        Require(strict.EdgeMarginMeters == half && curbs.EdgeMarginMeters == half && free.EdgeMarginMeters == 0f,
            "Strict et Curbs doivent garder la demi-largeur de la voiture du bord, Free aucune marge");
        Require(strict.DrivableMaterials.SequenceEqual([SurfaceMaterialId.Asphalt]) &&
                curbs.DrivableMaterials.SequenceEqual([SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb]) &&
                free.DrivableMaterials.SequenceEqual(new CorridorOptions().DrivableMaterials),
            "Strict ne doit autoriser que l'asphalte, Curbs et Free l'asphalte et les vibreurs");
        CorridorOptions fine = TrackLimits.Curbs.ToCorridorOptions(in specs, new CorridorOptions { SpacingMeters = 2.5f });
        Require(fine.SpacingMeters == 2.5f && fine.EdgeMarginMeters == half, "la règle doit conserver l'échantillonnage demandé");

        StageSetup oval = SyntheticStage.Oval();
        float wide = SyntheticStage.AsphaltHalfWidth;
        DrivableCorridor strictCorridor = new(oval, strict), freeCorridor = new(oval, free);
        Require(MathF.Abs(strictCorridor.UpperOffset(5) - (wide - half)) < .6f && MathF.Abs(freeCorridor.UpperOffset(5) - wide) < .6f &&
                MathF.Abs(strictCorridor.LowerOffset(5) + (wide - half)) < .6f,
            $"l'ovale doit être borné à ±{wide - half:F2} m en Strict ({strictCorridor.LowerOffset(5):F2} / {strictCorridor.UpperOffset(5):F2}) et ±{wide:F2} m en Free ({freeCorridor.UpperOffset(5):F2})");
        // A kerb-only surface is drivable under Curbs, not under Strict.
        StageSetup kerb = SyntheticStage.Oval(surface: SurfaceMaterialId.Curb);
        DrivableCorridor kerbStrict = new(kerb, strict), kerbCurbs = new(kerb, curbs);
        Require(kerbStrict.UpperOffset(3) < .5f && kerbStrict.LowerOffset(3) > -.5f && kerbCurbs.UpperOffset(3) > wide - half - .6f,
            $"un vibreur ne doit borner le couloir à l'axe qu'en Strict ({kerbStrict.UpperOffset(3):F2} m contre {kerbCurbs.UpperOffset(3):F2} m en Curbs)");

        // Per-node coefficients on the cornering limit: additive, one per node, the old API unchanged.
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        DrivableCorridor corridor = new(oval);
        RacingLine line = RacingLine.Constant(corridor, 0);
        float[] plain = SpeedProfile.Compute(line, capability, .85f);
        float[] unit = SpeedProfile.Compute(line, capability, .85f, Enumerable.Repeat(1f, corridor.Count).ToArray());
        Require(plain.SequenceEqual(unit) && plain.SequenceEqual(SpeedProfile.Compute(line, capability, .85f, null)),
            "des coefficients à un doivent redonner exactement le profil sans coefficients");
        float[] slower = SpeedProfile.Compute(line, capability, .85f, Enumerable.Repeat(.9f, corridor.Count).ToArray());
        float[] faster = SpeedProfile.Compute(line, capability, .85f, Enumerable.Repeat(1.1f, corridor.Count).ToArray());
        Require(SpeedProfile.LapSeconds(corridor, slower) > SpeedProfile.LapSeconds(corridor, plain) * 1.03f &&
                SpeedProfile.LapSeconds(corridor, faster) < SpeedProfile.LapSeconds(corridor, plain) * .98f,
            "des coefficients plus faibles (plus forts) doivent ralentir (accélérer) le tour théorique");
        bool refused = false;
        try { SpeedProfile.Compute(line, capability, .85f, [1f, 1f]); }
        catch (ArgumentException) { refused = true; }
        Require(refused, "un nombre de coefficients différent du nombre de nœuds doit être refusé");
        VehicleSpecs copy = specs;
        float[] scale = Enumerable.Repeat(1.1f, corridor.Count).ToArray();
        AiDriver driver = new(in copy, line, capability, .85f, scale);
        scale[0] = 5f;
        Require(driver.TargetSpeeds.SequenceEqual(faster) && driver.SpeedScale![0] == 1.1f,
            "le pilote doit suivre le profil à coefficients et en garder sa propre copie");
        Console.WriteLine($"PASS  IA : limites de piste (marge {half:F2} m, Strict/Curbs/Free), coefficients de vitesse du profil");
    }

    public static void VerifyLineOptimizer(string id, in VehicleSpecs specs)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        foreach ((string name, StageSetup stage) in new[] { ("ovale", SyntheticStage.Oval()), ("spéciale en ligne", SyntheticStage.Chicane()) })
        {
            DrivableCorridor corridor = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
            LineOptimizerOptions options = new();
            LineOptimization first = LineOptimizer.Optimize(corridor, capability, options);
            LineOptimization second = LineOptimizer.Optimize(corridor, capability, options);
            Require(first.Line.Offsets.SequenceEqual(second.Line.Offsets) && first.Seconds == second.Seconds && first.Evaluations == second.Evaluations,
                $"{name} : la recherche de ligne doit être déterministe");
            Require(first.Seconds < first.StartSeconds - .05f,
                $"{name} : la ligne doit raccourcir le tour théorique ({first.StartSeconds:F2} s au centre, {first.Seconds:F2} s)");
            Require(MathF.Abs(SpeedProfile.LapSeconds(corridor, SpeedProfile.Compute(first.Line, capability, 1f)) - first.Seconds) < 1e-3f,
                $"{name} : le temps annoncé ({first.Seconds:F4} s) doit être celui du profil de la ligne rendue ({SpeedProfile.LapSeconds(corridor, SpeedProfile.Compute(first.Line, capability, 1f)):F4} s)");
            float slope = 0;
            int segments = corridor.IsLoop ? corridor.Count : corridor.Count - 1;
            for (int i = 0; i < segments; i++)
                slope = MathF.Max(slope, MathF.Abs(first.Line.Offsets[corridor.Index(i + 1)] - first.Line.Offsets[i]) / corridor.SpacingMeters);
            Require(slope <= options.MaxOffsetSlope + .005f, $"{name} : pente de la ligne {slope:F3} au-delà de {options.MaxOffsetSlope} (boucle refermée comprise)");
            for (int i = 0; i < corridor.Count; i++)
                Require(first.Line.Offsets[i] >= corridor.LowerOffset(i) - 1e-4f && first.Line.Offsets[i] <= corridor.UpperOffset(i) + 1e-4f,
                    $"{name} : le nœud {i} sort du couloir ({first.Line.Offsets[i]:F2} m)");
            if (!corridor.IsLoop)
                Require(MathF.Abs(first.Line.Offsets[0]) < 1e-3f, "une spéciale en ligne doit garder son premier nœud sur l'axe, là où la voiture est posée");
            LineOptimization capped = LineOptimizer.Optimize(corridor, capability, options with { MaxEvaluations = 300 });
            Require(capped.Evaluations <= 300 + 2 && capped.Seconds <= capped.StartSeconds && capped.Evaluations < first.Evaluations,
                $"{name} : le plafond d'évaluations doit être respecté ({capped.Evaluations} évaluations)");
            Console.WriteLine($"  ligne {name} : tour théorique {first.StartSeconds:F2} s au centre, {first.Seconds:F2} s ({first.StartSeconds - first.Seconds:F2} s gagnées), " +
                $"{first.Evaluations} évaluations, pente maximale {slope:F3}, décalages {first.Line.Offsets.Min():F1} à {first.Line.Offsets.Max():F1} m");
        }
        Console.WriteLine("PASS  IA : ligne au chrono (bornes du couloir, pente, boucle refermée, premier nœud d'une spéciale, déterminisme, plafond)");
    }

    /// <summary>Default search on a synthetic stage: valid, never slower than the regular lap, faster by a measured margin, replayable.</summary>
    public static void VerifyStage(string name, StageSetup stage, string id, in VehicleSpecs specs, double minimumGainFraction, int loops)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability, Timeless());
        Show(name, result);
        Require(result.Valid && result.GatesInOrder && result.LimitsRespected,
            $"{name} : le tour optimal doit être valide (portes dans l'ordre {result.GatesInOrder}, limites respectées {result.LimitsRespected})");
        Require(result.LapSeconds <= result.RegularSeconds,
            $"{name} : le tour optimal ({result.LapSeconds:F3} s) ne doit jamais être plus lent que le régulier ({result.RegularSeconds:F3} s)");
        Require(result.GainSeconds >= minimumGainFraction * result.RegularSeconds,
            $"{name} : le tour optimal doit gagner au moins {minimumGainFraction:P0} sur le régulier ({result.GainSeconds:F2} s sur {result.RegularSeconds:F2} s, soit {result.GainSeconds / result.RegularSeconds:P1})");
        Require(result.LapSeconds > .9 * result.QuasiStaticSeconds,
            $"{name} : le tour ({result.LapSeconds:F2} s) ne peut pas battre de loin la référence quasi-statique ({result.QuasiStaticSeconds:F2} s)");
        Require(result.MaxOffLineMeters < 3.5f && result.MaxLimitExcessMeters <= (result.Options.Run ?? new LapRunOptions()).LimitToleranceMeters,
            $"{name} : écart de ligne {result.MaxOffLineMeters:F2} m, excès aux limites {result.MaxLimitExcessMeters:F2} m");
        Require(result.MaxFrontTireC > 15f && result.MaxRearTireC > 15f && result.MaxFrontTireC < 200f && (loops == 0 || result.MaxFrontTireC > 30f),
            $"{name} : températures de pneus invraisemblables ({result.MaxFrontTireC:F0} / {result.MaxRearTireC:F0} °C)");
        Require(result.LineOffsets.Count == result.SpeedScale.Count && result.Pace > 0 && result.Evaluations >= 4 &&
                result.History.Any(h => h.Kind == "regular" && h.Seconds == result.RegularSeconds),
            $"{name} : le résultat doit porter la ligne, les coefficients, le rythme et l'historique");

        // The result must be enough to drive the same lap again, through a fresh session.
        VehicleSpecs copy = specs;
        LapRun again = result.Replay(stage, in copy);
        LapRun watched = result.Replay(stage, in copy, d => new AxisRecorder(d, stage, result.WarmupLaps + 1));
        Require(again.Seconds == result.LapSeconds && watched.Seconds == result.LapSeconds,
            $"{name} : le rejeu doit redonner exactement le même tour ({again.Seconds:F4} s, {watched.Seconds:F4} s contre {result.LapSeconds:F4} s)");
        Require(again.MaxOffLineMeters == result.MaxOffLineMeters && again.MaxFrontTireC == result.MaxFrontTireC,
            $"{name} : le rejeu doit redonner les mêmes mesures");
        if (loops > 0)
        {
            Require(result.WarmupLaps == loops, $"{name} : {loops} tour(s) d'échauffement attendu(s), {result.WarmupLaps} annoncé(s)");
            // The regular lap of the standing start, as AiDriverScenarios drives it, for comparison with the flying one.
            AiDriverScenarios.LapOutcome standing = AiDriverScenarios.Drive(stage, id, in copy, pace: result.Options.RegularPace);
            Require(standing.Finished && result.RegularSeconds < standing.Seconds,
                $"{name} : le tour régulier lancé ({result.RegularSeconds:F2} s) doit être plus rapide que celui du départ arrêté ({standing.Seconds:F2} s)");
            Console.WriteLine($"  {name} : tour régulier du départ arrêté {standing.Seconds:F2} s, lancé après échauffement {result.RegularSeconds:F2} s");
        }
        Console.WriteLine($"PASS  IA : chrono optimal, {name} : valide, {result.LapSeconds:F2} s pour {result.RegularSeconds:F2} s au rythme régulier ({result.GainSeconds / result.RegularSeconds:P1} de mieux), rejeu exact");
    }

    /// <summary>Same options, same lap to the bit, whatever the number of simulations run at once; the budget is kept with a fall-back.</summary>
    public static void VerifyDeterminismAndBudget(string id, in VehicleSpecs specs)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        StageSetup stage = SyntheticStage.Chicane();
        OptimalLapResult parallel = OptimalLapSearch.Run(stage, in specs, capability, Timeless());
        OptimalLapResult sequential = OptimalLapSearch.Run(stage, in specs, capability, Timeless(new OptimalLapOptions { MaxParallelism = 1 }));
        Require(parallel.LapSeconds == sequential.LapSeconds && parallel.RegularSeconds == sequential.RegularSeconds &&
                parallel.LineOffsets.SequenceEqual(sequential.LineOffsets) && parallel.SpeedScale.SequenceEqual(sequential.SpeedScale) &&
                parallel.Evaluations == sequential.Evaluations && parallel.Iterations == sequential.Iterations &&
                parallel.History.Select(h => h.Seconds).SequenceEqual(sequential.History.Select(h => h.Seconds)),
            $"mêmes options : le tour doit être identique à la milliseconde près, en parallèle ({parallel.LapSeconds:F6} s) comme en séquentiel ({sequential.LapSeconds:F6} s)");
        Console.WriteLine($"  déterminisme : {parallel.LapSeconds:F6} s, {parallel.Evaluations} tours simulés en parallèle comme en séquentiel");

        // A seed matters only when several candidates are tried per iteration; the same seed still gives the same lap.
        OptimalLapOptions varied = Timeless(new OptimalLapOptions { CandidatesPerIteration = 3, Seed = 7, MaxIterations = 3 });
        OptimalLapResult a = OptimalLapSearch.Run(stage, in specs, capability, varied), b = OptimalLapSearch.Run(stage, in specs, capability, varied with { MaxParallelism = 1 });
        Require(a.LapSeconds == b.LapSeconds && a.SpeedScale.SequenceEqual(b.SpeedScale) && a.LapSeconds <= a.RegularSeconds && a.Valid,
            $"même graine : le tour doit être identique ({a.LapSeconds:F6} s contre {b.LapSeconds:F6} s)");
        OptimalLapResult other = OptimalLapSearch.Run(stage, in specs, capability, varied with { Seed = 8 });
        Require(other.Valid && other.LapSeconds <= other.RegularSeconds, "une autre graine doit aussi donner un tour valide, jamais plus lent que le régulier");
        Console.WriteLine($"  trois candidats par itération : graine 7 {a.LapSeconds:F3} s, graine 8 {other.LapSeconds:F3} s, sans variante {parallel.LapSeconds:F3} s");

        // No iteration allowed: the regular lap comes back, as the fall-back.
        OptimalLapResult none = OptimalLapSearch.Run(stage, in specs, capability, Timeless(new OptimalLapOptions { MaxIterations = 0 }));
        Require(none.Valid && none.Iterations == 0 && none.Evaluations == 1 && none.LapSeconds == none.RegularSeconds && none.StopReason == "iterations",
            $"sans itération autorisée, le tour régulier doit être rendu ({none.LapSeconds:F3} s, {none.Evaluations} tour simulé, arrêt « {none.StopReason} »)");
        Require(none.RegularSeconds == parallel.RegularSeconds, "le tour régulier ne doit pas dépendre du budget");
        // Two iterations: at most those, valid, never slower.
        OptimalLapResult two = OptimalLapSearch.Run(stage, in specs, capability, Timeless(new OptimalLapOptions { MaxIterations = 2 }));
        Require(two.Valid && two.Iterations <= 2 && two.StopReason == "iterations" && two.LapSeconds <= two.RegularSeconds && two.LapSeconds >= parallel.LapSeconds &&
                two.Evaluations <= 1 + 3 + 2 * 4,
            $"deux itérations autorisées : {two.Iterations} faites, {two.Evaluations} tours, {two.LapSeconds:F3} s (arrêt « {two.StopReason} »)");
        // A clock already spent after the regular lap: no iteration starts, the fall-back is returned.
        OptimalLapResult spent = OptimalLapSearch.Run(stage, in specs, capability, new OptimalLapOptions { MaxSeconds = .001, Clock = new SteppingClock(.3) });
        Require(spent.Valid && spent.StopReason == "time" && spent.Iterations == 0 && spent.Evaluations == 1 && spent.LapSeconds == spent.RegularSeconds,
            $"durée épuisée : le tour régulier doit être rendu ({spent.LapSeconds:F3} s, arrêt « {spent.StopReason} », {spent.Evaluations} tour simulé)");
        // A clock that runs out during the search keeps the best lap found so far. Each reading of the stepping clock adds 0.3 s:
        OptimalLapResult clipped = OptimalLapSearch.Run(stage, in specs, capability, new OptimalLapOptions { MaxSeconds = .8, MaxParallelism = 1, Clock = new SteppingClock(.3) });
        Require(clipped.Valid && clipped.LapSeconds <= clipped.RegularSeconds && clipped.StopReason == "time" && clipped.Iterations == 1,
            $"durée de 0,8 s : tour valide jamais plus lent que le régulier ({clipped.LapSeconds:F3} s, arrêt « {clipped.StopReason} », {clipped.Iterations} itérations en {clipped.ElapsedSeconds:F1} s)");
        Console.WriteLine($"PASS  IA : chrono optimal, déterminisme (parallèle = séquentiel, graine), budget (0 et 2 itérations, durée épuisée) : repli sur le tour régulier {none.LapSeconds:F2} s");
    }

    /// <summary>Strict keeps the whole car on the asphalt: on a narrow oval the line and the car centre stay inside the margin.</summary>
    public static void VerifyStrictLimits(string id, in VehicleSpecs specs)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        const float narrow = 3.5f;
        // The oval of the other checks on a 7 m road, narrow enough for the margin to bind.
        StageSetup stage = SyntheticStage.Build([SyntheticStage.Segment.Straight(300f), SyntheticStage.Segment.Left(90f, MathF.PI),
            SyntheticStage.Segment.Straight(300f), SyntheticStage.Segment.Left(90f, MathF.PI)], loop: true, SurfaceMaterialId.Asphalt, narrow);
        float half = TrackLimitsExtensions.CarHalfWidthMeters(in specs);
        OptimalLapResult strict = OptimalLapSearch.Run(stage, in specs, capability, Timeless(new OptimalLapOptions { Limits = TrackLimits.Strict, MaxIterations = 6 }));
        OptimalLapResult free = OptimalLapSearch.Run(stage, in specs, capability, Timeless(new OptimalLapOptions { Limits = TrackLimits.Free, MaxIterations = 6 }));
        Show("limites strictes", strict);
        Show("limites libres", free);
        Require(strict.Valid && strict.LapSeconds <= strict.RegularSeconds && strict.CorridorOptions.EdgeMarginMeters == half &&
                strict.CorridorOptions.DrivableMaterials.SequenceEqual([SurfaceMaterialId.Asphalt]),
            $"Strict : tour valide, marge de {half:F2} m et asphalte seul attendus (marge {strict.CorridorOptions.EdgeMarginMeters:F2} m)");
        DrivableCorridor strictCorridor = new(stage, strict.CorridorOptions), freeCorridor = new(stage, free.CorridorOptions);
        float strictReach = Enumerable.Range(0, strictCorridor.Count).Max(i => MathF.Max(strictCorridor.UpperOffset(i), -strictCorridor.LowerOffset(i)));
        float freeReach = Enumerable.Range(0, freeCorridor.Count).Max(i => MathF.Max(freeCorridor.UpperOffset(i), -freeCorridor.LowerOffset(i)));
        Require(strictReach < narrow - half + .6f && strictReach > narrow - half - .6f && freeReach > narrow - .6f,
            $"le couloir Strict doit être rétréci de la demi-largeur de la voiture ({strictReach:F2} m contre {freeReach:F2} m en Free, route à ±{narrow} m)");
        Require(strict.LineOffsets.All(v => MathF.Abs(v) <= strictReach + 1e-4f),
            $"Strict : la ligne doit rester à ±{strictReach:F2} m de l'axe (±{strict.LineOffsets.Max(MathF.Abs):F2} m)");
        VehicleSpecs copy = specs;
        AxisRecorder? recorder = null, freeRecorder = null;
        LapRun watched = strict.Replay(stage, in copy, d => recorder = new AxisRecorder(d, stage, strict.WarmupLaps + 1));
        free.Replay(stage, in copy, d => freeRecorder = new AxisRecorder(d, stage, free.WarmupLaps + 1));
        float tolerance = (strict.Options.Run ?? new LapRunOptions()).LimitToleranceMeters;
        Require(watched.Valid && recorder!.MaxAxisOffsetMeters <= strictReach + tolerance && recorder.MaxAxisOffsetMeters > 1f,
            $"Strict : sur le tour retenu, le centre de la voiture doit rester à {strictReach:F2} m de l'axe plus la tolérance de {tolerance:F2} m (mesuré {recorder!.MaxAxisOffsetMeters:F2} m depuis l'alignement de la route)");
        Require(free.Valid && free.LapSeconds <= free.RegularSeconds, "Free : tour valide, jamais plus lent que le régulier");
        Console.WriteLine($"  le centre de la voiture s'écarte de l'axe de {recorder.MaxAxisOffsetMeters:F2} m au plus en Strict (couloir à ±{strictReach:F2} m), " +
            $"de {freeRecorder!.MaxAxisOffsetMeters:F2} m en Free (couloir à ±{freeReach:F2} m) ; route à ±{narrow:F1} m, demi-largeur de la voiture {half:F2} m");
        Console.WriteLine($"PASS  IA : chrono optimal, limites strictes : marge d'une demi-largeur de voiture ({half:F2} m), ligne et trajectoire dans le couloir");
    }

    /// <summary>The same search on the shipped circuit: the time is displayed, with no absolute threshold.</summary>
    public static void VerifySebring(StageSetup sebring, string id, in VehicleSpecs specs)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        // A trimmed search: one blend of the line and few iterations keep the check to about a minute.
        OptimalLapResult result = OptimalLapSearch.Run(sebring, in specs, capability,
            Timeless(new OptimalLapOptions { LineBlends = [.6f], MaxIterations = 5, RegularPace = .8f })); // À RECALIBRER : allure régulière .85 (Imola) -> .8, le tour régulier est invalide à .85 sur Sebring
        Show("Sebring", result);
        Require(result.Valid && result.GatesInOrder && result.LimitsRespected && result.Lap.Finished,
            $"Sebring : le tour optimal doit être valide (portes dans l'ordre {result.GatesInOrder}, limites respectées {result.LimitsRespected})");
        Require(result.LapSeconds <= result.RegularSeconds,
            $"Sebring : le tour optimal ({result.LapSeconds:F2} s) ne doit pas être plus lent que le régulier ({result.RegularSeconds:F2} s)");
        VehicleSpecs copy = specs;
        Require(result.Replay(sebring, in copy).Seconds == result.LapSeconds, "Sebring : le rejeu doit redonner exactement le même tour");
        Console.WriteLine($"PASS  IA : tour optimal de Sebring en {result.LapSeconds:F1} s (régulier {result.RegularSeconds:F1} s, référence quasi-statique {result.QuasiStaticSeconds:F1} s)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
