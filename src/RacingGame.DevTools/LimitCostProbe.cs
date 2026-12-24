using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--limit-lab --stint-cost</c> : coût d'un relais hors ligne du pilote à la limite, tel que le génère <c>--ai-limit</c> (modèle des adversaires, <see cref="LimitLapWatch"/> en
/// observateur, pilote à la limite, relais sec ou sous la pluie). Donne le temps de calcul par seconde simulée, les octets alloués par tick, le coût de construction d'un
/// <see cref="LimitControl"/> et, avec <c>--hash</c>, l'empreinte des états publiés et des temps (identité au bit avant et après une optimisation).
/// Options : <c>--stint-cost N</c> (répétitions chronométrées), <c>--laps</c> (tours lancés, 1 par défaut), <c>--rain mm/h</c> (relais mouillé), <c>--only Watch|WatchWrapped|None</c> (une seule variante chronométrée), <c>--split</c> (répartition solveur, pilote, reste), <c>--cap s</c> (temps simulé maximal par tour, 300 par défaut), <c>--hash</c>.
/// </summary>
internal static class LimitCostProbe
{
    private const ulong Offset = 14695981039346656037UL, Prime = 1099511628211UL;

    public static string Run(StageSetup stage, in VehicleSpecs specs, string vehicleId, DrivableCorridor corridor, LimitEnvelope envelope, LimitUse use, LimitGains gains,
        LimitTuning tuning, LapRunOptions conditions, string[] args)
    {
        int repeats = Math.Max(1, (int)AiPaceLabTool.Float(args, "--stint-cost", 3f));
        int laps = Math.Max(1, (int)AiPaceLabTool.Float(args, "--laps", 1f));
        float rain = AiPaceLabTool.Float(args, "--rain", 0f);
        bool hash = args.Contains("--hash");
        if (AiPaceLabTool.Option(args, "--cap") is not null) conditions = conditions with { MaxSimulatedSeconds = AiPaceLabTool.Float(args, "--cap", 300f) };
        StringBuilder text = new();
        VehicleSpecs s = specs;

        // Construction d'un LimitControl : la première fois (caches de classe, JIT), puis les suivantes.
        double[] build = new double[6];
        long[] buildBytes = new long[6];
        for (int i = 0; i < build.Length; i++)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long t0 = Stopwatch.GetTimestamp();
            _ = tuning.CreateControl(in s, corridor, envelope, use, gains);
            build[i] = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            buildBytes[i] = GC.GetAllocatedBytesForCurrentThread() - bytes;
        }
        text.Append(FormattableString.Invariant($"construction LimitControl : 1re {build[0]:F1} ms ({buildBytes[0] / 1024} Kio), suivantes {build.Skip(1).Min():F1}-{build.Skip(1).Max():F1} ms ({buildBytes[^1] / 1024} Kio)\n"));

        text.Append(FormattableString.Invariant($"tailles (octets) : PublishedStep {System.Runtime.CompilerServices.Unsafe.SizeOf<PublishedStep>()}, VehicleFrame {System.Runtime.CompilerServices.Unsafe.SizeOf<VehicleFrame>()}, VehicleRenderSnapshot {System.Runtime.CompilerServices.Unsafe.SizeOf<VehicleRenderSnapshot>()}, PhysicsTelemetry {System.Runtime.CompilerServices.Unsafe.SizeOf<PhysicsTelemetry>()}, VehicleStepResult {System.Runtime.CompilerServices.Unsafe.SizeOf<VehicleStepResult>()}, OpponentStates {System.Runtime.CompilerServices.Unsafe.SizeOf<OpponentStates>()}\n"));
        if (args.Contains("--split")) return text.Append(Split(stage, in s, corridor, envelope, use, gains, tuning, conditions, repeats)).ToString().TrimEnd();
        if (hash)
        {
            foreach (bool presentation in new[] { true, false })
            {
                Relay r = Drive(stage, in s, vehicleId, corridor, envelope, use, gains, tuning, conditions, laps, rain, presentation ? Kind.HashFull : Kind.HashCore);
                text.Append(string.Create(CultureInfo.InvariantCulture, $"EMPREINTE {(presentation ? "complète (présentation lue)" : "cœur (état, commandes, télémétrie)")} {r.Hash:X16} pas {r.Steps} tours {string.Join(" ", r.Times.Select(t => BitConverter.DoubleToInt64Bits(t).ToString("X16")))} ({string.Join(" ", r.Times.Select(t => t.ToString("F4", CultureInfo.InvariantCulture)))})\n"));
            }
            return text.ToString().TrimEnd();
        }

        int steps = 0;
        string only = AiPaceLabTool.Option(args, "--only") ?? "";
        foreach ((Kind kind, string label) in new[] { (Kind.Watch, "observateur LimitLapWatch (cas de --ai-limit)"), (Kind.WatchWrapped, "même observateur derrière une fonction (présentation lue)"), (Kind.None, "sans observateur") })
        {
            if (only.Length > 0 && !kind.ToString().Equals(only, StringComparison.OrdinalIgnoreCase)) continue;
            double best = double.MaxValue;
            long bytesBest = 0;
            for (int r = 0; r < repeats + 1; r++)
            {
                GC.Collect();
                long bytes = GC.GetAllocatedBytesForCurrentThread();
                long t0 = Stopwatch.GetTimestamp();
                Relay run = Drive(stage, in s, vehicleId, corridor, envelope, use, gains, tuning, conditions, laps, rain, kind);
                double elapsed = Stopwatch.GetElapsedTime(t0).TotalSeconds;
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                if (r == 0) continue; // chauffe
                if (run.Steps > 0) steps = run.Steps; // sans observateur, la trajectoire est la même : les pas sont ceux de la ligne précédente
                if (elapsed < best) { best = elapsed; bytesBest = bytes; }
            }
            double simulated = steps / (double)SimulationRate.DefaultFrequencyHz;
            text.Append(string.Create(CultureInfo.InvariantCulture,
                $"{label} : {simulated:F1} s simulées, {best:F2} s de calcul, {best / simulated:F4} s par s simulée, {bytesBest / (double)steps:F0} o par tick (hors construction)\n"));
        }
        return text.ToString().TrimEnd();
    }

    /// <summary>Un pilote qui enregistre ses commandes (une par pas du solveur, avec son pas de temps) et chronomètre son propre calcul.</summary>
    private sealed class Recorder(AiDriver driver, List<(float Dt, DriverInputs Command)> log) : IDriverCommandSource
    {
        public long DriverTicks, Calls;
        public bool UsesTarmacAssist => ((IDriverCommandSource)driver).UsesTarmacAssist;
        public bool ReadsSharedTrackState => ((IDriverCommandSource)driver).ReadsSharedTrackState;
        public void BindTrackState(TrackWaterState? water) => ((IDriverCommandSource)driver).BindTrackState(water);
        public bool UsesRaceView => ((IDriverCommandSource)driver).UsesRaceView;
        public void BindRaceView(Session.Race.RaceView? view, int participantId) => ((IDriverCommandSource)driver).BindRaceView(view, participantId);
        public void Reset() => ((IDriverCommandSource)driver).Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            long t0 = Stopwatch.GetTimestamp();
            DriverInputs inputs = ((IDriverCommandSource)driver).GetCommand(in step, in observation);
            DriverTicks += Stopwatch.GetTimestamp() - t0;
            Calls++;
            log.Add((step.DeltaSeconds, inputs));
            return inputs;
        }
    }

    /// <summary>Répartition d'un relais : total (session, pilote, solveur), pilote seul (chronométré dans la session), solveur seul (les commandes enregistrées rejouées sans session).</summary>
    private static string Split(StageSetup stage, in VehicleSpecs specs, DrivableCorridor corridor, LimitEnvelope envelope, LimitUse use, LimitGains gains, LimitTuning tuning, LapRunOptions conditions, int repeats)
    {
        StringBuilder text = new();
        double bestTotal = double.MaxValue, bestDriver = 0, bestSolver = double.MaxValue;
        int ticks = 0, solverSteps = 0;
        for (int r = 0; r < repeats + 1; r++)
        {
            LimitControl control = tuning.CreateControl(in specs, corridor, envelope, use, gains);
            AiDriver driver = new(in specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f, BindsWetGrip = true };
            List<(float, DriverInputs)> log = new(400_000);
            Recorder recorder = new(driver, log);
            GC.Collect();
            long t0 = Stopwatch.GetTimestamp();
            LapRun run = LapSimulation.Run(stage, in specs, driver, 1, conditions, recorder);
            double total = Stopwatch.GetElapsedTime(t0).TotalSeconds;
            double driverSeconds = recorder.DriverTicks / (double)Stopwatch.Frequency;
            VehicleSimulator sim = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Tires: conditions.TireStart, BrushElements: PhysicsModelRevision.OpponentElementCount));
            IVehicleStepSource light = sim;
            sim.Reset(stage.GetSpawn(in specs, out _));
            long t1 = Stopwatch.GetTimestamp();
            foreach ((float dt, DriverInputs command) in log) light.Advance(dt, in command);
            double solver = Stopwatch.GetElapsedTime(t1).TotalSeconds;
            if (r == 0) continue; // chauffe
            ticks = run.Steps;
            solverSteps = log.Count;
            if (total < bestTotal) { bestTotal = total; bestDriver = driverSeconds; }
            bestSolver = Math.Min(bestSolver, solver);
        }
        // Étalons : une lecture complète du cadre du solveur, et le passage d'un pas publié par valeur à un observateur (copie de la structure).
        VehicleSimulator probe = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Tires: conditions.TireStart, BrushElements: PhysicsModelRevision.OpponentElementCount));
        probe.Reset(stage.GetSpawn(in specs, out _));
        const int calls = 200_000;
        long tf = Stopwatch.GetTimestamp();
        float sink = 0f;
        for (int i = 0; i < calls; i++) sink += probe.ReadFrame().State.EngineRpm;
        double frameMicro = Stopwatch.GetElapsedTime(tf).TotalSeconds * 1e6 / calls;
        Action<PublishedStep> noop = step => sink += step.Throttle01;
        PublishedStep sample = default;
        long tc = Stopwatch.GetTimestamp();
        for (int i = 0; i < calls; i++) noop(sample);
        double copyMicro = Stopwatch.GetElapsedTime(tc).TotalSeconds * 1e6 / calls;
        text.Append(string.Create(CultureInfo.InvariantCulture, $"étalons : lecture du cadre {frameMicro:F2} µs, passage d'un pas publié par valeur {copyMicro:F2} µs (sink {sink:F0})\n"));
        double simulated = ticks / (double)SimulationRate.DefaultFrequencyHz;
        text.Append(string.Create(CultureInfo.InvariantCulture,
            $"répartition ({simulated:F1} s simulées, {ticks} ticks, {solverSteps} pas du solveur) : total {bestTotal:F2} s = {bestTotal / simulated:F4} s/s ; solveur seul {bestSolver:F2} s ({100 * bestSolver / bestTotal:F0} %) ; pilote {bestDriver:F2} s ({100 * bestDriver / bestTotal:F1} %, {1e6 * bestDriver / solverSteps:F2} µs par commande) ; reste (session, publication, chronométrage du tour) {bestTotal - bestSolver - bestDriver:F2} s ({100 * (bestTotal - bestSolver - bestDriver) / bestTotal:F0} %)\n"));
        return text.ToString();
    }

    private enum Kind { Watch, WatchWrapped, None, HashFull, HashCore }

    private sealed record Relay(ulong Hash, double[] Times, int Steps);

    /// <summary>Observateur du banc : la veille du pilote, plus l'empreinte des pas publiés ; sans présentation lue, il se déclare libre de la présentation.</summary>
    private class Hasher(LimitLapWatch watch, AiDriver driver, bool presentation)
    {
        public ulong Hash = Offset;
        public int Steps;

        public void See(PublishedStep step)
        {
            Steps++;
            watch.See(step);
            ref ulong h = ref Hash;
            VehicleState st = step.Vehicle.State;
            Mix(ref h, step.Tick); Mix(ref h, step.SimulationTimeSeconds);
            Mix(ref h, st.PositionMeters); Mix(ref h, st.Orientation); Mix(ref h, st.LinearVelocityMps); Mix(ref h, st.AngularVelocityRadPerSec);
            Mix(ref h, st.EngineRpm); Mix(ref h, (float)st.Gear);
            Mix(ref h, step.Throttle01); Mix(ref h, step.Brake01); Mix(ref h, step.Clutch01); Mix(ref h, step.SteeringWheelAngleRad);
            if (presentation)
            {
                VehiclePresentation p = step.Vehicle.Presentation;
                Mix(ref h, p.TireTemperatureC ?? default); Mix(ref h, p.TireWear01 ?? default); Mix(ref h, p.TirePressureBar ?? default);
                Mix(ref h, p.WheelSpeedsRadPerSec ?? default); Mix(ref h, p.CompressionMeters ?? default); Mix(ref h, p.SlipRatio ?? default); Mix(ref h, p.BrakeDiscTemperatureC ?? default);
                Mix(ref h, p.TireDeflectionMeters ?? default); Mix(ref h, p.RoadWheelAngleRad ?? 0f);
            }
            if (step.Telemetry is { } t)
            {
                Mix(ref h, t.FrontLeft.GripUtilization); Mix(ref h, t.FrontRight.GripUtilization); Mix(ref h, t.RearLeft.GripUtilization); Mix(ref h, t.RearRight.GripUtilization);
                Mix(ref h, (float)t.ChassisContactCount);
            }
            Mix(ref h, driver.OffLineMeters); Mix(ref h, driver.TargetSpeedMps); Mix(ref h, (float)driver.NodeIndex);
        }
    }

    private sealed class FreeHasher(LimitLapWatch watch, AiDriver driver) : Hasher(watch, driver, false), IPresentationFreeObserver;

    private static Relay Drive(StageSetup stage, in VehicleSpecs specs, string vehicleId, DrivableCorridor corridor, LimitEnvelope envelope, LimitUse use, LimitGains gains,
        LimitTuning tuning, LapRunOptions conditions, int laps, float rain, Kind kind)
    {
        StageSetup where = stage;
        TrackWaterState? water = null;
        if (rain > 0f)
        {
            where = stage.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, rain, 0, 1), InitialTrackWater.FromWeather, null);
            water = where.CreateWater()!;
        }
        LimitControl control = tuning.CreateControl(in specs, corridor, envelope, use, gains);
        control.StartTires(rain > 0f ? null : conditions.TireStart, ColdTirePlateau.Of(vehicleId));
        AiDriver driver = new(in specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f, BindsWetGrip = true };
        if (water is not null) driver.BindTrackState(water);
        LimitLapWatch watch = new(specs, where, control, driver, 8);
        Hasher? hasher = kind switch { Kind.HashFull => new Hasher(watch, driver, true), Kind.HashCore => new FreeHasher(watch, driver), _ => null };
        Action<PublishedStep>? observer = kind switch
        {
            Kind.Watch => watch.See,
            Kind.WatchWrapped => step => watch.See(step),
            Kind.None => null,
            _ => hasher!.See,
        };
        LapRunOptions options = conditions with { StepObserver = observer, MaxSimulatedSeconds = rain > 0f ? 3f * conditions.MaxSimulatedSeconds : conditions.MaxSimulatedSeconds };
        StintRun run = LapSimulation.RunStint(where, in specs, driver, 1, laps, options, water: water);
        double[] times = [.. run.LapSeconds];
        ulong h = hasher?.Hash ?? 0UL;
        int steps = hasher?.Steps ?? (int)Math.Round(watch.Times.Sum(zone => zone.Sum()) * SimulationRate.DefaultFrequencyHz);
        if (hasher is not null)
        {
            foreach (double[] zone in watch.Times) foreach (double d in zone) Mix(ref h, d);
            foreach (double[] zone in watch.Faults) foreach (double d in zone) Mix(ref h, d);
            Mix(ref h, (float)watch.Contacts); Mix(ref h, (float)watch.Offences);
            foreach (double d in times) Mix(ref h, d);
            Mix(ref h, run.Lost ? 1f : 0f); Mix(ref h, run.MaxOffLineMeters);
        }
        return new Relay(h, times, steps);
    }

    private static void Mix(ref ulong h, int v) { h = (h ^ (uint)v) * Prime; }
    private static void Mix(ref ulong h, long v) { h = (h ^ (uint)v) * Prime; h = (h ^ (uint)(v >> 32)) * Prime; }
    private static void Mix(ref ulong h, float v) => Mix(ref h, BitConverter.SingleToInt32Bits(v));
    private static void Mix(ref ulong h, double v) => Mix(ref h, BitConverter.DoubleToInt64Bits(v));
    private static void Mix(ref ulong h, Vector3 v) { Mix(ref h, v.X); Mix(ref h, v.Y); Mix(ref h, v.Z); }
    private static void Mix(ref ulong h, Vector4 v) { Mix(ref h, v.X); Mix(ref h, v.Y); Mix(ref h, v.Z); Mix(ref h, v.W); }
    private static void Mix(ref ulong h, Quaternion v) { Mix(ref h, v.X); Mix(ref h, v.Y); Mix(ref h, v.Z); Mix(ref h, v.W); }
}
