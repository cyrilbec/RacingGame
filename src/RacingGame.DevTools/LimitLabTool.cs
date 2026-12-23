using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary><c>--limit-lab</c> : tours du pilote à la limite (<see cref="LimitControl"/>), avec chocs, accélération maximale et règle de limites du jeu.</summary>
internal static class LimitLabTool
{
    public const string Flag = "--limit-lab";

    private static readonly Dictionary<string, Lazy<StageSetup>> Stages = [];

    public static int Run(string[] args)
    {
        if (AiPaceLabTool.Option(args, "--sweep") is not { } sweep) { Console.WriteLine(One(args)); return 0; }
        string[] lines = [.. File.ReadAllLines(sweep).Where(l => l.Trim().Length > 0)];
        string[] results = new string[lines.Length];
        string[] common = [.. args.Where(a => a != "--sweep" && a != sweep)];
        int threads = (int)AiPaceLabTool.Float(args, "--threads", 14f);
        Parallel.For(0, lines.Length, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
        {
            try { results[i] = One([.. lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries), .. common]); }
            catch (Exception e) { results[i] = lines[i] + " : " + e.Message; }
        });
        foreach (string r in results) Console.WriteLine(r);
        return 0;
    }

    internal static StageSetup Stage(string content, string id)
    {
        Lazy<StageSetup> lazy;
        lock (Stages)
            if (!Stages.TryGetValue(id, out lazy!)) Stages[id] = lazy = new(() => HarnessLoader.LoadStage(Path.Combine(content, "stages"), id));
        return lazy.Value;
    }

    private static string One(string[] args)
    {
        string content = Path.Combine(Directory.GetCurrentDirectory(), "content"), cache = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "ia-rythme-reel", "cache-" + (AiPaceLabTool.Option(args, "--cache") ?? "v2"));
        Directory.CreateDirectory(cache);
        string vehicle = AiPaceLabTool.Option(args, "--vehicle") ?? "porsche_992_gt3_cup", stageId = AiPaceLabTool.Option(args, "--stage") ?? "sebring";
        float F(string name, float fallback) => AiPaceLabTool.Float(args, name, fallback);
        VehicleSpecs specs = VehicleConfigLoader.LoadPackage(AiPaceLabTool.Option(args, "--package") ?? Path.Combine(content, "vehicles", vehicle, "vehicle.json")).Physics.ToVehicleSpecs(AiPaceLabTool.Option(args, "--fuel") is null ? null : F("--fuel", 10f), null, AiPaceLabTool.Option(args, "--compound"));
        // La configuration (gomme, carburant) entre dans le nom des caches : l'enveloppe et la ligne sont celles de la voiture qui roule.
        string configured = vehicle + (AiPaceLabTool.Option(args, "--package") is { } p1 ? "-" + Path.GetFileNameWithoutExtension(p1) : "") + (AiPaceLabTool.Option(args, "--compound") is { } c1 ? "-" + c1 : "") + (AiPaceLabTool.Option(args, "--fuel") is { } f1 ? "-" + f1 + "kg" : "");
        StageSetup stage = Stage(content, stageId);
        LimitUse use = new(F("--lat", .95f), F("--brk", .9f), F("--drv", 1f), F("--trl", F("--brk", .9f)));
        LimitEnvelope envelope = Envelope(cache, configured, specs, F("--slip", .08f), F("--bias", 0f));
        float margin = TrackLimitsExtensions.CarHalfWidthMeters(in specs) + F("--inset", .2f);
        bool strict = args.Contains("--strict");
        DrivableCorridor corridor = new(stage, new CorridorOptions
        {
            EdgeMarginMeters = margin, KeepPinches = true, KeepEdges = true, MaxStepMeters = F("--step", .08f), MaxCurbHeightMeters = F("--kerb", .05f), ObstacleGapMeters = F("--gap", .3f), DrivableMaterials = strict ? [SurfaceMaterialId.Asphalt] : [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb],
        });
        string kind = AiPaceLabTool.Option(args, "--line") ?? "opt";
        string key = FormattableString.Invariant($"{configured}-{stageId}-{margin:F2}g{F("--gap", .3f):F2}{(strict ? "s" : "k" + F("--kerb", .05f).ToString(CultureInfo.InvariantCulture))}-{F("--yac", 2e-6f):E1}");
        RacingLine line = kind == "centre" ? RacingLine.Constant(corridor, 0f) : File.Exists(kind) ? new RacingLine(corridor, ReadFloats(kind)) : Optimized(Path.Combine(cache, key + ".line"), corridor, envelope, F("--yac", 2e-6f));
        LimitGains gains = Gains(AiPaceLabTool.Option(args, "--gains"));
        DrivableCorridor searched = corridor;
        corridor = new(stage, new CorridorOptions { EdgeMarginMeters = TrackLimitsExtensions.CarHalfWidthMeters(in specs) + F("--room", 0f), KeepPinches = true, KeepEdges = true, MaxStepMeters = F("--step", .08f), MaxCurbHeightMeters = F("--kerb", .05f), ObstacleGapMeters = F("--gap", .3f) });
        LimitTuning tuning = AiPaceLabTool.Option(args, "--tuning") is { } saved ? ReadTuning(saved) : LimitTuning.Of(line.Offsets);
        LapRunOptions conditions = new() { OpponentModel = true, TireStart = AiPaceLabTool.Option(args, "--blanket") is null ? TireStartConditions.Optimal(in specs, F("--air", 20f)) : new TireStartConditions(F("--air", 20f), F("--blanket", 80f), F("--blanket", 80f)), FailureOffLineMeters = F("--fail", 6f), MaxSimulatedSeconds = 300f };
        if (AiPaceLabTool.Option(args, "--refine") is { } output)
        {
            LimitRefiner refiner = new(stage, in specs, corridor, envelope, use, gains, new LimitRefineOptions
            {
                Generations = (int)F("--gen", 40f), Laps = (int)F("--laps", 3f), ZoneMeters = F("--zone", 60f), Population = (int)F("--pop", 15f), Elites = (int)F("--elites", 5f), Rate = F("--rate", .7f),
                LineSpreadMeters = F("--sline", .2f), SpeedSpread = F("--sspeed", .015f), BrakeSpread = F("--sbrake", .06f), FinalSpread = F("--sfinal", .3f), Seed = (ulong)F("--seed", 1f), Run = conditions,
                Threads = (int)F("--threads", 15f),
            }, c => new AiDriver(in specs, new RacingLine(corridor, c.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = c, MaxWheelRateRadPerSec = F("--wheel", 16f) });
            tuning = refiner.Run(tuning, p =>
            {
                Console.WriteLine(FormattableString.Invariant($"gén {p.Generation} centre {p.MeanSeconds:F3} meilleur {p.BestSeconds:F3} perdus {p.Lost}"));
                WriteTuning(output, p.Best);
                WriteTuning(output + ".centre", p.Mean);
            });
        }
        if (AiPaceLabTool.Option(args, "--corridor") is { } table) return Corridor(table, stage, corridor, new RacingLine(corridor, tuning.OffsetsMeters));
        if (AiPaceLabTool.Option(args, "--ground") is { } nodes) return Ground(stage, corridor, searched, tuning, nodes);
        if (AiPaceLabTool.Option(args, "--stint-cost") is not null) return LimitCostProbe.Run(stage, in specs, vehicle, corridor, envelope, use, gains, tuning, conditions, args);
        LimitControl control = tuning.CreateControl(in specs, corridor, envelope, use, gains);
        line = new RacingLine(corridor, tuning.OffsetsMeters);
        if (AiPaceLabTool.Option(args, "--profile") is { } profile)
            File.WriteAllLines(profile, Enumerable.Range(0, control.Path.Count).Select(i => FormattableString.Invariant($"{i * control.Path.StepMeters:F1};{control.Path.Points[i].X:F2};{control.Path.Points[i].Y:F2};{control.SpeedProfile[i] * 3.6f:F2};{control.Path.Curvature[i]:F5}")).Prepend("s;x;y;kmh;kappa"));
        if (AiPaceLabTool.Option(args, "--cost") is not null) return Cost(control, in specs, (int)F("--cost", 1e6f));
        AiDriver driver = new(in specs, line, new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = F("--wheel", 16f) };
        Watch watch = new(specs, stage, control, driver, AiPaceLabTool.Option(args, "--trace") is not null, (int)F("--tracelap", 1f));
        StintRun run = LapSimulation.RunStint(stage, in specs, driver, 1, (int)F("--check", F("--laps", 2f)), conditions with { StepObserver = watch.See });
        string text = FormattableString.Invariant($"{configured} {stageId} {kind} lat {use.Lateral:F3} brk {use.Brake:F2} trl {use.Trail:F2} drv {use.Drive:F2} {AiPaceLabTool.Option(args, "--gains")} | profil {control.ProfileSeconds:F2} | tours {string.Join(" ", run.LapSeconds.Select(t => t.ToString("F3", CultureInfo.InvariantCulture)))} | {(run.Lost ? $"PERDU {run.LossReason} nœud {run.LostAtNode} tour {run.LostAtLap}" : "ok")} | écart max {run.MaxOffLineMeters:F2} m | murs {string.Join(",", watch.Contacts.Skip(1))}{watch.Walls} | talonnages {string.Join(",", watch.Scrapes.Skip(1))} | sorties jeu {string.Join(",", watch.Offences.Skip(1))} | g max {watch.MaxG:F1} | hors Curbs {watch.CurbsLaps}");
        if (AiPaceLabTool.Option(args, "--trace") is { } trace) File.WriteAllText(trace, watch.Trace.ToString());
        if (args.Contains("--tires")) text += "\n  pneus en fin de tour :" + watch.Tires + Carcasses(stage, in specs, conditions, tuning.CreateControl(in specs, corridor, envelope, use, gains), line, (int)F("--laps", 2f), F("--wheel", 16f));
        return args.Contains("--zones") ? text + "\n" + watch.Zones() : text;
    }

    /// <summary>Température de carcasse des quatre roues à la fin de chaque tour : le même relais, rejoué (le pas publié ne la porte pas).</summary>
    private static string Carcasses(StageSetup stage, in VehicleSpecs specs, LapRunOptions conditions, LimitControl control, RacingLine line, int laps, float wheel)
    {
        StringBuilder text = new("carcasse en fin de tour :");
        AiDriver driver = new(in specs, line, new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = wheel };
        LapSimulation.Run(stage, in specs, driver, laps, conditions with { MaxSimulatedSeconds = conditions.MaxSimulatedSeconds * (laps + 1), LoopCompleted = (_, s) => text.Append(FormattableString.Invariant($" {s.TireBulkTemperatureC.X:F0}/{s.TireBulkTemperatureC.Y:F0}/{s.TireBulkTemperatureC.Z:F0}/{s.TireBulkTemperatureC.W:F0}")) });
        return text.ToString();
    }

    private static LimitGains Gains(string? text)
    {
        LimitGains g = new();
        foreach (string pair in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=');
            float v = float.Parse(kv[1], CultureInfo.InvariantCulture);
            g = kv[0] switch
            {
                "c" => g with { Course = v }, "la" => g with { LookAheadMeters = v }, "ls" => g with { LookAheadSeconds = v }, "yd" => g with { YawDamping = v },
                "sl" => g with { SteerLeadSeconds = v }, "vl" => g with { SpeedLeadSeconds = v }, "kv" => g with { Speed = v }, "sm" => g with { SlipMargin = v },
                "smr" => g with { SlipMarginRad = v }, "st" => g with { SlipTarget = v }, "du" => g with { DriveUse = v }, "ca" => g with { Caution = v }, "wl" => g with { WideLift = v }, "we" => g with { WideLesson = v }, "cs" => g with { CautionShared = v }, "cr" => g with { CautionReturn = v }, "wm" => g with { WideMeters = v }, "ts" => g with { TrailShare = v }, "hy" => g with { HybridKilojoules = v },
                _ => throw new ArgumentException($"Gain inconnu : {kv[0]}"),
            };
        }
        return g;
    }

    private static readonly JsonSerializerOptions Json = new() { IncludeFields = false };

    internal static LimitEnvelope Envelope(string cache, string vehicle, VehicleSpecs specs, float slip, float bias)
    {
        string path = Path.Combine(cache, FormattableString.Invariant($"{vehicle}-{slip:F3}-{bias:F1}-p{LimitRevisions.Current.Probe}.env"));
        lock (Json)
        {
        if (File.Exists(path)) return new LimitEnvelope(JsonSerializer.Deserialize<LimitEnvelopeData>(File.ReadAllText(path), Json)!);
        LimitEnvelope measured = LimitEnvelopeProbe.Measure(specs, slip, bias);
        File.WriteAllText(path, JsonSerializer.Serialize(measured.Data, Json));
        return measured;
        }
    }

    /// <summary>Appelle le pilote n fois le long de sa ligne, à chronométrer de l'extérieur (coût par pas).</summary>
    private static string Cost(LimitControl control, in VehicleSpecs specs, int n)
    {
        LimitPath path = control.Path;
        float sum = 0f;
        for (int i = 0; i < n; i++)
        {
            int s = i / 4 % path.Count;
            float v = control.SpeedProfile[s];
            Vector2 t = path.Tangents[s];
            DriverKinematics body = new(new Vector3(path.Points[s], .5f), new Quaternion(0f, 0f, MathF.Sin(.5f * MathF.Atan2(t.Y, t.X)), MathF.Cos(.5f * MathF.Atan2(t.Y, t.X))), new Vector3(t * v, 0f), v * path.Curvature[s]);
            DriverObservation seen = new(v, 6000f, v, WheelSpeedsRadPerSec: new Vector4(v / specs.WheelRadiusMeters));
            sum += control.GetCommand(.002f, in body, in seen, 16f).Throttle;
        }
        return FormattableString.Invariant($"{n} pas, gaz moyen {sum / n:F3}");
    }

    /// <summary>Axe, bornes du couloir (libre, puis celui du pilote) et ligne, nœud par nœud, dans un CSV.</summary>
    private static string Corridor(string path, StageSetup stage, DrivableCorridor corridor, RacingLine line)
    {
        DrivableCorridor free = new(stage, new CorridorOptions { KeepPinches = true });
        StringBuilder s = new("node;x;y;rx;ry;free_lower;free_upper;lower;upper;line\n");
        for (int i = 0; i < corridor.Count; i++)
        {
            Vector2 c = corridor.Centre(i), r = corridor.Right(i);
            s.Append(FormattableString.Invariant($"{i};{c.X:F3};{c.Y:F3};{r.X:F5};{r.Y:F5};{free.LowerOffset(i):F2};{free.UpperOffset(i):F2};{corridor.LowerOffset(i):F2};{corridor.UpperOffset(i):F2};{line.Offsets[i]:F3}\n"));
        }
        File.WriteAllText(path, s.ToString());
        return path;
    }

    /// <summary>Coupes en travers du relief (hauteur sous l'axe, en cm, tous les 0,5 m) et matériaux, pour comprendre un choc de caisse.</summary>
    private static string Ground(StageSetup stage, DrivableCorridor corridor, DrivableCorridor narrow, LimitTuning tuning, string range)
    {
        bool wide = range.EndsWith('w');
        range = range.TrimEnd('w');
        int[] ends = [.. range.Split('-').Select(int.Parse)];
        StringBuilder s = new();
        foreach (float step in new[] { .03f, .05f, .07f, .1f })
        {
            DrivableCorridor free = new(stage, new CorridorOptions { KeepPinches = true }), bounded = new(stage, new CorridorOptions { KeepPinches = true, MaxStepMeters = .08f, MaxCurbHeightMeters = step });
            s.Append(FormattableString.Invariant($"vibreur {step:F2} :"));
            for (int i = 0; i < free.Count; i++)
                if (bounded.LowerOffset(i) - free.LowerOffset(i) > .5f || free.UpperOffset(i) - bounded.UpperOffset(i) > .5f)
                    s.Append(FormattableString.Invariant($" {i}({bounded.LowerOffset(i) - free.LowerOffset(i):F1};{free.UpperOffset(i) - bounded.UpperOffset(i):F1})"));
            s.Append('\n');
        }
        for (float node = ends[0]; node <= ends[1]; node += .2f)
        {
            int n = (int)node;
            Vector2 centre = Vector2.Lerp(corridor.Centre(n), corridor.Centre(n + 1), node - n), right = corridor.Right(n);
            float offset = float.Lerp(tuning.OffsetsMeters[corridor.Index(n)], tuning.OffsetsMeters[corridor.Index(n + 1)], node - n);
            s.Append(FormattableString.Invariant($"{node:F1} ligne {offset,5:F1} [{corridor.LowerOffset(n):F1} {corridor.UpperOffset(n):F1}] ligne [{narrow.LowerOffset(n):F1} {narrow.UpperOffset(n):F1}] :"));
            for (float o = wide ? -9f : -3f; o <= (wide ? 13f : 3f); o += wide ? 1f : .5f)
                s.Append(stage.Terrain.TryQuery(new Vector3(centre + ((wide ? 0f : offset) + o) * right, 5f), out TrackSurfaceSample hit) ? FormattableString.Invariant($" {hit.HeightMeters * 100:F0}{hit.MaterialId.ToString()[0]}") : " -");
            s.Append('\n');
        }
        return s.ToString();
    }

    internal static LimitTuning ReadTuning(string path)
    {
        float[][] rows = [.. File.ReadAllLines(path).Select(l => l.Split(';').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray())];
        return new LimitTuning { OffsetsMeters = rows[0], SpeedScale = rows[1], BrakeScale = rows[2] };
    }

    private static void WriteTuning(string path, LimitTuning t) =>
        File.WriteAllLines(path, new[] { t.OffsetsMeters, t.SpeedScale, t.BrakeScale }.Select(r => string.Join(';', r.Select(v => v.ToString("R", CultureInfo.InvariantCulture)))));

    internal static float[] ReadFloats(string path) => [.. File.ReadAllText(path).Split(';').Select(v => float.Parse(v, CultureInfo.InvariantCulture))];
    internal static void WriteFloats(string path, IEnumerable<float> values) => File.WriteAllText(path, string.Join(';', values.Select(v => v.ToString("R", CultureInfo.InvariantCulture))));

    internal static RacingLine Optimized(string path, DrivableCorridor corridor, LimitEnvelope envelope, float yawCost)
    {
        lock (Stages)
        {
        if (File.Exists(path)) return new RacingLine(corridor, ReadFloats(path));
        (RacingLine line, float seconds) = LimitLineOptimizer.Optimize(RacingLine.Constant(corridor, 0f), envelope, new LimitLineOptions { InsetMeters = 0f, YawAccelerationCost = yawCost });
        Console.WriteLine(FormattableString.Invariant($"ligne optimisée : {seconds:F2} s"));
        WriteFloats(path, line.Offsets);
        return line;
        }
    }

    /// <summary>Relevés d'un relais : chocs, plus forte accélération, sorties selon la règle du jeu (quatre roues hors piste pendant 0,2 s ou plus).</summary>
    internal sealed class Watch(VehicleSpecs specs, StageSetup stage, LimitControl control, AiDriver driver, bool trace, int traceLap)
    {
        public readonly List<int> Contacts = [0], Offences = [0], Scrapes = [0];
        public readonly StringBuilder Trace = new("t;s;node;v;vt;e;beta;course;yawErr;steer;thr;brk;gear;ay;ax;af;ar;lock;spin;satFL;satFR;satRL;satRR;offs;kappa;flim;kerbs;scrape;z;bg\n");
        public float MaxG;
        private Vector3 _last;
        private double _lastTime, _offSince = -1;
        private int _n, _lap;
        private bool _touching, _scraping;
        public readonly StringBuilder Walls = new(), Tires = new();
        private float _ax, _ay;
        private readonly double[] _time = new double[control.Path.Count];
        public void See(PublishedStep step)
        {
            if (driver.LoopsCompleted > _lap)
            {
                if (step.Vehicle.Presentation.TireTemperatureC is Vector4 c && step.Vehicle.Presentation.TireWear01 is Vector4 w) Tires.Append(FormattableString.Invariant($" {(step.Vehicle.Presentation.Dashboard.TryGet(RacingGame.Physics.Dashboard.DashboardSignal.FuelKg, out float kg) ? kg : 0f):F0} kg {c.X:F0}/{c.Y:F0}/{c.Z:F0}/{c.W:F0} (moyenne {_mean.X / _span:F0}/{_mean.Y / _span:F0}/{_mean.Z / _span:F0}/{_mean.W / _span:F0}, maximum {_peak.X:F0}/{_peak.Y:F0}/{_peak.Z:F0}/{_peak.W:F0}) usure {w.X:F2}/{w.Z:F2} frein x{control.BrakeGain:F2} confiance {Least(control.Confidence.Trust):F2}-{Mean(control.Confidence.Trust):F2} ; hybride {step.Telemetry?.HybridEnergyKj ?? 0f:F0} kJ ; glissement {_slip.X / 1000:F0}/{_slip.Y / 1000:F0}/{_slip.Z / 1000:F0}/{_slip.W / 1000:F0} kJ, hystérésis {_flex.X / 1000:F0}/{_flex.Y / 1000:F0}/{_flex.Z / 1000:F0}/{_flex.W / 1000:F0} kJ dont verticale {_radial.X / 1000:F0}/{_radial.Y / 1000:F0}/{_radial.Z / 1000:F0}/{_radial.W / 1000:F0} kJ, roulement {_roll.X / 1000:F0}/{_roll.Y / 1000:F0}/{_roll.Z / 1000:F0}/{_roll.W / 1000:F0} kJ\n   "));
                _slip = _flex = _radial = _roll = _mean = _peak = default;
                _span = 0f;
                _lap = driver.LoopsCompleted; Contacts.Add(0); Offences.Add(0); Scrapes.Add(0);
                if (_beyond && _lap > 1) CurbsLaps++;
                _beyond = false;
            }
            if (step.Telemetry is not { } t) return;
            bool scrape = t.ChassisContactCount > 0, touch = scrape && TouchesWall(step.Vehicle.State);
            if (touch && !_touching) { Contacts[^1]++; Walls.Append(FormattableString.Invariant($" {driver.LoopsCompleted}:{control.Station * control.Path.StepMeters:F0}m")); }
            if (scrape && !_scraping) Scrapes[^1]++;
            (_touching, _scraping) = (touch, scrape);
            if (Beyond(step.Vehicle.State.PositionMeters) > .25f) _beyond = true;
            int off = Off(t.FrontLeft) + Off(t.FrontRight) + Off(t.RearLeft) + Off(t.RearRight);
            double now = step.SimulationTimeSeconds;
            Heat(in t, step.Vehicle.State.LinearVelocityMps.Length(), (float)(now - _prev));
            if (step.Vehicle.Presentation.TireTemperatureC is Vector4 surface)
            {
                _mean += surface * (float)(now - _prev); _span += (float)(now - _prev);
                _peak = Vector4.Max(_peak, surface);
            }
            if (off == 4) { if (_offSince < 0) _offSince = now; }
            else { if (_offSince >= 0 && now - _offSince >= .2) Offences[^1]++; _offSince = -1; }
            if (_lap == traceLap) _time[control.Station] += now - _prev;
            _prev = now;
            if (++_n % 10 != 0) return;
            Vector3 v = step.Vehicle.State.LinearVelocityMps;
            float dt = (float)(now - _lastTime);
            Vector3 a = (v - _last) / MathF.Max(dt, 1e-4f);
            if (_lastTime > 1) MaxG = MathF.Max(MaxG, new Vector2(a.X, a.Y).Length() / 9.80665f);
            (_last, _lastTime) = (v, now);
            float speed = v.Length();
            if (speed > 2)
            {
                _ax += (Vector3.Dot(a, v) / speed - _ax) * .3f;
                _ay += ((a.Y * v.X - a.X * v.Y) / speed - _ay) * .3f;
            }
            if (!trace || _lap != traceLap || _n % 20 != 0) return;
            Quaternion q = step.Vehicle.State.Orientation;
            Vector3 f = Vector3.Transform(Vector3.UnitX, q);
            float beta = MathF.IEEERemainder(MathF.Atan2(v.Y, v.X) - MathF.Atan2(f.Y, f.X), MathF.Tau);
            Trace.Append(FormattableString.Invariant($"{now:F2};{control.Station * control.Path.StepMeters:F0};{driver.NodeIndex};{speed * 3.6f:F1};{control.TargetSpeedMps * 3.6f:F1};{control.LeftOfLineMeters:F2};{beta * 57.3f:F1};{control.CourseErrorRad * 57.3f:F1};{control.YawErrorRadPerSec:F2};{step.SteeringWheelAngleRad / specs.SteeringRatio * 57.3f:F1};{control.ThrottleCommand:F2};{control.BrakeCommand:F2};{step.Vehicle.State.Gear};{_ay / 9.81f:F2};{_ax / 9.81f:F2};{control.FrontSlipRad * 57.3f:F1};{control.RearSlipRad * 57.3f:F1};{control.LockSlip:F3};{control.SpinSlip:F3};{t.FrontLeft.TireSaturation:F2};{t.FrontRight.TireSaturation:F2};{t.RearLeft.TireSaturation:F2};{t.RearRight.TireSaturation:F2};{off};{control.Path.Curvature[control.Station]:F4};{(control.FrontLimited ? 1 : 0)};{Kerb(t.FrontLeft)}{Kerb(t.FrontRight)}{Kerb(t.RearLeft)}{Kerb(t.RearRight)};{t.ChassisContactCount};{step.Vehicle.State.PositionMeters.Z:F3};{control.BrakeGain:F2}\n"));
        }
        private double _prev;
        private Vector4 _slip, _flex, _radial, _roll, _mean, _peak;
        private float _span;
        /// <summary>Énergie reçue par chaque pneu depuis le début du tour : travail de glissement, hystérésis du modèle thermique (totale, puis sa part verticale ; raideurs de
        /// carcasse à la pression nominale) et travail de la résistance au roulement de la gomme montée. Les deux derniers décrivent la même perte.</summary>
        private void Heat(in PhysicsTelemetry t, float speed, float dt)
        {
            if (dt is <= 0f or > .1f) return;
            Vector4 Each(Func<WheelTelemetry, bool, float> power, in PhysicsTelemetry m) => dt * new Vector4(power(m.FrontLeft, true), power(m.FrontRight, true), power(m.RearLeft, false), power(m.RearRight, false));
            _slip += Each((w, _) => speed * (MathF.Abs(w.LongitudinalForceNewtons * w.LongitudinalSlipRatio) + MathF.Abs(w.LateralForceNewtons * MathF.Sin(w.SlipAngleRadians))), in t);
            _roll += Each((w, f) => speed * specs.GetSurfaceProfile(SurfaceType.TarmacDry, f).RollingResistance * w.NormalLoadNewtons, in t);
            _flex += Each((w, front) => Hysteresis(front, w.NormalLoadNewtons, w.LongitudinalForceNewtons, w.LateralForceNewtons), in t);
            _radial += Each((w, front) => Hysteresis(front, w.NormalLoadNewtons, 0f, 0f), in t);
            float Hysteresis(bool front, float load, float fx, float fy)
            {
                if (specs.GetTireModel(front) is not { Thermal: { } heat } tire) return 0f;
                PhysicsModelAxleSpecs? axle = front ? specs.PhysicsModel?.Front : specs.PhysicsModel?.Rear;
                return TireThermalModel.HysteresisPowerW(heat.HysteresisLossFraction, speed, 2f * specs.ContactPatchHalfLengthMeters, load, fx, fy,
                    tire.CarcassStiffnessNPerM, axle?.CarcassLongitudinalStiffnessNPerM ?? 0f, axle?.CarcassLateralStiffnessNPerM ?? 0f);
            }
        }
        /// <summary>Tours lancés dont le centre passe de plus de 0,25 m le couloir de la règle <see cref="TrackLimits.Curbs"/>.</summary>
        public int CurbsLaps;
        private bool _beyond;
        private readonly DrivableCorridor _curbs = new(stage, TrackLimits.Curbs.ToCorridorOptions(in specs));
        private float Beyond(Vector3 position)
        {
            int node = driver.NodeIndex;
            Vector2 along = Vector2.Normalize(_curbs.Centre(node + 1) - _curbs.Centre(node - 1));
            float offset = Vector2.Dot(new Vector2(position.X, position.Y) - _curbs.Centre(node), new Vector2(along.Y, -along.X));
            return MathF.Max(offset - _curbs.UpperOffset(node), _curbs.LowerOffset(node) - offset);
        }

        /// <summary>Une sphère de la carrosserie touche un obstacle (mur, borne, pneu), pas le sol.</summary>
        private bool TouchesWall(in VehicleState state)
        {
            foreach (ChassisCollisionSphere sphere in specs.ChassisCollisionSpheres ?? [])
                if (stage.Terrain.TryQueryCollision(state.PositionMeters + Vector3.Transform(sphere.CenterMeters, state.Orientation), sphere.RadiusMeters + .05f, out _)) return true;
            return false;
        }
        private static float Least(ReadOnlySpan<float> values) { float least = float.PositiveInfinity; foreach (float v in values) least = MathF.Min(least, v); return least; }
        private static float Mean(ReadOnlySpan<float> values) { float sum = 0f; foreach (float v in values) sum += v; return sum / values.Length; }
        private static int Kerb(in WheelTelemetry w) => w.HasContact && w.SurfaceWeights4To6.Z > .5f ? 1 : 0;
        private static int Off(in WheelTelemetry w) => w.HasContact && (w.Surface is SurfaceType.Grass or SurfaceType.Gravel or SurfaceType.Sand or SurfaceType.Dirt) ? 1 : 0;

        /// <summary>Temps perdu contre le profil, par tranches de 100 m.</summary>
        public string Zones()
        {
            StringBuilder s = new();
            ReadOnlySpan<float> v = control.SpeedProfile;
            float step = control.Path.StepMeters;
            for (int from = 0; from < v.Length; from += 50)
            {
                double plan = 0, real = 0;
                float min = 999;
                for (int i = from; i < Math.Min(v.Length, from + 50); i++) { plan += step / v[i]; real += _time[i]; min = MathF.Min(min, v[i]); }
                s.Append(FormattableString.Invariant($"{from * step:F0} m : profil {plan:F2} réel {real:F2} écart {real - plan:+0.00;-0.00} vmin {min * 3.6f:F0}\n"));
            }
            return s.ToString();
        }
    }
}
