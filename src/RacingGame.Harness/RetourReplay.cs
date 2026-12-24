using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using RacingGame.Host;
using RacingGame.Host.Report;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Rejoue un signalement (tools/retours/FORMAT.md) avec l'hôte du jeu, sans affichage : écrit <c>telemetrie.csv</c> dans son dossier sur la
/// fenêtre autour du pas signalé et imprime un résumé. Code 0 ; 1 si le rejeu est refusé ou s'écarte du signalement.
/// </summary>
public static class RetourReplay
{
    public const string CsvName = "telemetrie.csv";
    public const double DefaultSecondsBefore = 10d;
    private const float PositionToleranceMeters = .05f, SpeedToleranceKmh = .2f, NearMeters = 100f;
    private const double AccelerationSeconds = .02;
    private const int ChunkBatches = 1000;
    private static readonly string[] Wheels = ["fl", "fr", "rl", "rr"];
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private sealed record Retour(string VehicleId, string StageId, string CreatedAt, string? Commit, long MarkStep, long ReleaseStep,
        Vector3 Position, float SpeedKmh, int Gear, string? Replay);

    private struct Range
    {
        public float Min, Max;
        private bool _set;
        public void Add(float value)
        {
            Min = _set ? MathF.Min(Min, value) : value;
            Max = _set ? MathF.Max(Max, value) : value;
            _set = true;
        }
        public readonly string Text(string format = "F1") => $"{Min.ToString(format, Invariant)} / {Max.ToString(format, Invariant)}";
    }

    private sealed class Extremes
    {
        public Range Station, Speed, Gear, Throttle, Brake, Wheel, Torque, Ax, Ay, Yaw;
        public readonly Range[] Load = new Range[4], SlipRatio = new Range[4], SlipAngle = new Range[4], Tire = new Range[4];
        public readonly SortedSet<string> OffTarmac = new(StringComparer.Ordinal);
        public float NearestMeters = float.PositiveInfinity, NearestSeconds;
        public int NearestIndex;
    }

    /// <param name="folder">Dossier d'un signalement.</param>
    /// <param name="secondsBefore">Début de la fenêtre avant le pas signalé.</param>
    /// <param name="contentRoot">Dossier <c>content/</c> ; null : celui du dépôt ou de <c>RACINGGAME_CONTENT</c>.</param>
    public static int Run(string folder, double secondsBefore, TextWriter output, string? contentRoot = null)
    {
        folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        try
        {
            return Replay(folder, secondsBefore, output, contentRoot);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException
            or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            output.WriteLine($"Rejeu refusé : {exception.Message}");
            return 1;
        }
    }

    private static Retour Read(string folder)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "retour.json")));
        JsonElement root = document.RootElement;
        int version = root.GetProperty("version").GetInt32();
        if (version != ReportDocument.CurrentVersion)
            throw new InvalidDataException($"version de retour.json inconnue : {version} (attendue : {ReportDocument.CurrentVersion}).");
        float[] position = [.. root.GetProperty("positionMeters").EnumerateArray().Select(e => e.GetSingle())];
        if (position.Length != 3) throw new InvalidDataException("positionMeters doit avoir trois valeurs.");
        return new Retour(root.GetProperty("vehicleId").GetString()!, root.GetProperty("stageId").GetString()!,
            root.GetProperty("createdAt").GetString()!, root.GetProperty("commit").GetString(),
            root.GetProperty("markStep").GetInt64(), root.GetProperty("releaseStep").GetInt64(),
            new Vector3(position[0], position[1], position[2]), root.GetProperty("speedKmh").GetSingle(),
            root.GetProperty("gear").GetInt32(), root.GetProperty("replay").GetString());
    }

    private static int Replay(string folder, double secondsBefore, TextWriter output, string? contentRoot)
    {
        Retour retour = Read(folder);
        if (retour.Replay is null) throw new InvalidDataException("ce signalement n'a pas de replay (\"replay\": null).");
        string replayPath = Path.Combine(folder, Path.GetFileName(retour.Replay));
        string root = HostPaths.ResolveContentRoot(contentRoot) ?? throw new InvalidDataException("racine de contenu introuvable.");

        // Réglages jetables : seuls les réglages de simulation du jeu (bord de piste, barrières) changent la physique.
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-retour-"));
        Directory.CreateDirectory(userData);
        try
        {
            CopySimulationSettings(folder, userData);
            DirectoryHostContent content = new(root, userData, HostEngine.Godot);
            if (!HostReplays.TryPrepare(content, replayPath, replayPath, out HostReplayPlayback? playback, out string error) || playback is null)
                throw new InvalidDataException(error);
            if (playback.VehicleId != retour.VehicleId || playback.StageId != retour.StageId)
                throw new InvalidDataException("le replay ne porte ni la voiture ni le circuit de retour.json.");
            if (retour.MarkStep > playback.StepCount)
                throw new InvalidDataException($"le pas signalé {retour.MarkStep} dépasse le replay ({playback.StepCount} pas).");

            using GameHost host = GameHost.Create(new HostOptions
            {
                Content = content, VehicleId = playback.VehicleId, StageId = playback.StageId,
                ReplayPath = replayPath, OfflineStep = true, SkidMarks = false,
            });
            host.Start();
            return Export(folder, secondsBefore, output, host, retour, playback);
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // Le signalement est sous <données utilisateur>/retours/ : les réglages du jeu sont à côté ; sinon ceux des données utilisateur courantes.
    private static void CopySimulationSettings(string folder, string target)
    {
        const string name = "simulation-settings.json";
        string? data = Path.GetDirectoryName(Path.GetDirectoryName(folder));
        string beside = data is null ? "" : Path.Combine(data, "godot", name);
        string source = File.Exists(beside) ? beside : Path.Combine(HostPaths.EngineDirectory(HostEngine.Godot), name);
        if (File.Exists(source)) File.Copy(source, Path.Combine(target, name));
    }

    private static int Export(string folder, double secondsBefore, TextWriter output, GameHost host, Retour retour, HostReplayPlayback playback)
    {
        SimulationRate rate = host.ComposedSession.Session.Rate;
        int perBatch = rate.SubStepsPerBatch;
        double batchSeconds = rate.StepSeconds * perBatch;
        long end = Math.Min(Math.Max(retour.ReleaseStep, retour.MarkStep), playback.StepCount);
        long start = Math.Max(0, retour.MarkStep - (long)Math.Round(secondsBefore * rate.FrequencyHz)) / perBatch * perBatch;
        FrameView view = default;

        // Avant la fenêtre, par paquets : seul le dernier pas de chaque paquet est publié.
        void Advance(long batches)
        {
            long previous = host.LatestStep.Tick;
            host.Tick(batches * batchSeconds, ref view);
            if (host.LatestStep.Tick <= previous)
                throw new InvalidOperationException($"le rejeu n'avance plus au pas {previous}.");
        }
        long warmup = Math.Max(0, start - (long)(AccelerationSeconds * rate.FrequencyHz)) / perBatch * perBatch;
        while (host.LatestStep.Tick < warmup)
            Advance(Math.Min(ChunkBatches, (warmup - host.LatestStep.Tick) / perBatch));

        Extremes extremes = new();
        StringBuilder row = new();
        long rows = 0;
        bool marked = false;
        float positionGap = 0f;
        PublishedStep atMark = default;
        Queue<(long Tick, Vector3 Velocity)> velocities = new();
        string csv = Path.Combine(folder, CsvName);
        using (StreamWriter writer = new(csv))
        {
            writer.WriteLine(Header());
            while (host.LatestStep.Tick < end)
            {
                Advance(1);
                PublishedStep step = host.LatestStep;
                // Accélérations moyennes sur les dernières 20 ms : sur un seul pas, un contact domine tout.
                velocities.Enqueue((step.Tick, step.Vehicle.State.LinearVelocityMps));
                while (velocities.Count > 2 && step.Tick - velocities.Peek().Tick > AccelerationSeconds * rate.FrequencyHz) velocities.Dequeue();
                if (step.Tick >= start)
                {
                    (long since, Vector3 velocity) = velocities.Peek();
                    Vector3 change = step.Tick > since
                        ? (step.Vehicle.State.LinearVelocityMps - velocity) * (rate.FrequencyHz / (float)(step.Tick - since)) : Vector3.Zero;
                    row.Clear();
                    Row(row, in step, change, host, retour.MarkStep, rate.FrequencyHz, extremes);
                    writer.WriteLine(row);
                    rows++;
                }
                if (step.Tick == retour.MarkStep)
                {
                    atMark = step;
                    marked = true;
                }
            }
        }
        if (!marked) throw new InvalidDataException($"le pas signalé {retour.MarkStep} n'a pas été atteint.");

        VehicleState state = atMark.Vehicle.State;
        float speedKmh = state.LinearVelocityMps.Length() * 3.6f;
        positionGap = Vector3.Distance(state.PositionMeters, retour.Position);
        bool same = positionGap <= PositionToleranceMeters && MathF.Abs(speedKmh - retour.SpeedKmh) <= SpeedToleranceKmh && state.Gear == retour.Gear;

        string? commit = ReportDocument.RunningCommit();
        output.WriteLine($"Retour {Path.GetFileName(folder)} : {retour.VehicleId}, {retour.StageId}, {retour.CreatedAt}");
        output.WriteLine($"Replay : {playback.StepCount} pas à {rate.FrequencyHz} Hz ({Number(playback.DurationSeconds, "F1")} s), "
            + $"{host.ComposedSession.Session.PublishedOpponentCount} adversaire(s)");
        output.WriteLine(playback.Verdict == HostReplayVerdict.Exact ? "Compatibilité : exacte"
            : $"AVERTISSEMENT compatibilité : {playback.VerdictMessage}");
        output.WriteLine(commit is not null && commit == retour.Commit ? $"Commit : identique ({Short(commit)}, hors modifications non commitées)"
            : $"AVERTISSEMENT commit : signalement {Short(retour.Commit)}, outil {Short(commit)}");
        output.WriteLine($"Pas signalé {retour.MarkStep} : {(same ? "conforme" : "ÉCART")} ; position à {Number(positionGap, "F3")} m ; "
            + $"{Number(speedKmh, "F1")} km/h (retour {Number(retour.SpeedKmh, "F1")}), rapport {state.Gear} (retour {retour.Gear})");
        output.WriteLine($"Fenêtre : pas {start} à {end} ({Number((start - retour.MarkStep) / (double)rate.FrequencyHz, "F1")} à "
            + $"+{Number((end - retour.MarkStep) / (double)rate.FrequencyHz, "F1")} s), {rows} lignes ; min / max ci-dessous");
        output.WriteLine($"Station : {extremes.Station.Text("F0")} m ; vitesse : {extremes.Speed.Text()} km/h ; rapport : {extremes.Gear.Text("F0")}");
        output.WriteLine($"Gaz : {extremes.Throttle.Text("F2")} ; frein : {extremes.Brake.Text("F2")} ; volant : {extremes.Wheel.Text()} deg");
        output.WriteLine($"Couple de direction : {extremes.Torque.Text()} N.m ; lacet : {extremes.Yaw.Text()} deg/s");
        output.WriteLine($"Accélérations (moyennes 20 ms) : longitudinale {extremes.Ax.Text()} m/s², latérale {extremes.Ay.Text()} m/s²");
        output.WriteLine($"Glissement longitudinal : {PerWheel(extremes.SlipRatio, "F2")}");
        output.WriteLine($"Dérive (deg) : {PerWheel(extremes.SlipAngle, "F1")}");
        output.WriteLine($"Charge (N) : {PerWheel(extremes.Load, "F0")}");
        output.WriteLine($"Température pneus (°C) : {PerWheel(extremes.Tire, "F0")}");
        output.WriteLine($"Surfaces hors bitume sec : {(extremes.OffTarmac.Count == 0 ? "aucune" : string.Join(", ", extremes.OffTarmac))}");
        output.WriteLine(float.IsPositiveInfinity(extremes.NearestMeters) ? "Voiture la plus proche : aucune à moins de 100 m"
            : $"Voiture la plus proche : n° {extremes.NearestIndex} à {Number(extremes.NearestMeters, "F1")} m (t {Number(extremes.NearestSeconds, "+0.0;-0.0")} s)");
        output.WriteLine($"CSV : {csv}");
        return same ? 0 : 1;
    }

    private static string Header()
    {
        StringBuilder header = new("step,time_s,mark_s,station_m,x_m,y_m,z_m,speed_kmh,gear,rpm,throttle,brake,clutch,wheel_deg,ffb_nm,"
            + "ax_ms2,ay_ms2,az_ms2,yaw_rate_dps,sideslip_deg,tc_torque_fraction,abs_min");
        foreach (string wheel in Wheels)
            header.Append(Invariant, $",{wheel}_load_n,{wheel}_slip_ratio,{wheel}_slip_deg,{wheel}_tire_c,{wheel}_surface");
        return header.Append(",near_count,near_index,near_m,near_kmh").ToString();
    }

    // Accélération et vitesse dans le repère de la caisse (ISO 8855 : x avant, y gauche).
    private static void Row(StringBuilder row, in PublishedStep step, Vector3 worldAcceleration, GameHost host, long mark, int hz, Extremes extremes)
    {
        VehicleState state = step.Vehicle.State;
        Vector3 position = state.PositionMeters;
        Quaternion toBody = Quaternion.Conjugate(state.Orientation);
        Vector3 acceleration = Vector3.Transform(worldAcceleration, toBody);
        Vector3 velocity = Vector3.Transform(state.LinearVelocityMps, toBody);
        float station = host.Stage.Course.Road.Project(new Vector2(position.X, position.Y)).Station;
        float speedKmh = state.LinearVelocityMps.Length() * 3.6f;
        float wheelDeg = float.RadiansToDegrees(step.SteeringWheelAngleRad);
        float torque = step.Vehicle.ForceFeedback?.SteeringWheelTorqueNm ?? 0f;
        float yaw = float.RadiansToDegrees(state.AngularVelocityRadPerSec.Z);
        float sideslip = speedKmh > 5f ? float.RadiansToDegrees(MathF.Atan2(velocity.Y, velocity.X)) : 0f;
        float markSeconds = (float)((step.Tick - mark) / (double)hz);
        PhysicsTelemetry telemetry = step.Telemetry ?? default;
        Vector4 abs = telemetry.AbsBrakePressure;

        extremes.Station.Add(station);
        extremes.Speed.Add(speedKmh);
        extremes.Gear.Add(state.Gear);
        extremes.Throttle.Add(step.Throttle01);
        extremes.Brake.Add(step.Brake01);
        extremes.Wheel.Add(wheelDeg);
        extremes.Torque.Add(torque);
        extremes.Ax.Add(acceleration.X);
        extremes.Ay.Add(acceleration.Y);
        extremes.Yaw.Add(yaw);

        row.Append(Invariant, $"{step.Tick},{step.SimulationTimeSeconds:F4},{markSeconds:F4},{station:F2},{position.X:F3},{position.Y:F3},{position.Z:F3},");
        row.Append(Invariant, $"{speedKmh:F2},{state.Gear},{state.EngineRpm:F0},{step.Throttle01:F3},{step.Brake01:F3},{step.Clutch01:F3},{wheelDeg:F2},{torque:F3},");
        row.Append(Invariant, $"{acceleration.X:F2},{acceleration.Y:F2},{acceleration.Z:F2},{yaw:F2},{sideslip:F2},");
        row.Append(Invariant, $"{telemetry.TractionTorqueFraction:F3},{MathF.Min(MathF.Min(abs.X, abs.Y), MathF.Min(abs.Z, abs.W)):F3}");

        Vector4 tires = step.Vehicle.Presentation.TireTemperatureC ?? default;
        for (int i = 0; i < 4; i++)
        {
            WheelTelemetry wheel = i switch { 0 => telemetry.FrontLeft, 1 => telemetry.FrontRight, 2 => telemetry.RearLeft, _ => telemetry.RearRight };
            float slip = float.RadiansToDegrees(wheel.SlipAngleRadians);
            string surface = wheel.HasContact ? wheel.Surface.ToString() : "air";
            extremes.Load[i].Add(wheel.NormalLoadNewtons);
            extremes.SlipRatio[i].Add(wheel.LongitudinalSlipRatio);
            extremes.SlipAngle[i].Add(slip);
            extremes.Tire[i].Add(tires[i]);
            if (wheel.HasContact && wheel.Surface != Physics.Track.SurfaceType.TarmacDry) extremes.OffTarmac.Add(surface);
            row.Append(Invariant, $",{wheel.NormalLoadNewtons:F0},{wheel.LongitudinalSlipRatio:F4},{slip:F2},{tires[i]:F1},{surface}");
        }

        int near = 0, nearest = -1;
        float nearestMeters = float.PositiveInfinity, nearestKmh = 0f;
        for (int i = 0; i < step.OpponentCount; i++)
        {
            OpponentState other = step.Opponents[i];
            float distance = Vector3.Distance(position, other.PositionMeters);
            if (distance >= NearMeters) continue;
            near++;
            if (distance >= nearestMeters) continue;
            (nearest, nearestMeters, nearestKmh) = (i, distance, other.LinearVelocityMps.Length() * 3.6f);
        }
        if (nearest < 0) row.Append(",0,,,");
        else
        {
            row.Append(Invariant, $",{near},{nearest},{nearestMeters:F1},{nearestKmh:F1}");
            if (nearestMeters < extremes.NearestMeters)
                (extremes.NearestMeters, extremes.NearestIndex, extremes.NearestSeconds) = (nearestMeters, nearest, markSeconds);
        }
    }

    private static string PerWheel(Range[] ranges, string format) =>
        string.Join(" ; ", ranges.Select((range, i) => $"{Wheels[i]} {range.Text(format)}"));

    private static string Number(double value, string format) => value.ToString(format, Invariant);
    private static string Short(string? commit) => commit is null ? "inconnu" : commit[..Math.Min(10, commit.Length)];
}
