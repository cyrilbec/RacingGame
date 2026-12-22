using System.Diagnostics;
using System.Globalization;
using System.Text;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-rhythm-report &lt;fichier.md&gt;</c> (plan 141, prompt 01) : rythme de l'IA actuelle, de la ligne apprise sur le modèle des adversaires,
/// sensibilité du tour au rythme, coût du repli et pluie, à Sebring en Porsche 992 GT3 Cup. Le rapport est écrit en Markdown.
/// </summary>
internal static class AiRhythmReportTool
{
    public const string Flag = "--ai-rhythm-report";
    public const string Usage = "         RacingGame.DevTools --ai-rhythm-report <fichier.md>";
    private const string VehicleId = "porsche_992_gt3_cup", StageId = "sebring";
    private const float CurrentPace = .8f;
    /// <summary>Rythme de départ de la recherche : le tour de départ doit être valide (limites respectées) pour que l'apprentissage ait de quoi partir.</summary>
    private const float SearchStartPace = .6f;

    public static int Run(string[] args)
    {
        int at = Array.IndexOf(args, Flag);
        if (at < 0 || at + 1 >= args.Length) { Console.Error.WriteLine($"Fichier de sortie requis.\n{Usage}"); return 2; }
        string output = args[at + 1];
        int brakeAt = Array.IndexOf(args, "--brake");
        int startAt = Array.IndexOf(args, "--start-pace");
        float startPace = startAt >= 0 && startAt + 1 < args.Length ? float.Parse(args[startAt + 1], CultureInfo.InvariantCulture) : SearchStartPace;
        float brake = brakeAt >= 0 && brakeAt + 1 < args.Length ? float.Parse(args[brakeAt + 1], CultureInfo.InvariantCulture) : SpeedProfile.RobustBrakeFraction;
        string? content = FindContent();
        if (content is null) { Console.Error.WriteLine("Dossier content introuvable depuis le dossier courant."); return 2; }

        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(Path.Combine(content, "vehicles", VehicleId, "vehicle.json")).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        StageSetup stage = HarnessLoader.LoadStage(Path.Combine(content, "stages"), StageId);
        DriverCapability capability = AiCapabilities.CapabilityOf(VehicleId, in specs);
        LapRunOptions player = new() { TireStart = TireStartConditions.Optimal(in specs, 20f) };
        LapRunOptions opponent = player with { OpponentModel = true };
        StringBuilder md = new();
        md.AppendLine("# Rythme de l'IA à Sebring, Porsche 992 GT3 Cup (plan 141, prompt 01)").AppendLine();
        md.AppendLine("Mesure générée par `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-rhythm-report docs/mesures/ia-rythme-sebring.md`. "
            + "Pneus à 20 °C avec couvertures à mi-fenêtre (`TireStartConditions.Optimal`), comme la recherche. « Modèle des adversaires » : brosse à 10 éléments, "
            + "solveur et pilote à 550 Hz sous une session à 1 000 Hz (cadence de `OpponentScheduler`).").AppendLine();
        md.AppendLine(F($"Réglages de la recherche et des pilotes appris : freinage à {brake:P0} de la capacité mesurée (`BrakeFraction`), couloir {(args.Contains("--pinches") ? "qui garde les étranglements (`KeepPinches`)" : "lissé (historique)")}, rythme de départ de la recherche {startPace:F2} (à 0,85 les tours de départ sortent des limites de piste ou sont perdus : voir le diagnostic).")).AppendLine();
        md.AppendLine($"Capacité : accélération (à 0 m/s) {capability.AccelerationMps2[0]:F2} m/s², freinage (à 0 m/s) {capability.DecelerationMps2[0]:F2} m/s², "
            + $"G latéral de base {capability.LateralBaseG:F3}, par V² {capability.LateralPerSpeedSqG:E3}, vitesse max {capability.MaxSpeedMps:F1} m/s.").AppendLine();

        // 1. IA actuelle.
        md.AppendLine("## 1. IA actuelle (ligne centrée, rythme 0,8, 1 tour d'échauffement, 3 tours lancés)").AppendLine();
        AiDriver Current() => new(in specs, RacingLine.Constant(new DrivableCorridor(stage), 0), capability, CurrentPace);
        StintRun currentPlayer = Stint("IA actuelle, modèle du joueur", stage, in specs, Current(), 1, 3, player, md);
        StintRun currentOpponent = Stint("IA actuelle, modèle des adversaires", stage, in specs, Current(), 1, 3, opponent, md);
        md.AppendLine();
        if (!args.Contains("--skip-diagnostic")) Diagnostic(md, stage, in specs, capability, opponent);

        // 2. Recherche.
        md.AppendLine("## 2. Recherche (Learning, 30 itérations, sans plafond de temps, modèle des adversaires)").AppendLine();
        Console.WriteLine("Recherche en cours...");
        Stopwatch watch = Stopwatch.StartNew();
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability, new OptimalLapOptions
        {
            Method = OptimalLapMethod.Learning, MaxIterations = 30, MaxSeconds = double.PositiveInfinity, Seed = 0,
            Limits = TrackLimits.Curbs, Run = new LapRunOptions { OpponentModel = true }, BrakeFraction = brake, StartPace = startPace, Corridor = new CorridorOptions { KeepPinches = args.Contains("--pinches") },
        });
        watch.Stop();
        md.AppendLine("| Valide | Tour (s) | Tour régulier (s) | Itérations | Évaluations | Arrêt | Durée (s) | Rythme | Écart max à la ligne (m) |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|");
        md.AppendLine(F($"| {result.Valid} | {result.LapSeconds:F3} | {result.RegularSeconds:F3} | {result.Iterations} | {result.Evaluations} | {result.StopReason} | {result.ElapsedSeconds:F0} | {result.Pace:F3} | {result.MaxOffLineMeters:F2} |")).AppendLine();
        if (args.Contains("--search-history"))
            foreach (OptimalLapStep step in result.History) Console.WriteLine(F($"  it {step.Iteration,2} {step.Kind,-10} {step.Seconds,8:F2} s valide {step.Valid} échelle moyenne {step.MeanScale:F3}"));
        Console.WriteLine(F($"Recherche : valide {result.Valid}, tour {result.LapSeconds:F3} s, {result.ElapsedSeconds:F0} s."));
        if (!result.Valid)
        {
            md.AppendLine("**Aucun tour valide : les mesures 3, 4 et 6 sont omises.** Diagnostic : l'IA actuelle (ligne centrée) à plusieurs rythmes, 1 tour d'échauffement et 1 tour lancé, modèle du joueur puis des adversaires.").AppendLine();
            foreach (float pace in new[] { .5f, .6f, .7f })
                foreach ((string name, LapRunOptions options) in new[] { ("joueur", player), ("adversaires", opponent) })
                {
                    AiDriver probe = new(in specs, RacingLine.Constant(new DrivableCorridor(stage), 0), capability, pace);
                    LapRun run = LapSimulation.Run(stage, in specs, probe, 1, options);
                    md.AppendLine(F($"- Rythme {pace:F1}, modèle du {name} : valide {run.Valid}, tour {run.Seconds:F2} s, raison de perte {run.FailureReason ?? "aucune"}, nœud {run.FailureNode}, excès hors limites max {run.MaxLimitExcessMeters:F2} m"));
                }
            md.AppendLine();
            Cost(md, stage, in specs);
            Exclusion(md);
            Write(output, md);
            return 0;
        }

        // 3. Dix tours du pilote appris.
        md.AppendLine("## 3. Pilote appris (1 tour d'échauffement, 10 tours lancés)").AppendLine();
        AiDriver Learned(WetGripField? wet = null, float factor = 1f) =>
            new(in specs, new RacingLine(result.CreateCorridor(stage), result.LineOffsets), result.Capability, result.Pace * factor, result.SpeedScale, wet, brake);
        StintRun learnedOpponent = Stint("Appris, modèle des adversaires", stage, in specs, Learned(), result.WarmupLaps, 10, opponent, md);
        StintRun learnedPlayer = Stint("Appris, modèle du joueur", stage, in specs, Learned(), result.WarmupLaps, 10, player, md);
        md.AppendLine();

        // 4. Sensibilité au rythme.
        md.AppendLine("## 4. Rythme multiplié par f (1 tour d'échauffement, 2 tours lancés, modèle des adversaires)").AppendLine();
        float[] factors = [.90f, .92f, .94f, .96f, .98f, 1.00f];
        double[] best = new double[factors.Length];
        md.AppendLine("| f | Meilleur tour T(f) (s) | Perdu | r(f) = T(f)/T(1) |").AppendLine("|---|---|---|---|");
        for (int i = 0; i < factors.Length; i++)
        {
            StintRun run = LapSimulation.RunStint(stage, in specs, Learned(factor: factors[i]), 1, 2, opponent);
            best[i] = run.LapSeconds.Count > 0 ? run.LapSeconds.Min() : double.NaN;
            Console.WriteLine(F($"f = {factors[i]:F2} : {best[i]:F3} s"));
        }
        double reference = best[^1];
        double numerator = 0, denominator = 0, worst = 0;
        for (int i = 0; i < factors.Length - 1; i++)
        {
            double r = best[i] / reference, x = 1 - factors[i];
            numerator += (r - 1) * x;
            denominator += x * x;
        }
        double slope = numerator / denominator;
        for (int i = 0; i < factors.Length; i++)
        {
            double r = best[i] / reference;
            worst = Math.Max(worst, Math.Abs(r - (1 + slope * (1 - factors[i]))));
            md.AppendLine(F($"| {factors[i]:F2} | {best[i]:F3} | {(double.IsNaN(best[i]) ? "oui" : "non")} | {r:F4} |"));
        }
        md.AppendLine().AppendLine(F($"Ajustement r(f) = 1 + S·(1 − f), moindres carrés : **S = {slope:F3}**, écart maximal de l'ajustement {worst:F4}.")).AppendLine();

        // 5. Coût du repli.
        Cost(md, stage, in specs);

        // 6. Pluie.
        md.AppendLine("## 6. Pluie (pilote appris, 3 tours lancés, modèle des adversaires, pluie constante de 50 mm/h, mêmes pneus secs)").AppendLine();
        StageSetup wetStage = stage.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        TrackWaterState water = wetStage.CreateWater()!;
        RacingLine wetLine = new(result.CreateCorridor(wetStage), result.LineOffsets);
        WetGripField field = new(wetLine, water, in specs);
        AiDriver wetDriver = new(in specs, wetLine, result.Capability, result.Pace, result.SpeedScale, field, brake);
        StintRun rain = Stint("Appris sous la pluie", wetStage, in specs, wetDriver, result.WarmupLaps, 3, opponent, md, water: water);
        md.AppendLine();

        // 7. Exclusion de Sebring.
        Exclusion(md);
        Write(output, md);
        _ = (currentPlayer, currentOpponent, learnedOpponent, learnedPlayer, rain, watch);
        return 0;
    }

    /// <summary>Where and why the centred line, then the optimiser line, lose control, for a few settings of the driver and of the corridor (1 warm-up lap, 1 timed lap, opponent model).</summary>
    private static void Diagnostic(StringBuilder md, StageSetup stage, in VehicleSpecs specs, DriverCapability capability, LapRunOptions opponent)
    {
        md.AppendLine("## Diagnostic : où et pourquoi l'IA perd le contrôle").AppendLine();
        md.AppendLine("Relevés détaillés (vitesse, cible, écart, cap, braquage, saturation et dérive des pneus, charges, matériaux, couloir) : `dotnet run --project src/RacingGame.DevTools -c Release -- --ai-rhythm-diagnostic <fichier.md> --pace <p> --brake <f> [--blend <0..1>] [--pinches] [--probe-from <n> --probe-to <n>]`.").AppendLine();
        md.AppendLine("| Ligne | Couloir | Freinage | Rythme | Résultat |").AppendLine("|---|---|---|---|---|");
        LineOptimization? plain = null, kept = null;
        VehicleSpecs captured = specs;
        foreach ((string label, bool optimiser, bool pinches, float brakeFraction, float pace) in new[]
        {
            ("centrée", false, false, 1f, .8f), ("centrée", false, false, .9f, .8f), ("centrée", false, false, .85f, .8f), ("centrée", false, false, .85f, .85f),
            ("optimiseur", true, false, .85f, .85f), ("optimiseur", true, true, 1f, .85f), ("optimiseur", true, true, .9f, .85f), ("optimiseur", true, true, .85f, .85f),
        })
        {
            DrivableCorridor corridor = optimiser
                ? new DrivableCorridor(stage, TrackLimits.Curbs.ToCorridorOptions(in captured, new CorridorOptions { KeepPinches = pinches }))
                : new DrivableCorridor(stage);
            RacingLine line = RacingLine.Constant(corridor, 0);
            if (optimiser)
            {
                LineOptimization found = pinches ? kept ??= LineOptimizer.Optimize(corridor, capability) : plain ??= LineOptimizer.Optimize(corridor, capability);
                line = new RacingLine(corridor, found.Line.Offsets);
            }
            AiDriver driver = new(in captured, line, capability, pace, brakeFraction: brakeFraction);
            StintRun run = LapSimulation.RunStint(stage, in captured, driver, 0, 1, opponent);
            string result = run.Lost ? $"perdu au nœud {run.LostAtNode} ({run.LossReason})" : F($"tour de {run.LapSeconds[0]:F1} s, écart max {run.MaxOffLineMeters:F2} m, hors limites {run.LimitExcessLaps}");
            string row = F($"| {label} | {(optimiser ? (pinches ? "Curbs, étranglements gardés" : "Curbs, lissé") : "par défaut")} | {brakeFraction:P0} | {pace:F2} | {result} |");
            md.AppendLine(row);
            Console.WriteLine(row);
        }
        md.AppendLine();
        md.Append("\nCauses mesurées (relevés de `--ai-rhythm-diagnostic`, Cup, ligne centrée, rythme 0,7 à 0,85, modèles du joueur et des adversaires, résultats identiques) :\n\n1. **Freinage à 100 % de la capacité mesurée (nœuds 521-546 et 773-793, la perte du relais à 0,8 sans correction).** Le rythme ne réduit que la vitesse de virage du profil ; la décélération reste celle mesurée en ligne droite (14,2 m/s² à l'arrêt). Au freinage de 195 à 58 km/h avant l'épingle du nœud 546, les pneus avant sont saturés (saturation de la brosse 1,00) : Fx = -5,2 kN pour Fz = 5,6 kN, force latérale de -0,4 kN pour 2,6° de dérive. Le braquage ne produit plus de force : l'écart à la ligne passe de 0,1 à 1,4 m en 1,2 s (cap -4°), la roue avant gauche touche l'herbe au nœud 534, l'arrière décroche (dérive de 17 à 44°) et la voiture part en tête-à-queue à 62 km/h (t = 77,8 s, braquage de 4,6 rad au volant, en butée de vitesse). Même séquence aux nœuds 773-793 (dérive avant jusqu'à 13° de 187 à 102 km/h). À 90 % de la capacité le nœud 546 passe mais pas le 793 ; à 85 % les deux passent.\n2. **Étranglement du couloir au nœud 1110 (mur des stands).** Une sonde de 0,4 m de rayon rencontre un obstacle à 1,55 m à gauche de l'axe, mais la limite du couloir est la moyenne mobile de 7 nœuds du balayage (`DrivableCorridor.Smooth`) : elle laisse le centre de la voiture à -0,90 m alors que la portée brute est de -0,05 m. L'IA suit sa ligne avec 0,5 à 0,9 m d'erreur vers l'extérieur de la longue courbe à droite des nœuds 1070-1108 (135 à 145 km/h, 0,8 g, sans compensation du sous-virage), et heurte le mur (139 à 27 km/h en 0,13 s). Avec `CorridorOptions.KeepPinches` la limite redevient celle de l'obstacle et la ligne de l'optimiseur boucle à 0,85 (tableau).\n3. **Suivi de la ligne médiocre à 0,85.** Sur la ligne de l'optimiseur le centre de la voiture est à plus de 0,3 m de la ligne 65 % du temps, à plus de 1 m 20 % du temps (jusqu'à 2,5 m au nœud 84), et sort des limites de 1 m aux nœuds 198-200 et 403-405 : aucune ligne de l'optimiseur n'est valide à 0,6 ou 0,85, seule la ligne centrée l'est, une fois les vitesses apprises. Non corrigé ici.\n4. **Ni la physique ni les données du circuit ne sont en cause** : le mur est à sa place, et les mêmes laps passent à 0,5 (206 s) ou avec les deux réglages ci-dessus. Corrections dans le module IA, toutes optionnelles (sans elles `AiDriver`, `SpeedProfile` et `DrivableCorridor` restent identiques au bit près) : `AiDriver(..., brakeFraction)`, `SpeedProfile.Compute/Fill(..., brakeFraction)`, `OptimalLapOptions.BrakeFraction`, `SpeedProfile.RobustBrakeFraction` = 0,85, `CorridorOptions.KeepPinches`.\n");
    }

    private static void Cost(StringBuilder md, StageSetup stage, in VehicleSpecs specs)
    {
        md.AppendLine("## 5. Coût du repli (sans cache)").AppendLine();
        Stopwatch step = Stopwatch.StartNew();
        CalibrationEnvelope.Envelope envelope = CalibrationEnvelope.MeasureEnvelope(specs);
        double capabilitySeconds = step.Elapsed.TotalSeconds;
        DriverCapability measured = new(envelope.AccelerationMps2, envelope.DecelerationMps2, envelope.LateralBaseG, envelope.LateralPerSpeedSqG, envelope.MaxSpeedMps);
        DrivableCorridor curbs = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
        step.Restart();
        LineOptimization optimised = LineOptimizer.Optimize(curbs, measured);
        double optimiserSeconds = step.Elapsed.TotalSeconds;
        md.AppendLine(F($"- Capacité (`CalibrationEnvelope.MeasureEnvelope`) : {capabilitySeconds:F2} s.")).AppendLine(F($"- `LineOptimizer.Optimize` ({curbs.Count} nœuds) : {optimiserSeconds:F2} s."));
        md.AppendLine(F($"- Total du repli : {capabilitySeconds + optimiserSeconds:F2} s ({optimised.Line.Offsets.Count} décalages).")).AppendLine();
    }

    private static void Exclusion(StringBuilder md)
    {
        md.AppendLine("## 7. Exclusion de Sebring de `VerifyUpToDate`").AppendLine();
        md.AppendLine("`git log -S \"sebringDirectory\"` : introduite par le commit `1d90a295` (« fix perfs », 2026-12-09), sans motif écrit, dans le même commit qui retire de la suite "
            + "les scénarios du tour optimal à Sebring (recherches de plusieurs minutes) : l'exclusion évite de rendre la suite dépendante de fichiers `sebring/*.optimal.json` non régénérés.");
    }

    private static StintRun Stint(string label, StageSetup stage, in VehicleSpecs specs, AiDriver driver, int warmup, int laps, LapRunOptions options, StringBuilder md, TrackWaterState? water = null)
    {
        Stopwatch watch = Stopwatch.StartNew();
        StintRun run = LapSimulation.RunStint(stage, in specs, driver, warmup, laps, options, water: water);
        string times = string.Join(" ; ", run.LapSeconds.Select(t => t.ToString("F3", CultureInfo.InvariantCulture)));
        string loss = run.Lost ? $"perdu au tour {run.LostAtLap} ({run.LossReason})" : "sans perte";
        string line = F($"- {label} : {times} s ; {loss} ; tours hors limites {run.LimitExcessLaps} ; écart max à la ligne {run.MaxOffLineMeters:F2} m ({watch.Elapsed.TotalSeconds:F0} s de calcul)");
        md.AppendLine(line);
        Console.WriteLine(line);
        return run;
    }

    private static string F(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static void Write(string output, StringBuilder md)
    {
        if (Path.GetDirectoryName(Path.GetFullPath(output)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        File.WriteAllBytes(output, new UTF8Encoding(false).GetBytes(md.ToString()));
        Console.WriteLine($"Rapport écrit : {output}");
    }

    private static string? FindContent()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "content");
                if (Directory.Exists(Path.Combine(candidate, "vehicles")) && Directory.Exists(Path.Combine(candidate, "stages"))) return candidate;
            }
        return null;
    }
}
