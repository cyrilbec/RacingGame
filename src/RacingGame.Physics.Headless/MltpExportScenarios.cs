using System.Text.Json;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Contrôles de l'export MLTP : piste (couloir, courbure, gauche > droite) et identification (appui, skidpad, g-g-v).</summary>
internal static class MltpExportScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void VerifyTrack(StageSetup stage, string stageId, in VehicleSpecs specs)
    {
        JsonElement track = JsonSerializer.SerializeToElement(MltpExport.Track(stageId, stage, in specs), MltpExport.Json);
        DrivableCorridor corridor = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
        JsonElement nodes = track.GetProperty("nodes");
        Require(track.GetProperty("schemaVersion").GetInt32() == 1 && track.GetProperty("loop").GetBoolean() == corridor.IsLoop && corridor.IsLoop,
            "track.json : version 1, boucle comme le couloir (Imola est une boucle)");
        Require(nodes.GetArrayLength() == corridor.Count, $"track.json : {nodes.GetArrayLength()} nœuds pour {corridor.Count} au couloir");
        Require(MathF.Abs(track.GetProperty("spacingMeters").GetSingle() - corridor.SpacingMeters) < 1e-4f && track.GetProperty("limits").GetString() == "Curbs" &&
                MathF.Abs(track.GetProperty("carHalfWidthMeters").GetSingle() - TrackLimitsExtensions.CarHalfWidthMeters(in specs)) < 1e-5f,
            "track.json : pas, règle Curbs et demi-largeur de voiture");
        double turn = 0;
        float previousS = -1f;
        int i = 0;
        foreach (JsonElement node in nodes.EnumerateArray())
        {
            float s = node.GetProperty("s").GetSingle(), left = node.GetProperty("left").GetSingle(), right = node.GetProperty("right").GetSingle();
            Require(s > previousS && MathF.Abs(s - i * corridor.SpacingMeters) < 1e-2f, $"nœud {i} : stations croissantes au pas du couloir");
            Require(left > right, $"nœud {i} : left ({left:F2}) doit dépasser right ({right:F2})");
            Require(MathF.Abs(left + corridor.LowerOffset(i)) < 1e-5f && MathF.Abs(right + corridor.UpperOffset(i)) < 1e-5f, $"nœud {i} : limites égales à celles du couloir (signe inversé)");
            foreach (string key in new[] { "x", "y", "z", "heading", "curvature", "slope", "bank" })
                Require(float.IsFinite(node.GetProperty(key).GetSingle()), $"nœud {i} : {key} fini");
            turn += node.GetProperty("curvature").GetSingle() * corridor.SpacingMeters;
            previousS = s;
            i++;
        }
        Console.WriteLine($"  export piste : {corridor.Count} nœuds, courbure intégrée {turn:F4} rad (2π = {2 * Math.PI:F4})");
        Require(Math.Abs(turn / (2 * Math.PI) - 1) < .01, $"courbure intégrée {turn:F4} rad : 2π à 1 % près attendu");

        // Lissage de la courbure : un virage connu garde son rayon (ovale de 90 m : plateau à 1/90 ; le noyau dépasse de 7 % sur un échelon de courbure, borne 10 %) et la boucle reste à 2π.
        StageSetup oval = SyntheticStage.Oval(radius: 90f);
        JsonElement ovalTrack = JsonSerializer.SerializeToElement(MltpExport.Track("oval", oval, in specs), MltpExport.Json);
        float[] curvature = ovalTrack.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("curvature").GetSingle()).ToArray();
        float ovalSpacing = ovalTrack.GetProperty("spacingMeters").GetSingle(), smoothing = ovalTrack.GetProperty("curvatureSmoothingMeters").GetSingle();
        Require(smoothing >= 2f * ovalSpacing && smoothing < 120f, $"curvatureSmoothingMeters {smoothing:F0} m hors de [2 pas ; 120 m]");
        float peak = curvature.Max(), plateau = curvature.Count(k => MathF.Abs(k * 90f - 1f) < .01f) * ovalSpacing;
        Console.WriteLine($"  export piste : lissage {smoothing:F0} m, ovale R 90 m : pic {peak * 90f:F4}/R, plateau {plateau:F0} m, intégrale {curvature.Sum() * ovalSpacing / (2 * Math.PI):F5} x 2π");
        Require(peak * 90f < 1.10f && plateau > 1.8f * (MathF.PI * 90f - smoothing), $"ovale R 90 m : plateau de rayon constant attendu (pic {peak * 90f:F4}/R, plateau {plateau:F0} m)");
        Require(Math.Abs(curvature.Sum() * ovalSpacing / (2 * Math.PI) - 1) < .002, "ovale : courbure intégrée 2π à 0,2 % près après lissage");
    }

    public static void VerifyIdentification(string vehicleId, in VehicleSpecs specs)
    {
        InfoTimingBench clock = InfoTimingBench.Start();
        JsonElement ident = JsonSerializer.SerializeToElement(MltpIdentificationRuns.Identify(in specs), MltpExport.Json);
        Console.WriteLine($"  ~ export identification {vehicleId} : {clock.Seconds:F1} s");
        JsonElement warm = ident.GetProperty("warmup");
        Console.WriteLine($"  montée en charge : {warm.GetProperty("seconds").GetSingle():F0} s, pneus {string.Join('/', warm.GetProperty("tireTempC").EnumerateArray().Select(t => t.GetSingle().ToString("F0")))} °C, stabilisée {warm.GetProperty("settled").GetBoolean()}, optimale atteinte {warm.GetProperty("reachedOptimal").GetBoolean()}");
        float[] tires = warm.GetProperty("tireTempC").EnumerateArray().Select(t => t.GetSingle()).ToArray();
        Require(tires.All(t => t > 33f) && (warm.GetProperty("settled").GetBoolean() || warm.GetProperty("reachedOptimal").GetBoolean()),
            $"pneus ni stabilisés ni à leur température optimale ({string.Join('/', tires.Select(t => t.ToString("F0")))} °C)");
        Require(warm.GetProperty("reachedOptimal").GetBoolean(),
            $"pneus partis des couvertures : température optimale attendue atteinte ({string.Join('/', tires.Select(t => t.ToString("F0")))} °C)");

        // Appui : croissant avec v² (rapport appui/v² stable à 15 % près de sa moyenne).
        List<(float V, float Down)> aero = ident.GetProperty("aero").EnumerateArray()
            .Select(a => (a.GetProperty("speedMps").GetSingle(), a.GetProperty("downforceFrontN").GetSingle() + a.GetProperty("downforceRearN").GetSingle())).ToList();
        Require(aero.Count >= 5, $"aéro : {aero.Count} vitesses seulement");
        for (int i = 1; i < aero.Count; i++) Require(aero[i].Down > aero[i - 1].Down, $"aéro : l'appui doit croître avec la vitesse ({aero[i - 1].V:F0} -> {aero[i].V:F0} m/s)");
        float mean = aero.Average(a => a.Down / (a.V * a.V));
        foreach ((float v, float down) in aero)
            Require(MathF.Abs(down / (v * v) / mean - 1f) < .15f, $"aéro : appui/v² à {v:F0} m/s ({down / (v * v):F3}) à plus de 15 % de la moyenne ({mean:F3})");
        foreach (JsonElement a in ident.GetProperty("aero").EnumerateArray())
            Require(a.GetProperty("dragN").GetSingle() > 0f, "aéro : traînée positive");

        JsonElement power = ident.GetProperty("power");
        float[] drive = power.GetProperty("maxDriveForceN").EnumerateArray().Select(e => e.GetSingle()).ToArray();
        float[] brake = power.GetProperty("maxBrakeForceN").EnumerateArray().Select(e => e.GetSingle()).ToArray();
        Require(drive.Length >= 30 && brake.Length >= 30 && drive.Max() > 3000f && brake.Max() > 10000f, $"puissance : {drive.Length} tranches d'entraînement ({drive.Max():F0} N), {brake.Length} de freinage ({brake.Max():F0} N)");

        // Skidpad : un maximum de Fy/Fz par essieu, atteint avant la fin de la rampe pour l'essieu qui limite.
        foreach (JsonElement run in ident.GetProperty("skidpad").EnumerateArray())
        {
            float speed = run.GetProperty("speedMps").GetSingle();
            bool interior = false;
            string detail = "";
            foreach (string axle in new[] { "front", "rear" })
            {
                float[] mu = run.GetProperty(axle).EnumerateArray().Select(s => s.GetProperty("lateralForceN").GetSingle() / s.GetProperty("normalLoadN").GetSingle()).ToArray();
                Require(mu.Length >= 50, $"skidpad {speed:F0} m/s {axle} : {mu.Length} échantillons seulement");
                int top = Array.IndexOf(mu, mu.Max());
                bool peaked = top < mu.Length - 3 && mu[^1] < mu[top] * .995f && mu.Max() > .8f;
                interior |= peaked;
                detail += $" {axle} max {mu.Max():F2} à {top}/{mu.Length}";
            }
            Console.WriteLine($"  skidpad {speed:F0} m/s : pic {run.GetProperty("peakLateralMps2").GetSingle() / 9.80665f:F2} g, rampe {run.GetProperty("rampSeconds").GetSingle():F0} s,{detail}");
            Require(interior, $"skidpad {speed:F0} m/s : aucun essieu n'atteint un maximum de Fy/Fz avant la fin de la rampe ({detail.Trim()})");
        }
        Require(ident.GetProperty("longitudinal").GetProperty("traction").GetProperty("rear").GetArrayLength() > 20 &&
                ident.GetProperty("longitudinal").GetProperty("braking").GetProperty("front").GetArrayLength() > 20, "longitudinal : échantillons de traction et de freinage");

        // g-g-v : l'enveloppe mesurée par MeasureEnvelope, à 2 %.
        CalibrationScenarios.Envelope envelope = CalibrationScenarios.MeasureEnvelope(specs);
        foreach (JsonElement g in ident.GetProperty("ggv").EnumerateArray())
        {
            float v = g.GetProperty("speedMps").GetSingle();
            Close(g.GetProperty("ayMaxMps2").GetSingle(), envelope.LateralMps2(v), $"ggv {v:F0} m/s ay");
            Close(g.GetProperty("axMaxMps2").GetSingle(), envelope.Acceleration(v), $"ggv {v:F0} m/s ax+");
            Close(g.GetProperty("axMinMps2").GetSingle(), -envelope.Deceleration(v), $"ggv {v:F0} m/s ax-");
        }

        // g-g-v mesuré à l'identification (pneus chauds) : ay = pic de force latérale des pneus, ax = accélération lissée des essais de puissance.
        float[] acceleration = power.GetProperty("accelerationMps2").EnumerateArray().Select(e => e.GetSingle()).ToArray();
        Require(acceleration.Length == drive.Length && power.GetProperty("decelerationMps2").GetArrayLength() == brake.Length, "puissance : accélérations mesurées par tranche, comme les forces");
        Require(ident.GetProperty("skidpad").EnumerateArray().Any(r => MathF.Abs(r.GetProperty("speedMps").GetSingle() - 65f) < .1f), "skidpad : une vitesse à 65 m/s (haut du g-g-v)");
        Require(ident.GetProperty("longitudinal").GetProperty("braking").GetProperty("front")[0].TryGetProperty("speedMps", out _), "longitudinal : vitesse de chaque échantillon");
        JsonElement[] warmGgv = ident.GetProperty("ggvWarm").EnumerateArray().ToArray();
        Require(warmGgv.Length == 4, "ggvWarm : quatre vitesses");
        float previousAx = float.MaxValue;
        foreach (JsonElement g in warmGgv)
        {
            float v = g.GetProperty("speedMps").GetSingle(), ay = g.GetProperty("ayMaxMps2").GetSingle(), up = g.GetProperty("axMaxMps2").GetSingle(), down = g.GetProperty("axMinMps2").GetSingle();
            Require(ay is > 12f and < 25f && up > 0f && up < previousAx && down < -10f, $"ggvWarm {v:F0} m/s : ay {ay:F2}, ax+ {up:F2}, ax- {down:F2} hors de la plage attendue ou ax+ non décroissant");
            previousAx = up;
        }
        static void Close(float measured, float reference, string label) =>
            Require(MathF.Abs(measured - reference) <= .02f * MathF.Abs(reference), $"{label} : {measured:F3} contre {reference:F3} (2 % attendu)");
    }
}
