using System.Text.Json;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// <c>--export-mltp --vehicle id --stage id [--out dossier]</c> : écrit <c>track.json</c>, <c>vehicle.json</c> et <c>ident.json</c>
/// (contrat <c>docs/plans/97-tour-optimal/contrat-export.md</c>) dans <c>artifacts/optimal/&lt;stage&gt;/&lt;vehicule&gt;/</c>.
/// Pas de verdict : l'export alimente l'outil Python hors ligne.
/// </summary>
internal static class MltpExport
{
    internal static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = false };

    public static int Run(string vehicleId, in VehicleSpecs specs, string stageId, StageSetup stage, string? outDirectory)
    {
        string directory = Path.GetFullPath(outDirectory ?? Path.Combine("artifacts", "optimal", stageId, vehicleId));
        Directory.CreateDirectory(directory);
        InfoTimingBench clock = InfoTimingBench.Start();
        File.WriteAllText(Path.Combine(directory, "track.json"), JsonSerializer.Serialize(Track(stageId, stage, in specs), Json));
        File.WriteAllText(Path.Combine(directory, "vehicle.json"), JsonSerializer.Serialize(Vehicle(in specs), Json));
        File.WriteAllText(Path.Combine(directory, "ident.json"), JsonSerializer.Serialize(MltpIdentificationRuns.Identify(in specs), Json));
        Console.WriteLine($"Export MLTP : {directory} ({clock.Seconds:F1} s)");
        return 0;
    }

    /// <summary>
    /// Fenêtre de lissage de la courbure (m, nominale : 17 nœuds à 5 m = ±40 m). Ajustement polynomial de degré 2 (Savitzky-Golay, noyau
    /// symétrique de somme 1) : un arc de rayon constant et la somme sur la boucle (2π) restent exacts, les pics de virage ne s'écrasent pas
    /// comme avec une moyenne. Choisie sur la mesure (contrat-export.md) : la courbure brute d'Imola oscille sur les lignes droites
    /// (rms 0,0058 1/m, 34 % de changements de signe entre nœuds) contre 0,0009 à Sebring.
    /// </summary>
    internal const float CurvatureSmoothingMeters = 80f;

    /// <summary>Lissage déterministe (boucle : indices cycliques ; sinon bords répétés) par le noyau c_j = 3(3m²+3m−1−5j²) / ((2m−1)(2m+1)(2m+3)).</summary>
    internal static float[] SmoothCurvature(float[] raw, int half, DrivableCorridor corridor)
    {
        double scale = 3.0 / ((2.0 * half - 1) * (2.0 * half + 1) * (2.0 * half + 3));
        double[] kernel = new double[2 * half + 1];
        for (int j = -half; j <= half; j++) kernel[j + half] = scale * (3.0 * half * half + 3.0 * half - 1 - 5.0 * j * j);
        float[] result = new float[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            double sum = 0;
            for (int j = -half; j <= half; j++) sum += kernel[j + half] * raw[corridor.Index(i + j)];
            result[i] = (float)sum;
        }
        return result;
    }

    /// <summary><c>track.json</c> : couloir Curbs (marge d'une demi-largeur de voiture), repère à gauche positif.</summary>
    public static object Track(string stageId, StageSetup stage, in VehicleSpecs specs)
    {
        DrivableCorridor corridor = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
        RoadAlignment road = stage.Course.Road;
        List<object> nodes = new(corridor.Count);
        RoadFrame[] frames = new RoadFrame[corridor.Count];
        for (int i = 0; i < frames.Length; i++) frames[i] = road.At(corridor.FirstStation + i * corridor.SpacingMeters);
        // Courbure brute : variation du cap sur deux pas (la route importée ne porte pas de courbure) ; la somme sur une boucle vaut 2π.
        float[] raw = new float[corridor.Count];
        for (int i = 0; i < raw.Length; i++)
        {
            RoadFrame before = frames[corridor.Index(i - 1)], after = frames[corridor.Index(i + 1)];
            float turn = MathF.IEEERemainder(MathF.Atan2(after.Forward.Y, after.Forward.X) - MathF.Atan2(before.Forward.Y, before.Forward.X), MathF.Tau);
            raw[i] = turn / ((i == 0 || i == frames.Length - 1) && !corridor.IsLoop ? corridor.SpacingMeters : 2f * corridor.SpacingMeters);
        }
        int half = Math.Max(1, (int)MathF.Round(CurvatureSmoothingMeters / (2f * corridor.SpacingMeters)));
        float[] smooth = SmoothCurvature(raw, half, corridor);
        for (int i = 0; i < corridor.Count; i++)
        {
            RoadFrame frame = frames[i];
            nodes.Add(new
            {
                s = i * corridor.SpacingMeters,
                x = frame.Center.X,
                y = frame.Center.Y,
                z = frame.Center.Z,
                heading = MathF.Atan2(frame.Forward.Y, frame.Forward.X),
                curvature = smooth[i],
                slope = MathF.Asin(Math.Clamp(corridor.Grade(i), -1f, 1f)),
                bank = frame.Bank,
                left = -corridor.LowerOffset(i),
                right = -corridor.UpperOffset(i),
            });
        }
        return new
        {
            schemaVersion = 1, stageId, loop = corridor.IsLoop, spacingMeters = corridor.SpacingMeters,
            limits = "Curbs", carHalfWidthMeters = TrackLimitsExtensions.CarHalfWidthMeters(in specs),
            curvatureSmoothingMeters = (2 * half + 1) * corridor.SpacingMeters, nodes,
        };
    }

    /// <summary>
    /// Lit <c>trajectory.json</c> (sortie de <c>mltp.py</c>, contrat-trajectoire.md) comme une <see cref="OptimalTrajectory"/> de départ pour le
    /// pilote à anticipation : ligne <c>−n</c> (le couloir compte à droite), vitesse <c>v</c>, braquage au volant <c>δ·SR</c>, courbure de la ligne,
    /// commande longitudinale <c>(fd + fb)</c> rapportée à l'effort que la voiture peut donner à cette vitesse (traînée tirée de <c>ax</c> :
    /// <c>m·a_max + traînée</c> à l'accélération, <c>m·d_max − traînée</c> au freinage). Côté outil seulement.
    /// </summary>
    public static OptimalTrajectory ReadTrajectory(string path, DrivableCorridor corridor, in VehicleSpecs specs, DriverCapability capability, float insetMeters = 0f)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(path));
        JsonElement root = document.RootElement, nodes = root.GetProperty("nodes");
        if (nodes.GetArrayLength() != corridor.Count)
            throw new InvalidDataException($"{path} : {nodes.GetArrayLength()} nœuds pour un couloir de {corridor.Count}");
        int count = corridor.Count;
        float[] offsets = new float[count], speed = new float[count], wheel = new float[count], longitudinal = new float[count];
        float mass = specs.MassKg;
        int i = 0;
        foreach (JsonElement node in nodes.EnumerateArray())
        {
            float v = (float)node.GetProperty("v").GetDouble(), net = (float)(node.GetProperty("fd").GetDouble() + node.GetProperty("fb").GetDouble());
            float drag = net - mass * (float)node.GetProperty("ax").GetDouble();
            float line = -(float)node.GetProperty("n").GetDouble(), low = corridor.LowerOffset(i) + insetMeters, high = corridor.UpperOffset(i) - insetMeters;
            offsets[i] = low > high ? (low + high) / 2 : Math.Clamp(line, low, high);
            speed[i] = v;
            wheel[i] = (float)node.GetProperty("delta").GetDouble() * specs.SteeringRatio;
            float limit = net >= 0f ? mass * capability.Acceleration(v) + drag : mass * capability.Deceleration(v) - drag;
            longitudinal[i] = limit > 1f ? Math.Clamp(net / limit, -1f, 1f) : 0f;
            i++;
        }
        return new OptimalTrajectory
        {
            StageId = root.GetProperty("stageId").GetString() ?? "", VehicleId = root.GetProperty("vehicleId").GetString() ?? "",
            SourceHash = "trajectory.json", TheoreticalLapSeconds = root.GetProperty("theoreticalLapSeconds").GetDouble(),
            LineOffsetsMeters = offsets, TargetSpeedMps = speed, SteerFeedforwardRad = wheel, LongitudinalFeedforward = longitudinal,
            ReferenceCurvature = [.. new RacingLine(corridor, offsets).Curvature], Capability = capability,
            LocalOptimality = new OptimalLocalOptimality(0, 0f, 0f, 0f, 0f, 0d),
        };
    }

    /// <summary><c>vehicle.json</c> : les caractéristiques que le modèle à deux voies utilise.</summary>
    public static object Vehicle(in VehicleSpecs specs)
    {
        float front = specs.GetSuspension(true).AntiRollRateNPerMeter, rear = specs.GetSuspension(false).AntiRollRateNPerMeter;
        // Raideur de roulis : barres anti-roulis des deux essieux, à défaut 0,5 (le contrat laisse le repli).
        float roll = front + rear > 0f ? front / (front + rear) : .5f;
        return new
        {
            massKg = specs.MassKg,
            wheelbaseMeters = specs.WheelbaseMeters,
            frontWeightFraction = specs.FrontWeightDistribution,
            cogHeightMeters = specs.CenterOfMassHeightMeters,
            frontTrackMeters = specs.FrontTrackMeters,
            rearTrackMeters = specs.RearTrackMeters,
            yawInertiaKgM2 = specs.InertiaTensorKgM2.Z,
            steeringRatio = specs.SteeringRatio,
            maxSteerWheelRad = specs.EffectiveMaximumRoadWheelAngleRadians * specs.SteeringRatio,
            brakeBiasFront = specs.DefaultFrontBrakeSharePercent / 100f,
            rollStiffnessFrontFraction = roll,
            wheelRadiusMeters = specs.WheelRadiusMeters,
        };
    }
}
