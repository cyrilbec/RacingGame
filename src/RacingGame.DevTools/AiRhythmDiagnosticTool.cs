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
/// <c>--ai-rhythm-diagnostic &lt;fichier.md&gt;</c> (plan 141, prompt 01) : relevés autour de la perte de contrôle de l'IA sur une ligne
/// centrée. Le relais est joué (échauffement puis tours lancés) ; à la perte, le rapport donne la ligne et le couloir autour du nœud
/// perdu, puis les signaux du pilote et des pneus sur les dernières secondes.
/// Options : <c>--vehicle &lt;id&gt;</c>, <c>--stage &lt;id&gt;</c>, <c>--pace &lt;p&gt;</c>, <c>--corridor default|curbs</c>, <c>--model player|opponent</c>, <c>--seconds &lt;s&gt;</c>.
/// </summary>
internal static class AiRhythmDiagnosticTool
{
    public const string Flag = "--ai-rhythm-diagnostic";
    public const string Usage = "         RacingGame.DevTools --ai-rhythm-diagnostic <fichier.md> [--vehicle <id>] [--stage <id>] [--pace <p>] [--corridor default|curbs] [--model player|opponent] [--tires optimal|cold] [--brake <fraction>] [--pinches] [--blend <0 = ligne centrée, 1 = ligne de l'optimiseur>] [--seconds <s>]";

    private readonly record struct Sample(double T, int Node, float X, float Y, float Z, float Speed, float Target, float OffLine, float HeadingError, float YawError,
        float Wheel, float RoadWheel, float Throttle, float LineOffset, float CarOffset, float Lower, float Upper, float Curvature, float SaturationFront, float SaturationRear,
        float SlipFront, float SlipRear, float GripFront, float GripRear, string Surfaces, float LoadFront, float LoadRear, float TireFrontC, float TireRearC, float[] Wheels, float YawRate, float LateralAccel);

    public static int Run(string[] args)
    {
        int at = Array.IndexOf(args, Flag);
        if (at < 0 || at + 1 >= args.Length) { Console.Error.WriteLine($"Fichier de sortie requis.\n{Usage}"); return 2; }
        string output = args[at + 1];
        string vehicleId = Option(args, "--vehicle") ?? "porsche_992_gt3_cup", stageId = Option(args, "--stage") ?? "sebring";
        float pace = float.Parse(Option(args, "--pace") ?? "0.7", CultureInfo.InvariantCulture);
        string corridorKind = Option(args, "--corridor") ?? "default", model = Option(args, "--model") ?? "player";
        float seconds = float.Parse(Option(args, "--seconds") ?? "5", CultureInfo.InvariantCulture);
        string? content = FindContent();
        if (content is null) { Console.Error.WriteLine("Dossier content introuvable depuis le dossier courant."); return 2; }

        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(Path.Combine(content, "vehicles", vehicleId, "vehicle.json")).Physics.ToVehicleSpecs();
        StageSetup stage = HarnessLoader.LoadStage(Path.Combine(content, "stages"), stageId);
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        DrivableCorridor corridor = corridorKind == "curbs" ? new DrivableCorridor(stage, TrackLimits.Curbs.ToCorridorOptions(in specs, new CorridorOptions { KeepPinches = args.Contains("--pinches") })) : new DrivableCorridor(stage, new CorridorOptions { KeepPinches = args.Contains("--pinches") });
        float blend = float.Parse(Option(args, "--blend") ?? "0", CultureInfo.InvariantCulture);
        RacingLine line = blend <= 0 ? RacingLine.Constant(corridor, 0)
            : new RacingLine(corridor, [.. LineOptimizer.Optimize(corridor, capability, new LineOptimizerOptions { InsetMeters = float.Parse(Option(args, "--inset") ?? "0.3", CultureInfo.InvariantCulture) }).Line.Offsets.Select(v => v * blend)]);
        float brake = float.Parse(Option(args, "--brake") ?? "1", CultureInfo.InvariantCulture);
        AiDriver driver = new(in specs, line, capability, pace, brakeFraction: brake);
        float lapMeters = corridor.LengthMeters;

        Queue<Sample> ring = new();
        int keep = Option(args, "--dump-from") is null ? (int)(seconds * 1000f) + 50 : int.MaxValue;
        double[] lapWorst = new double[8];
        long total = 0, over03 = 0, over06 = 0, over10 = 0;
        float maxOff = 0;
        float[] excessByNode = new float[corridor.Count];
        Array.Fill(excessByNode, float.NegativeInfinity);
        int maxOffNode = 0;
        LapRunOptions options = new()
        {
            TireStart = Option(args, "--tires") == "cold" ? null : TireStartConditions.Optimal(in specs, 20f), OpponentModel = model == "opponent",
            StepObserver = step =>
            {
                Sample sample = Capture(step, driver, corridor, line);
                total++;
                excessByNode[sample.Node] = MathF.Max(excessByNode[sample.Node], MathF.Max(sample.CarOffset - sample.Upper, sample.Lower - sample.CarOffset));
                float absOff = MathF.Abs(sample.OffLine);
                if (absOff > .3f) over03++;
                if (absOff > .6f) over06++;
                if (absOff > 1f) over10++;
                if (absOff > maxOff) { maxOff = absOff; maxOffNode = sample.Node; }
                ring.Enqueue(sample);
                if (ring.Count > keep) ring.Dequeue();
            },
        };
        StringBuilder md = new();
        if (Option(args, "--probe-from") is { } probeFrom && Option(args, "--probe-to") is { } probeTo)
        {
            md.AppendLine("## Portée latérale avant obstacle (m depuis l'axe, côté gauche puis droit ; sonde de rayon 0,4 m à la hauteur indiquée au-dessus de la route)").AppendLine();
            md.AppendLine("| Nœud | Limite couloir G/D | Matériau à -1,5 m | Obstacle à 0,15 m G | à 0,4 m G | à 0,65 m G | à 1,0 m G | Obstacle à 0,4 m D |");
            md.AppendLine("|---|---|---|---|---|---|---|---|");
            for (int n = int.Parse(probeFrom, CultureInfo.InvariantCulture); n <= int.Parse(probeTo, CultureInfo.InvariantCulture); n += 2)
            {
                RoadFrame frame = stage.Course.Road.At(corridor.FirstStation + n * corridor.SpacingMeters);
                string Reach(int side, float height)
                {
                    for (float d = .1f; d <= 14f; d += .05f)
                    {
                        Vector2 point = frame.XY + side * d * frame.Right;
                        if (!stage.Terrain.TryQuery(new Vector3(point, frame.Center.Z + .5f), out TrackSurfaceSample sample)) return "-";
                        if (stage.Terrain.TryQueryCollision(new Vector3(point, sample.HeightMeters + height), .4f, out _)) return d.ToString("F2", CultureInfo.InvariantCulture);
                    }
                    return ">14";
                }
                Vector2 probe = frame.XY - 1.5f * frame.Right;
                string material = stage.Terrain.TryQuery(new Vector3(probe, frame.Center.Z + .5f), out TrackSurfaceSample under) ? under.MaterialId.ToString() : "-";
                md.AppendLine(F($"| {n} | {corridor.LowerOffset(n):F2} / {corridor.UpperOffset(n):F2} | {material} | {Reach(-1, .15f)} | {Reach(-1, .4f)} | {Reach(-1, .65f)} | {Reach(-1, 1f)} | {Reach(1, .4f)} |"));
            }
            md.AppendLine();
        }
        StintRun run = LapSimulation.RunStint(stage, in specs, driver, 1, 3, options);

        md.AppendLine(F($"# Diagnostic de l'IA : {vehicleId} à {stageId}, rythme {pace:F2}, freinage {brake:F2}, ligne {blend:F1}, couloir {corridorKind}, modèle {model}")).AppendLine();
        md.AppendLine(F($"Ligne ({(blend <= 0 ? "centrée, décalage 0" : $"optimiseur × {blend:F1}")}), échauffement 1 tour, 3 tours lancés ; couloir de {corridor.Count} nœuds, tour de {lapMeters:F0} m. ") + F($"Tours rendus : {string.Join(" ; ", run.LapSeconds.Select(t => t.ToString("F2", CultureInfo.InvariantCulture)))} s. ") + F($"Perte : {(run.Lost ? $"{run.LossReason} au tour {run.LostAtLap}" : "aucune")}. Écart maximal à la ligne {run.MaxOffLineMeters:F2} m ; tours hors limites {run.LimitExcessLaps}. ") + F($"Limite de vitesse de braquage du pilote : {driver.MaxWheelRateRadPerSec:F1} rad/s au volant.")).AppendLine();
        md.AppendLine(F($"Suivi de la ligne sur tout le relais : écart maximal {maxOff:F2} m (nœud {maxOffNode}) ; part du temps au-delà de 0,3 m {100.0 * over03 / Math.Max(1, total):F1} %, 0,6 m {100.0 * over06 / Math.Max(1, total):F1} %, 1 m {100.0 * over10 / Math.Max(1, total):F1} %.")).AppendLine();
        md.AppendLine("Nœuds où le centre de la voiture va le plus loin au-delà des limites du couloir : " + string.Join(" ; ",
            Enumerable.Range(0, excessByNode.Length).OrderByDescending(n => excessByNode[n]).Take(6).Select(n => F($"{n} ({excessByNode[n]:F2} m)")))).AppendLine();
        Console.WriteLine(F($"Rythme {pace:F2} {corridorKind} {model} : tours {run.LapSeconds.Count}, perte {run.LossReason ?? "aucune"} au tour {run.LostAtLap}."));
        if (Option(args, "--dump-from") is { } from && Option(args, "--dump-to") is { } to)
        {
            int a = int.Parse(from, CultureInfo.InvariantCulture), b = int.Parse(to, CultureInfo.InvariantCulture);
            md.AppendLine(F($"## Relevé des nœuds {a} à {b} (un relevé tous les 50 ms)")).AppendLine();
            md.AppendLine("| t (s) | Nœud | Vitesse (km/h) | Cible (km/h) | Écart ligne (m) | Pos. dans couloir (m) | Cap err. (deg) | Lacet err. (rad/s) | Volant (rad) | Braq. roues (deg) | Gaz | Satur. AV/AR | Glis. AV/AR (deg) | Pneus AV/AR (°C) |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            Sample[] all = [.. ring];
            for (int i = 0; i < all.Length; i += 50)
            {
                Sample s = all[i];
                if (s.Node < a || s.Node > b) continue;
                md.AppendLine(F($"| {s.T:F2} | {s.Node} | {s.Speed * 3.6f:F0} | {s.Target * 3.6f:F0} | {s.OffLine:F2} | {s.CarOffset:F2} ({s.Lower:F1}..{s.Upper:F1}) | {s.HeadingError * 180f / MathF.PI:F1} | {s.YawError:F2} | {s.Wheel:F2} | {s.RoadWheel * 180f / MathF.PI:F1} | {s.Throttle:F2} | {s.SaturationFront:F2}/{s.SaturationRear:F2} | {s.SlipFront * 180f / MathF.PI:F1}/{s.SlipRear * 180f / MathF.PI:F1} | {s.TireFrontC:F0}/{s.TireRearC:F0} |"));
            }
            md.AppendLine();
        }
        if (!run.Lost || ring.Count == 0) { Write(output, md); return 0; }

        Sample[] samples = [.. ring];
        Sample last = samples[^1];
        int node = last.Node;
        md.AppendLine(F($"## Nœud perdu : {node} (t = {last.T:F2} s, vitesse {last.Speed * 3.6f:F0} km/h, cible {last.Target * 3.6f:F0} km/h, écart {last.OffLine:F2} m)")).AppendLine();

        md.AppendLine("### Ligne et couloir autour du nœud").AppendLine();
        md.AppendLine("| Nœud | Décalage ligne (m) | Limite basse (m) | Limite haute (m) | Largeur (m) | Courbure ligne (1/m) | Rayon (m) | Vitesse cible (km/h) | Pente | Cap ligne (deg) |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        for (int n = node - 40; n <= node + 6; n += 2)
        {
            int i = corridor.Index(n);
            Vector2 along = line.Points[corridor.Index(i + 1)] - line.Points[corridor.Index(i - 1)];
            float curvature = line.Curvature[i];
            md.AppendLine(F($"| {i} | {line.Offsets[i]:F2} | {corridor.LowerOffset(i):F2} | {corridor.UpperOffset(i):F2} | {corridor.UpperOffset(i) - corridor.LowerOffset(i):F2} | {curvature:F4} | ") + F($"{(MathF.Abs(curvature) > 1e-5f ? 1f / MathF.Abs(curvature) : 0f):F0} | {driver.TargetSpeeds[i] * 3.6f:F0} | {corridor.Grade(i):F3} | {MathF.Atan2(along.Y, along.X) * 180f / MathF.PI:F1} |"));
        }
        md.AppendLine();

        md.AppendLine(F($"### Pilote et pneus sur les {seconds:F0} dernières secondes (un relevé tous les 50 ms ; satur. = saturation de la brosse, glis. = dérive en degrés)")).AppendLine();
        md.AppendLine("| t (s) | Nœud | Vitesse (km/h) | Cible (km/h) | Écart ligne (m) | Pos. dans couloir (m) | Cap err. (deg) | Lacet err. (rad/s) | Volant (rad) | Vol. dérivé (rad/s) | Braq. roues (deg) | Gaz | Satur. AV/AR | Glis. AV/AR (deg) | Charge AV/AR (kN) | Surfaces AV G D / AR G D | Z (m) | Pneus AV/AR (°C) |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        int stride = 50;
        for (int i = Math.Max(1, samples.Length - 1 - (int)(seconds * 1000f)); i < samples.Length; i += stride)
        {
            Sample s = samples[i];
            float rate = (s.Wheel - samples[i - 1].Wheel) * 1000f;
            md.AppendLine(F($"| {s.T:F2} | {s.Node} | {s.Speed * 3.6f:F0} | {s.Target * 3.6f:F0} | {s.OffLine:F2} | {s.CarOffset:F2} ({s.Lower:F1}..{s.Upper:F1}) | {s.HeadingError * 180f / MathF.PI:F1} | {s.YawError:F2} | ") + F($"{s.Wheel:F2} | {rate:F1} | {s.RoadWheel * 180f / MathF.PI:F1} | {s.Throttle:F2} | {s.SaturationFront:F2}/{s.SaturationRear:F2} | {s.SlipFront * 180f / MathF.PI:F1}/{s.SlipRear * 180f / MathF.PI:F1} | ") + F($"{s.LoadFront / 1000f:F1}/{s.LoadRear / 1000f:F1} | {s.Surfaces} | {s.Z:F2} | {s.TireFrontC:F0}/{s.TireRearC:F0} |"));
        }
        md.AppendLine();

        md.AppendLine("### Forces par roue (FG, FD, AG, AD ; Fx = longitudinale, Fy = latérale, en kN ; Fz = charge en kN ; dérive en degrés ; un relevé tous les 100 ms)").AppendLine();
        md.AppendLine("| t (s) | Nœud | Fx (kN) | Fy (kN) | Fz (kN) | Dérive (deg) | Satur. | Lacet (rad/s) | Accel. lat. (m/s²) |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|");
        for (int i = Math.Max(1, samples.Length - 1 - (int)(seconds * 1000f)); i < samples.Length; i += 100)
        {
            float[] w = samples[i].Wheels;
            string Col(int k, float scale) => string.Join(" ", Enumerable.Range(0, 4).Select(wheel => (w[wheel * 5 + k] * scale).ToString("F1", CultureInfo.InvariantCulture)));
            md.AppendLine(F($"| {samples[i].T:F2} | {samples[i].Node} | {Col(0, .001f)} | {Col(1, .001f)} | {Col(2, .001f)} | {Col(3, 180f / MathF.PI)} | {Col(4, 1f)} | {samples[i].YawRate:F2} | {samples[i].LateralAccel:F1} |"));
        }
        md.AppendLine();

        // Premier instant où l'écart dépasse 1 m, et pic de chaque signal avant la perte.
        int firstOff = Array.FindIndex(samples, s => s.OffLine > 1f);
        if (firstOff >= 0)
            md.AppendLine(F($"L'écart dépasse 1 m à t = {samples[firstOff].T:F2} s (nœud {samples[firstOff].Node}, {samples[firstOff].Speed * 3.6f:F0} km/h pour {samples[firstOff].Target * 3.6f:F0} cible), soit {(last.T - samples[firstOff].T) * 1000:F0} ms avant la perte."));
        float maxRate = 0;
        int atLimit = 0;
        for (int i = 1; i < samples.Length; i++)
        {
            float rate = MathF.Abs(samples[i].Wheel - samples[i - 1].Wheel) * 1000f;
            maxRate = MathF.Max(maxRate, rate);
            if (rate > .97f * driver.MaxWheelRateRadPerSec) atLimit++;
        }
        md.AppendLine(F($"Sur la fenêtre : vitesse de volant maximale {maxRate:F1} rad/s (limite {driver.MaxWheelRateRadPerSec:F1}), {atLimit} pas à la limite sur {samples.Length}, ") + F($"volant maximal {samples.Max(s => MathF.Abs(s.Wheel)):F2} rad, saturation avant maximale {samples.Max(s => s.SaturationFront):F2}, arrière {samples.Max(s => s.SaturationRear):F2}, ") + F($"vitesse minimale / cible la plus faible {samples.Min(s => s.Speed / MathF.Max(1f, s.Target)):F2}."));
        _ = lapWorst;
        Write(output, md);
        return 0;
    }

    private static Sample Capture(PublishedStep step, AiDriver driver, DrivableCorridor corridor, RacingLine line)
    {
        Vector3 position = step.Vehicle.State.PositionMeters;
        int node = driver.NodeIndex;
        Vector2 along = Vector2.Normalize(corridor.Centre(node + 1) - corridor.Centre(node - 1));
        float carOffset = Vector2.Dot(new Vector2(position.X, position.Y) - corridor.Centre(node), new Vector2(along.Y, -along.X));
        PhysicsTelemetry t = step.Telemetry ?? default;
        Vector4? temperatures = step.Vehicle.Presentation.TireTemperatureC;
        float satFront = MathF.Max(t.FrontLeft.TireSaturation, t.FrontRight.TireSaturation), satRear = MathF.Max(t.RearLeft.TireSaturation, t.RearRight.TireSaturation);
        float slipFront = MathF.Max(MathF.Abs(t.FrontLeft.SlipAngleRadians), MathF.Abs(t.FrontRight.SlipAngleRadians));
        float slipRear = MathF.Max(MathF.Abs(t.RearLeft.SlipAngleRadians), MathF.Abs(t.RearRight.SlipAngleRadians));
        float gripFront = MathF.Max(t.FrontLeft.GripUtilization, t.FrontRight.GripUtilization), gripRear = MathF.Max(t.RearLeft.GripUtilization, t.RearRight.GripUtilization);
        string surfaces = $"{Short(t.FrontLeft)} {Short(t.FrontRight)} / {Short(t.RearLeft)} {Short(t.RearRight)}";
        return new Sample(step.SimulationTimeSeconds, node, position.X, position.Y, position.Z, step.Vehicle.State.LinearVelocityMps.Length(), driver.TargetSpeedMps, driver.OffLineMeters,
            driver.HeadingErrorRad, driver.YawErrorRadPerSec, step.SteeringWheelAngleRad, step.Vehicle.Presentation.RoadWheelAngleRad ?? 0f, step.Throttle01, line.Offsets[node],
            carOffset, corridor.LowerOffset(node), corridor.UpperOffset(node), line.Curvature[node], satFront, satRear, slipFront, slipRear, gripFront, gripRear, surfaces,
            MathF.Max(t.FrontLeft.NormalLoadNewtons, t.FrontRight.NormalLoadNewtons), MathF.Max(t.RearLeft.NormalLoadNewtons, t.RearRight.NormalLoadNewtons),
            temperatures is Vector4 c ? MathF.Max(c.X, c.Y) : 0f, temperatures is Vector4 d ? MathF.Max(d.Z, d.W) : 0f,
            [.. new[] { t.FrontLeft, t.FrontRight, t.RearLeft, t.RearRight }.SelectMany(w => new[] { w.LongitudinalForceNewtons, w.LateralForceNewtons, w.NormalLoadNewtons, w.SlipAngleRadians, w.TireSaturation })],
            step.Vehicle.State.AngularVelocityRadPerSec.Z, step.Vehicle.State.AngularVelocityRadPerSec.Z * step.Vehicle.State.LinearVelocityMps.Length());
    }

    private static string Short(in WheelTelemetry wheel) =>
        !wheel.HasContact ? "air" : wheel.SurfaceWeights4To6.Z > .3f ? "vib" : wheel.SurfaceWeights0To3.Z > .3f ? "herbe" : wheel.SurfaceWeights0To3.W > .3f ? "grav" : wheel.SurfaceWeights4To6.X > .3f ? "sable" : "asph";

    private static string? Option(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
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
