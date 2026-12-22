using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.AI;
using RacingGame.Harness;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-pace-lab &lt;fichier.md&gt;</c> (chantier IA, rythme réel) : un tour de l'IA sur une ligne et des réglages donnés, ventilé par zone contre le tour
/// quasi-statique (QSS) du pilote de référence <see cref="LapDriver"/> et contre le profil de vitesse de sa propre ligne.
/// Options : <c>--vehicle</c>, <c>--stage</c>, <c>--line learned|centre|opt|qss</c>, <c>--blend</c>, <c>--pace</c>, <c>--scale learned|none</c>, <c>--brake</c>, <c>--model opponent|player</c>,
/// <c>--laps</c>, <c>--corridor curbs|free</c>, <c>--csv</c>, <c>--sections</c> (tableau par zone) et les options d'expérience de <see cref="PaceLabOptions"/>.
/// </summary>
internal static class AiPaceLabTool
{
    public const string Flag = "--ai-pace-lab";
    public const string Usage = "         RacingGame.DevTools --ai-pace-lab <fichier.md> [--vehicle id] [--stage id] [--line learned|centre|opt|qss] [--blend b] [--pace p] [--scale learned|none] [--brake f] [--model opponent|player] [--laps n] [--corridor curbs|free] [--csv fichier] [--sections] [--tag texte] [--exp ...]";

    private sealed class Nodes(int count)
    {
        public readonly double[] Time = new double[count];
        public readonly float[] MinSpeed = Enumerable.Repeat(float.MaxValue, count).ToArray(), SumSpeed = new float[count], Ay = new float[count], MinAx = new float[count], MaxAx = new float[count],
            AyMean = new float[count], AxMean = new float[count], Brake = new float[count], Throttle = new float[count], Off = new float[count], SatFront = new float[count], SatRear = new float[count], Target = new float[count], SlipRatioRear = new float[count];
        public readonly int[] Steps = new int[count];
    }

    public static int Run(string[] args)
    {
        int at = Array.IndexOf(args, Flag);
        if (at < 0 || at + 1 >= args.Length) { Console.Error.WriteLine($"Fichier de sortie requis.\n{Usage}"); return 2; }
        string output = args[at + 1];
        string vehicleId = Option(args, "--vehicle") ?? "porsche_992_gt3_cup", stageId = Option(args, "--stage") ?? "sebring";
        string lineKind = Option(args, "--line") ?? "learned", scaleKind = Option(args, "--scale") ?? "learned", model = Option(args, "--model") ?? "opponent";
        string corridorKind = Option(args, "--corridor") ?? "curbs";
        float blend = Float(args, "--blend", 1f);
        int laps = (int)Float(args, "--laps", 3f);
        string? content = FindContent();
        if (content is null) { Console.Error.WriteLine("Dossier content introuvable."); return 2; }

        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(Path.Combine(content, "vehicles", vehicleId, "vehicle.json")).Physics.ToVehicleSpecs();
        StageSetup stage = HarnessLoader.LoadStage(Path.Combine(content, "stages"), stageId);
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        LearnedLine? learned = lineKind == "learned" || scaleKind == "learned"
            ? LearnedLineFile.Load(LearnedLineFile.PathFor(Path.Combine(content, "stages"), stageId, vehicleId)) : null;
        CorridorOptions corridorOptions = corridorKind == "free" ? new CorridorOptions() : TrackLimits.Curbs.ToCorridorOptions(in specs);
        if (lineKind == "learned" && learned is not null) corridorOptions = learned.Limits.ToCorridorOptions(in specs);
        if (Option(args, "--margin") is { } margin) corridorOptions = corridorOptions with { EdgeMarginMeters = float.Parse(margin, CultureInfo.InvariantCulture) };
        if (args.Contains("--pinches")) corridorOptions = corridorOptions with { KeepPinches = true };
        DrivableCorridor corridor = new(stage, corridorOptions);

        CalibrationEnvelope.Envelope envelope = CalibrationEnvelope.MeasureEnvelope(specs);
        LapDriver reference = new(stage, specs, envelope);
        RacingLine line = lineKind switch
        {
            "learned" => new RacingLine(corridor, learned!.LineOffsetsMeters),
            "centre" => RacingLine.Constant(corridor, 0),
            "opt" => new RacingLine(corridor, [.. LineOptimizer.Optimize(corridor, capability, new LineOptimizerOptions { InsetMeters = Float(args, "--inset", .3f) }).Line.Offsets.Select(v => v * blend)]),
            "qss" => new RacingLine(corridor, [.. reference.LineOffsets.Select(v => v * blend)]),
            _ => throw new ArgumentException($"Ligne inconnue : {lineKind}"),
        };
        float pace = Float(args, "--pace", learned is not null && lineKind == "learned" ? learned.Pace : .85f);
        IReadOnlyList<float>? scale = scaleKind == "learned" && learned is not null ? learned.SpeedScale : null;
        float brake = Float(args, "--brake", SpeedProfile.RobustBrakeFraction);
        PaceLabOptions experiment = PaceLabOptions.Parse(args);
        AiDriver driver = experiment.CreateDriver(in specs, line, capability, pace, scale, brake);

        if (args.Contains("--learn")) return Learn(args, output, vehicleId, stageId, in specs, stage, capability, experiment: PaceLabOptions.Parse(args), pace, brake, corridorOptions, laps);
        int warm = 1;
        Nodes nodes = new(corridor.Count);
        long previousTick = -1;
        Vector3 previousVelocity = default;
        int sinceAcceleration = 0;
        float ax = 0, ay = 0;
        double previousTime = 0;
        Queue<string> ring = new();
        int ringTick = 0;
        LapRunOptions options = new()
        {
            TireStart = TireStartConditions.Optimal(in specs, 20f), OpponentModel = model == "opponent",
            StepObserver = step =>
            {
                double dt = step.SimulationTimeSeconds - previousTime;
                previousTime = step.SimulationTimeSeconds;
                Vector3 velocity = step.Vehicle.State.LinearVelocityMps;
                if (++sinceAcceleration >= 20)
                {
                    float window = (float)(dt * 20);
                    Vector3 acceleration = (velocity - previousVelocity) / MathF.Max(window, 1e-4f);
                    Vector3 forward = Vector3.Transform(Vector3.UnitX, step.Vehicle.State.Orientation);
                    Vector2 f = Vector2.Normalize(new Vector2(forward.X, forward.Y));
                    ax = acceleration.X * f.X + acceleration.Y * f.Y;
                    ay = MathF.Abs(-acceleration.X * f.Y + acceleration.Y * f.X);
                    previousVelocity = velocity;
                    sinceAcceleration = 0;
                }
                _ = previousTick;
                if (++ringTick % 50 == 0)
                {
                    PhysicsTelemetry? tel = step.Telemetry;
                    ring.Enqueue(F($"| {step.SimulationTimeSeconds:F2} | {driver.NodeIndex} | {velocity.Length() * 3.6f:F0} | {driver.TargetSpeedMps * 3.6f:F0} | {driver.OffLineMeters:F2} | {step.SteeringWheelAngleRad:F2} | {step.Throttle01:F2} | {driver.BrakeCommand:F2} | {Math.Abs(step.Vehicle.State.AngularVelocityRadPerSec.Z) * velocity.Length() / DriverCapability.Gravity:F2} | {driver.FrontSlipRad * 57.3f:F1} | {driver.UndersteerFactor:F2} | {(tel is { } q ? MathF.Max(q.FrontLeft.TireSaturation, q.FrontRight.TireSaturation) : 0):F2} | {(tel is { } r ? MathF.Max(r.RearLeft.TireSaturation, r.RearRight.TireSaturation) : 0):F2} | {driver.HeadingErrorRad * 57.3f:F1} | {driver.YawErrorRadPerSec:F2} |"));
                    if (ring.Count > 100) ring.Dequeue();
                }
                if (driver.LoopsCompleted != warm + 1) return;
                int n = driver.NodeIndex;
                float speed = velocity.Length();
                nodes.Time[n] += dt;
                nodes.Steps[n]++;
                nodes.MinSpeed[n] = MathF.Min(nodes.MinSpeed[n], speed);
                nodes.SumSpeed[n] += speed;
                nodes.Ay[n] = MathF.Max(nodes.Ay[n], ay / DriverCapability.Gravity);
                nodes.AyMean[n] += MathF.Abs(step.Vehicle.State.AngularVelocityRadPerSec.Z) * speed / DriverCapability.Gravity;
                nodes.AxMean[n] += ax / DriverCapability.Gravity;
                nodes.MinAx[n] = MathF.Min(nodes.MinAx[n], ax / DriverCapability.Gravity);
                nodes.MaxAx[n] = MathF.Max(nodes.MaxAx[n], ax / DriverCapability.Gravity);
                nodes.Brake[n] = MathF.Max(nodes.Brake[n], driver.BrakeCommand);
                nodes.Throttle[n] += step.Throttle01;
                nodes.Off[n] = MathF.Max(nodes.Off[n], MathF.Abs(driver.OffLineMeters));
                nodes.Target[n] += driver.TargetSpeedMps;
                if (step.Telemetry is { } t)
                {
                    nodes.SatFront[n] = MathF.Max(nodes.SatFront[n], MathF.Max(t.FrontLeft.TireSaturation, t.FrontRight.TireSaturation));
                    nodes.SatRear[n] = MathF.Max(nodes.SatRear[n], MathF.Max(t.RearLeft.TireSaturation, t.RearRight.TireSaturation));
                    nodes.SlipRatioRear[n] = MathF.Max(nodes.SlipRatioRear[n], MathF.Max(MathF.Abs(t.RearLeft.LongitudinalSlipRatio), MathF.Abs(t.RearRight.LongitudinalSlipRatio)));
                }
            },
        };
        StintRun run = args.Contains("--norun") ? new StintRun { LapSeconds = [] } : LapSimulation.RunStint(stage, in specs, driver, warm, laps, options);

        float[] qssAi = SpeedProfile.Compute(line, capability, 1f, null, 1f);
        float[] qssRef = reference.QuasiSteadySpeeds;
        float qssAiSeconds = SpeedProfile.LapSeconds(corridor, qssAi);
        float[] qssLine = SpeedProfile.Compute(line, capability, 1f, null, SpeedProfile.RobustBrakeFraction);
        float qssLineSeconds = SpeedProfile.LapSeconds(corridor, qssLine);
        float lapLength = corridor.LengthMeters;
        double ai = run.LapSeconds.Count > 0 ? run.LapSeconds[0] : double.NaN;

        StringBuilder md = new();
        md.AppendLine(F($"# Rythme : {vehicleId} à {stageId}, ligne {lineKind}{(lineKind is "opt" or "qss" ? $" ×{blend:F2}" : "")}, rythme {pace:F3}, échelle {scaleKind}, freinage {brake:F2}, modèle {model}, couloir {corridorKind}{(experiment.Any ? $", expérience {experiment.Describe()}" : "")}")).AppendLine();
        string tag = Option(args, "--tag") ?? "";
        md.AppendLine(F($"- Tour de {lapLength:F0} m ({corridor.Count} nœuds). Tours chronométrés : {string.Join(" ; ", run.LapSeconds.Select(t => t.ToString("F3", CultureInfo.InvariantCulture)))} s ; perte : {(run.Lost ? $"{run.LossReason} nœud {run.LostAtNode} tour {run.LostAtLap}" : "aucune")} ; écart max à la ligne {run.MaxOffLineMeters:F2} m ; hors limites {run.LimitExcessLaps}."));
        md.AppendLine(F($"- QSS du pilote de référence (ligne de courbure minimale, bord à 0 m) : {reference.QuasiSteadySeconds:F3} s. QSS de la ligne de l'IA (rythme 1, freinage 1) : {qssAiSeconds:F3} s ; freinage 0,85 : {qssLineSeconds:F3} s."));
        md.AppendLine(F($"- Écart du premier tour : {ai - reference.QuasiSteadySeconds:+0.000;-0.000} s contre le QSS de référence ({(ai / reference.QuasiSteadySeconds - 1):P1}), {ai - qssAiSeconds:+0.000;-0.000} s contre le QSS de sa ligne ({(ai / qssAiSeconds - 1):P1}). {tag}")).AppendLine();
        Console.WriteLine(F($"LAB {vehicleId} {stageId} {lineKind}x{blend:F1} p={pace:F3} b={brake:F2} {scaleKind} {corridorKind}m{corridorOptions.EdgeMarginMeters:F2}{(corridorOptions.KeepPinches ? "P" : "")} {experiment.Describe()} {tag} : tours {string.Join(" ", run.LapSeconds.Select(t => t.ToString("F2", CultureInfo.InvariantCulture)))} perte {(run.Lost ? $"{run.LossReason}@{run.LostAtNode}" : "non")} horsLimites {run.LimitExcessLaps} QSS {reference.QuasiSteadySeconds:F2} QSSligne {qssAiSeconds:F2} écartQSS {(ai / reference.QuasiSteadySeconds - 1):P1}"));

        if (run.Lost)
        {
            md.AppendLine("## Dernières secondes avant la perte (un relevé tous les 50 pas)").AppendLine();
            md.AppendLine("| t | nœud | km/h | cible | écart ligne | volant | gaz | frein | a_y (g) | dérive AV (°) | facteur sous-vir. | sat. AV | sat. AR | cap err (°) | lacet err |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string row in ring) md.AppendLine(row);
            md.AppendLine();
        }
        if (nodes.Steps.Sum() > 0)
        {
            Phases(md, corridor, nodes, qssAi, capability);
            if (args.Contains("--sections")) Sections(md, corridor, line, nodes, qssRef, qssAi, capability);
        }
        if (Option(args, "--csv") is { } csv) WriteCsv(csv, corridor, line, nodes, qssRef, qssAi);
        if (Path.GetDirectoryName(Path.GetFullPath(output)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        File.WriteAllBytes(output, new UTF8Encoding(false).GetBytes(md.ToString()));
        return 0;
    }

    /// <summary>Apprentissage de la ligne et des coefficients par <see cref="OptimalLapSearch"/> avec le pilote réglé, puis relais de tours du pilote appris.</summary>
    private static int Learn(string[] args, string output, string vehicleId, string stageId, in VehicleSpecs specs, StageSetup stage, DriverCapability capability,
        PaceLabOptions experiment, float pace, float brake, CorridorOptions corridorOptions, int laps)
    {
        int iterations = (int)Float(args, "--learn", 20f);
        float[] blends = Option(args, "--blends") is { } list ? [.. list.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture))] : [];
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability, new OptimalLapOptions
        {
            Method = OptimalLapMethod.Learning, MaxIterations = iterations, MaxSeconds = double.PositiveInfinity, Seed = 0, Limits = args.Contains("--free") ? TrackLimits.Free : TrackLimits.Curbs,
            Run = new LapRunOptions { OpponentModel = true }, BrakeFraction = brake, StartPace = pace, RegularPace = pace, Corridor = new CorridorOptions { KeepPinches = corridorOptions.KeepPinches },
            LineBlends = blends, Tuning = experiment.Tuning, GrowthPerIteration = Float(args, "--growth", .03f), SpeedCeiling = Float(args, "--ceiling", 1.04f),
        });
        string steps = string.Join(" ", result.History.Select(h => F($"{h.Iteration}:{h.Kind}:{(h.Valid ? h.Seconds.ToString("F1", CultureInfo.InvariantCulture) : "x")}")));
        StintRun stint = LapSimulation.RunStint(stage, in specs, result.CreateDriver(stage, in specs), result.WarmupLaps, laps,
            new LapRunOptions { OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f) });
        string text = F($"LEARN {vehicleId} {stageId} p={pace:F2} b={brake:F2} {experiment.Describe()} blends={string.Join(",", blends)} : recherche valide {result.Valid} {result.LapSeconds:F2} s (régulier {result.RegularSeconds:F2}), {result.Iterations} it., échelle moyenne {result.SpeedScale.Average():F3}, ")
            + F($"relais {string.Join(" ", stint.LapSeconds.Select(t => t.ToString("F2", CultureInfo.InvariantCulture)))} perte {(stint.Lost ? $"{stint.LossReason}@{stint.LostAtNode}" : "non")}");
        Console.WriteLine(text);
        File.WriteAllText(output, text + "\n" + steps + "\n");
        return 0;
    }

    /// <summary>Temps perdu contre le profil QSS de la ligne de l'IA, par phase (freinage, accélération, vitesse tenue).</summary>
    private static void Phases(StringBuilder md, DrivableCorridor corridor, Nodes nodes, float[] qss, DriverCapability capability)
    {
        int count = corridor.Count;
        float ds = corridor.SpacingMeters;
        double[] qssTime = new double[count];
        string[] phase = new string[count];
        for (int i = 0; i < count; i++)
        {
            float v = qss[i], w = qss[corridor.Index(i + 1)];
            qssTime[i] = 2 * ds / (v + w);
            phase[i] = w < v - .03f ? "freinage" : w > v + .03f ? "accélération" : (v < .6f * capability.MaxSpeedMps ? "virage tenu" : "vitesse de pointe");
        }
        md.AppendLine("## Temps par phase (profil QSS de la ligne de l'IA, rythme 1, freinage 1)").AppendLine();
        md.AppendLine("| Phase | Longueur (m) | QSS (s) | IA (s) | Écart (s) | Vitesse QSS moy. (km/h) | Vitesse IA moy. (km/h) |").AppendLine("|---|---|---|---|---|---|---|");
        foreach (string p in new[] { "freinage", "virage tenu", "accélération", "vitesse de pointe" })
        {
            double q = 0, a = 0;
            int n = 0;
            for (int i = 0; i < count; i++) if (phase[i] == p) { q += qssTime[i]; a += nodes.Time[i]; n++; }
            if (n == 0) continue;
            md.AppendLine(F($"| {p} | {n * ds:F0} | {q:F2} | {a:F2} | {a - q:+0.00;-0.00} | {n * ds / q * 3.6:F0} | {n * ds / a * 3.6:F0} |"));
        }
        md.AppendLine();
    }

    private static void Sections(StringBuilder md, DrivableCorridor corridor, RacingLine line, Nodes nodes, float[] qssRef, float[] qss, DriverCapability capability)
    {
        int count = corridor.Count;
        float ds = corridor.SpacingMeters;
        float vmax = qss.Max();
        List<int> apexes = [];
        const int window = 20;
        for (int i = 0; i < count; i++)
        {
            float v = qss[i];
            if (v > .8f * vmax) continue;
            bool minimum = true;
            for (int k = -window; k <= window && minimum; k++)
                if (k != 0 && qss[corridor.Index(i + k)] < v) minimum = false;
            if (minimum && (apexes.Count == 0 || i - apexes[^1] > window)) apexes.Add(i);
        }
        if (apexes.Count == 0) return;
        double[] qssTime = new double[count];
        for (int i = 0; i < count; i++) qssTime[i] = 2 * ds / (qss[i] + qss[corridor.Index(i + 1)]);
        md.AppendLine("## Zones (un virage par ligne, du point de freinage du précédent à celui-ci ; QSS = profil de la ligne de l'IA à rythme 1)").AppendLine();
        md.AppendLine("| # | Sommet (m) | Zone (m) | QSS vmin | IA vmin | a_y IA (g) | a_y QSS (g) | Δt (s) | Freinage QSS (m avant sommet) | IA (m avant) | Décél. IA max (g) | Vitesse sortie +60 m QSS / IA | Gaz moyen sortie |").AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        double lossTotal = 0;
        for (int k = 0; k < apexes.Count; k++)
        {
            int apex = apexes[k], previous = apexes[(k + apexes.Count - 1) % apexes.Count], next = apexes[(k + 1) % apexes.Count];
            // Début de zone : maximum de vitesse QSS entre le sommet précédent et celui-ci (début du freinage).
            int span = ((apex - previous) % count + count) % count;
            if (span == 0) span = count;
            int startBack = 0;
            float best = -1;
            for (int b = 0; b < span; b++)
            {
                float v = qss[corridor.Index(apex - b)];
                if (v >= best) { best = v; startBack = b; }
            }
            int start = corridor.Index(apex - startBack);
            int nextSpan = ((next - apex) % count + count) % count;
            if (nextSpan == 0) nextSpan = count;
            int nextStartBack = 0;
            float nextBest = -1;
            for (int b = 0; b < nextSpan; b++)
            {
                float v = qss[corridor.Index(next - b)];
                if (v >= nextBest) { nextBest = v; nextStartBack = b; }
            }
            int end = corridor.Index(next - nextStartBack);
            double q = 0, a = 0;
            for (int i = start; i != end; i = corridor.Index(i + 1)) { q += qssTime[i]; a += nodes.Time[i]; }
            lossTotal += a - q;
            float aiMin = float.MaxValue, ayMax = 0, minAx = 0;
            for (int i = corridor.Index(apex - 3); i != corridor.Index(apex + 4); i = corridor.Index(i + 1))
            {
                if (nodes.Steps[i] > 0) aiMin = MathF.Min(aiMin, nodes.MinSpeed[i]);
                if (nodes.Steps[i] > 0) ayMax = MathF.Max(ayMax, nodes.AyMean[i] / nodes.Steps[i]);
            }
            for (int i = start; i != apex; i = corridor.Index(i + 1)) if (nodes.Steps[i] > 0) minAx = MathF.Min(minAx, nodes.AxMean[i] / nodes.Steps[i]);
            float qssAy = qss[apex] * qss[apex] * MathF.Abs(line.Curvature[apex]) / DriverCapability.Gravity;
            // Début du freinage de l'IA : premier nœud, avant le sommet, où la pédale dépasse 0,2 dans la zone.
            int aiBrake = -1;
            for (int b = startBack + 10; b >= 0; b--)
                if (nodes.Brake[corridor.Index(apex - b)] > .2f) { aiBrake = b; break; }
            int exit = corridor.Index(apex + (int)(60 / ds));
            float exitThrottle = 0;
            int exitCount = 0;
            for (int i = apex; i != exit; i = corridor.Index(i + 1)) { if (nodes.Steps[i] > 0) { exitThrottle += nodes.Throttle[i] / nodes.Steps[i]; exitCount++; } }
            float aiExit = nodes.Steps[exit] > 0 ? nodes.SumSpeed[exit] / nodes.Steps[exit] : 0;
            md.AppendLine(F($"| {k + 1} | {apex * ds:F0} | {start * ds:F0}-{end * ds:F0} | {qss[apex] * 3.6f:F0} | {aiMin * 3.6f:F0} | {ayMax:F2} | {qssAy:F2} | {a - q:+0.00;-0.00} | {startBack * ds:F0} | {(aiBrake < 0 ? "-" : (aiBrake * ds).ToString("F0", CultureInfo.InvariantCulture))} | {-minAx:F2} | {qss[exit] * 3.6f:F0} / {aiExit * 3.6f:F0} | {(exitCount > 0 ? exitThrottle / exitCount : 0):F2} |"));
        }
        md.AppendLine().AppendLine(F($"Somme des écarts par zone : {lossTotal:F2} s.")).AppendLine();
    }

    private static void WriteCsv(string path, DrivableCorridor corridor, RacingLine line, Nodes nodes, float[] qssRef, float[] qssAi)
    {
        StringBuilder csv = new("node;station;qssRefKph;qssLineKph;aiMeanKph;aiMinKph;targetKph;ayG;minAxG;maxAxG;brake;throttle;offLine;satFront;satRear;slipRear;curvature;offset\n");
        for (int i = 0; i < corridor.Count; i++)
        {
            int s = Math.Max(1, nodes.Steps[i]);
            csv.Append(F($"{i};{i * corridor.SpacingMeters:F0};{qssRef[i] * 3.6f:F1};{qssAi[i] * 3.6f:F1};{nodes.SumSpeed[i] / s * 3.6f:F1};{(nodes.Steps[i] > 0 ? nodes.MinSpeed[i] : 0) * 3.6f:F1};{nodes.Target[i] / s * 3.6f:F1};{nodes.Ay[i]:F2};{nodes.MinAx[i]:F2};{nodes.MaxAx[i]:F2};{nodes.Brake[i]:F2};{nodes.Throttle[i] / s:F2};{nodes.Off[i]:F2};{nodes.SatFront[i]:F2};{nodes.SatRear[i]:F2};{nodes.SlipRatioRear[i]:F2};{line.Curvature[i]:F5};{line.Offsets[i]:F2}\n"));
        }
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
        File.WriteAllText(path, csv.ToString());
    }

    internal static float Float(string[] args, string name, float fallback) =>
        Option(args, name) is { } text ? float.Parse(text, CultureInfo.InvariantCulture) : fallback;

    internal static string? Option(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string F(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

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

/// <summary>Options d'expérience du banc : <c>--exp clé=valeur,...</c> (voir <see cref="AiDriverTuning"/>) ; sans elle le pilote reste celui du contenu.</summary>
internal sealed record PaceLabOptions(AiDriverTuning? Tuning, string Text)
{
    public bool Any => Tuning is not null;

    public static PaceLabOptions Parse(string[] args)
    {
        string? text = AiPaceLabTool.Option(args, "--exp");
        if (string.IsNullOrWhiteSpace(text)) return new PaceLabOptions(null, "");
        AiDriverTuning t = new();
        foreach (string pair in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=');
            float v = kv.Length > 1 ? float.Parse(kv[1], CultureInfo.InvariantCulture) : 1f;
            t = kv[0] switch
            {
                "hg" => t with { HeadingGain = v },
                "yg" => t with { YawGain = v },
                "cp" => t with { CurvaturePreviewSeconds = v },
                "sp" => t with { SpeedPreviewSeconds = v },
                "us" => t with { UndersteerRadPerMps2 = v },
                "ig" => t with { LateralIntegralGain = v },
                "igl" => t with { LateralIntegralLeakSeconds = v },
                "slip" => t with { SlipGuardMarginDegrees = v },
                "lift" => t with { UndersteerLiftPerSecond = v },
                "rec" => t with { UndersteerRecoverPerSecond = v },
                "floor" => t with { UndersteerLiftFloor = v },
                "wsp" => t with { WheelspinTolerance = v },
                "wsg" => t with { WheelspinGain = v },
                "trail" => t with { TrailBraking = true, TrailBrakingExponent = kv.Length > 1 ? v : 1f },
                "ell" => t with { ThrottleEllipse = v != 0f },
                "ytc" => t with { YawThrottleCut = v },
                "ytt" => t with { YawThrottleThreshold = v },
                "ybc" => t with { YawBrakeCut = v },
                "ybt" => t with { YawBrakeThreshold = v },
                "rsl" => t with { RearSlipLimitDegrees = v },
                "rsg" => t with { RearSlipGain = v },
                "usl" => t with { UndersteerLearnSeconds = v },
                "none" => t,
                _ => throw new ArgumentException($"Option d'expérience inconnue : {kv[0]}"),
            };
        }
        return new PaceLabOptions(t, text);
    }

    public string Describe() => Text;

    public AiDriver CreateDriver(in VehicleSpecs specs, RacingLine line, DriverCapability capability, float pace, IReadOnlyList<float>? scale, float brake) =>
        new(in specs, line, capability, pace, scale, brakeFraction: brake) { Tuning = Tuning };
}
