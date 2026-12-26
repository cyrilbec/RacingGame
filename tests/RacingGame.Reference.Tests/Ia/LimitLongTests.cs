using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Reference.Tests;

/// <summary>
/// Tests longs du pilote à la limite (plan 143, prompt 04) : relais sur l'ovale, affinage, optimiseur, et génération relançable d'un couple. Déplacés de
/// <c>RacingGame.AI.Tests</c> sans changer un seuil : chacun dépasse la seconde.
/// </summary>
public sealed class LimitLongTests
{
    private const string Car = "porsche_992_gt3_cup";
    /// <summary>Empreinte (FNV-1a) des positions et pédales d'un tour d'ovale avec l'ancien constructeur. Relevée avant l'ajout de LimitCourse (2400731239), puis à la
    /// révision 3 du pilote : au départ arrêté, le glissement des roues ne coupe plus les gaz sous 3 m/s (plan 143, prompt 05) ; puis aux masses réelles et à la
    /// transmission élastique (révision 23 du modèle physique, 5f493f4a : même valeur depuis ce commit, 1526864344 juste avant).</summary>
    private const uint OvalLapHash = 1712224892;
    private static readonly StageSetup Oval = SyntheticStage.Oval();
    private static readonly DrivableCorridor Corridor = new(Oval, new CorridorOptions { EdgeMarginMeters = 1f });
    private static readonly LimitUse Use = new(.7f, .6f, .8f);
    private static readonly LimitEnvelope Envelope = LimitFixtures.Envelope();

    private static LimitControl NewControl(in VehicleSpecs specs) =>
        LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets).CreateControl(in specs, Corridor, LimitFixtures.Envelope(), Use);

    private static AiDriver NewDriver(in VehicleSpecs specs, LimitControl control) =>
        new(in specs, new RacingLine(Corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f };

    [Fact(DisplayName = "Pilote : tours bouclés dans la vraie simulation, près du profil, au bit près d'une fois sur l'autre, sans roue hors piste")]
    public void Laps_the_oval()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        (StintRun run, LimitLapWatch watch, float profile) Drive()
        {
            LimitControl control = NewControl(in specs);
            AiDriver driver = NewDriver(in specs, control);
            LimitLapWatch watch = new(specs, Oval, control, driver, 12);
            StintRun run = LapSimulation.RunStint(Oval, in specs, driver, 1, 1, new LapRunOptions { OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f), StepObserver = watch.See });
            return (run, watch, control.ProfileSeconds);
        }
        (StintRun first, LimitLapWatch seen, float planned) = Drive();
        Assert.False(first.Lost, first.LossReason);
        Assert.Equal(planned, first.LapSeconds[0], planned * .06);
        Assert.InRange(first.MaxOffLineMeters, 0f, 1f);
        Assert.Equal((0, 0), (seen.Contacts, seen.Offences));
        // Le relevé coupe les tours au premier nœud, le chrono à la ligne : la voiture accélère encore d'un tour à l'autre.
        Assert.Equal(first.LapSeconds[0], seen.Times[1].Sum(), 1.0);
        Assert.Equal(first.LapSeconds, Drive().run.LapSeconds);
    }

    [Fact(DisplayName = "Affinage : même résultat pour un ou plusieurs fils, avec ou sans relevé, jamais plus lent que le départ")]
    public void Refiner_is_deterministic_and_never_slower()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitTuning start = LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets);
        System.Collections.Concurrent.ConcurrentQueue<LimitLiveSample> live = [];
        List<LimitRefineProgress> Refine(int threads, Action<LimitRefineGeneration>? observer = null)
        {
            List<LimitRefineProgress> reports = [];
            new LimitRefiner(Oval, in specs, Corridor, LimitFixtures.Envelope(), new LimitUse(.7f, .6f, .8f), null,
                new LimitRefineOptions { Generations = 2, Population = 4, Elites = 2, Laps = 2, Threads = threads, Observer = observer, Live = observer is null ? null : live.Enqueue, Run = new LapRunOptions { OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f) } },
                c => NewDriver(in specs, c)).Run(start, reports.Add);
            return reports;
        }
        List<LimitRefineGeneration> seen = [];
        List<LimitRefineProgress> one = Refine(1), many = Refine(4, seen.Add);
        Assert.Equal(one.Select(r => r.BestSeconds), many.Select(r => r.BestSeconds));
        Assert.Equal(one[^1].Best.OffsetsMeters, many[^1].Best.OffsetsMeters);
        Assert.True(one[^1].BestSeconds <= one[0].MeanSeconds);
        // Le relevé dit ce que la recherche a jugé, et la trajectoire montrée est bien celle du tour chronométré.
        Assert.Equal(many.Select(r => (r.Generation, r.BestSeconds)), seen.Select(g => (g.Generation, g.BestScore)));
        // Le suivi en direct a vu les mêmes voitures, chacune finie une fois par génération.
        Assert.Equal(8, live.Count(s => s.State != LimitLiveState.Running));
        Assert.Equal(seen.Sum(g => g.Trials.Count(t => t.Lost)), live.Count(s => s.State == LimitLiveState.Lost));
        LimitRefineTrial centre = seen[0].Trials[0];
        Assert.Equal((4, 1, false), (seen[0].Trials.Length, centre.Lap, centre.Lost));
        Assert.InRange(centre.Path.Length * LimitRefiner.TraceSeconds, centre.Score - 2, centre.Score + 2);
        float driven = centre.Path.Zip(centre.Path.Skip(1), (a, b) => MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y))).Sum();
        Assert.InRange(driven, .9f * Corridor.LengthMeters, 1.1f * Corridor.LengthMeters);
    }

    private static uint Hash(LimitControl control, in VehicleSpecs specs)
    {
        AiDriver driver = NewDriver(in specs, control);
        uint hash = 2166136261;
        void Mix(float value) => hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 16777619;
        StintRun run = LapSimulation.RunStint(Oval, in specs, driver, 1, 1, new LapRunOptions
        {
            OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f),
            StepObserver = step => { Mix(step.Vehicle.State.PositionMeters.X); Mix(step.Vehicle.State.PositionMeters.Y); Mix(control.ThrottleCommand); Mix(control.BrakeCommand); },
        });
        Assert.False(run.Lost);
        return hash;
    }

    [Fact(DisplayName = "Pilote : à ρ = μ = 1, tour d'ovale au bit près de l'ancien constructeur, avec ou sans course partagée")]
    public void Full_shares_keep_the_old_lap()
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitControl old = LimitTuning.Of(RacingLine.Constant(Corridor, 0f).Offsets).CreateControl(in specs, Corridor, Envelope, Use);
        Assert.Equal(OvalLapHash, Hash(old, in specs));
        LimitControl shared = new(in specs, new LimitCourse(old.Path, Envelope, Use, default, default));
        Assert.Equal((1f, 1f), (shared.DriverShare, shared.TrackGrip));
        Assert.Equal(OvalLapHash, Hash(shared, in specs));
    }

    [Fact(DisplayName = "Recherche de ligne : plus rapide que l'axe, dans le couloir, déterministe")]
    public void Optimizer_gains_time_inside_the_corridor()
    {
        RacingLine axis = RacingLine.Constant(Corridor, 0f);
        LimitLineOptions options = new() { InsetMeters = .2f, Sweeps = 1 };
        (RacingLine line, float seconds) = LimitLineOptimizer.Optimize(axis, Envelope, options);
        LimitPath start = new(axis);
        Assert.True(seconds < LimitProfile.LapSeconds(LimitProfile.Compute(start, Envelope, LimitUse.Full), start.StepMeters) - .3f);
        for (int i = 0; i < Corridor.Count; i++) Assert.InRange(line.Offsets[i], Corridor.LowerOffset(i), Corridor.UpperOffset(i));
        Assert.Equal(line.Offsets, LimitLineOptimizer.Optimize(axis, Envelope, options).Line.Offsets);
    }

    // Génération relançable (ovale, 2 générations, population 4).

    private static readonly AiLimitOptions Small = new()
    {
        FineGenerations = 2, FineLaps = 2, Population = 4, Elites = 2, ValidationLaps = 2, HotLaps = 1, Threads = 4,
    };

    private static AiLimitJob OvalJob(string stageId, AiLimitOptions options, LearnedLine? existing = null)
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        LimitCorridor search = new(.05f, .3f, .08f, .1f, true), drive = search with { InsetMeters = 0f };
        int count = new DrivableCorridor(Oval, drive.ToOptions(in specs)).Count;
        float[] ones = new float[count];
        Array.Fill(ones, 1f);
        return new AiLimitJob
        {
            StageId = stageId, VehicleId = Car, Stage = Oval, Specs = specs, PhysicsHash = "physique", ModelSignature = "signature",
            Envelope = new LimitEnvelopeRecord { ProbeRevision = LimitRevisions.Current.Probe, VehicleId = Car, Compound = specs.TireCompoundName, MassKg = specs.MassKg, PhysicsHash = "physique", ModelSignature = "signature", Data = LimitFixtures.Data() },
            Historical = new LearnedLine
            {
                StageId = stageId, VehicleId = Car, SourceHash = "source", ModelSignature = "signature", NodeCount = count, LineOffsetsMeters = new float[count], SpeedScale = ones,
                Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f),
            },
            Existing = existing, Options = options, Import = new AiLimitImport(LimitTuning.Of(new float[count]), Use, search, drive),
        };
    }

    /// <summary>État gardé en mémoire, sérialisé comme dans un fichier ; <see cref="OnSave"/> peut interrompre.</summary>
    private sealed class MemoryStore : IAiLimitStore
    {
        public string? Json { get; set; }
        public Action<AiLimitState>? OnSave { get; set; }
        public AiLimitState? LoadState(AiLimitJob job) => Json is null ? null : AiLimitStateFile.Parse(Json);
        public void SaveState(AiLimitJob job, AiLimitState state) { Json = AiLimitStateFile.Serialize(state); OnSave?.Invoke(state); }
    }

    /// <summary>Le couple de l'ovale généré d'une traite : référence des trois tests.</summary>
    private static readonly Lazy<(AiLimitJob Job, AiLimitResult Result)> Straight = new(() =>
    {
        AiLimitJob job = OvalJob("oval", Small);
        return (job, AiLimitGenerator.Run(job, new MemoryStore(), null, TestContext.Current.CancellationToken));
    });

    /// <summary>L'état laissé par un calcul interrompu après la première génération de l'affinage fin.</summary>
    private static readonly Lazy<string> Interrupted = new(() =>
    {
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        MemoryStore store = new() { OnSave = s => { if (s.Refine?.Generation == 1) stop.Cancel(); } };
        Assert.ThrowsAny<OperationCanceledException>(() => AiLimitGenerator.Run(Straight.Value.Job, store, null, stop.Token));
        return store.Json!;
    });

    [Fact(DisplayName = "Génération : interrompue après une génération puis reprise, le fichier est celui d'une traite, octet pour octet")]
    public void Resumed_run_gives_the_same_file()
    {
        (AiLimitJob job, AiLimitResult straight) = Straight.Value;
        Assert.Equal(AiLimitOutcome.Delivered, straight.Outcome);
        Assert.Equal(1, AiLimitStateFile.Parse(Interrupted.Value).Refine?.Generation);
        List<string> log = [];
        MemoryStore store = new() { Json = Interrupted.Value };
        AiLimitResult resumed = AiLimitGenerator.Run(job, store, log.Add, TestContext.Current.CancellationToken);
        Assert.Contains(log, l => l.Contains("reprise après l'étape 3, génération 1"));
        Assert.DoesNotContain(log, l => l.Contains("génération 1/2"));
        Assert.Equal(AiLimitOutcome.Delivered, resumed.Outcome);
        Assert.Equal(LearnedLineFile.Serialize(straight.Line!), LearnedLineFile.Serialize(resumed.Line!));
        Assert.Equal(LimitStatus.Usable, LimitLine.Check(resumed.Line!.Limit!, new DrivableCorridor(Oval, resumed.Line.Limit!.DriveCorridor.ToOptions(job.Specs)), job.Specs, "physique", "signature", LimitFingerprint.Envelope(job.Envelope.Data)));
    }

    [Fact(DisplayName = "Génération : un état d'une autre révision est ignoré, le couple repart de zéro")]
    public void State_of_another_revision_is_ignored()
    {
        (AiLimitJob job, AiLimitResult straight) = Straight.Value;
        AiLimitState stale = AiLimitStateFile.Parse(Interrupted.Value) with { Revisions = new LimitRevisions(9, 9, 9) };
        List<string> log = [];
        MemoryStore store = new() { Json = AiLimitStateFile.Serialize(stale) };
        AiLimitResult result = AiLimitGenerator.Run(job, store, log.Add, TestContext.Current.CancellationToken);
        Assert.Contains(log, l => l.Contains("état ignoré"));
        Assert.DoesNotContain(log, l => l.Contains("reprise après"));
        Assert.Equal(LearnedLineFile.Serialize(straight.Line!), LearnedLineFile.Serialize(result.Line!));
    }

    [Fact(DisplayName = "Génération : un couple utilisable est sauté, un couple en échec reçoit un verdict et le suivant est traité")]
    public void Usable_pair_is_skipped_and_a_failing_one_does_not_stop_the_next()
    {
        (_, AiLimitResult straight) = Straight.Value;
        AiLimitJob usable = OvalJob("oval", Small, straight.Line);
        AiLimitJob failing = OvalJob("oval-echec", Small with { FineGenerations = 0, MaxSimulatedSeconds = 5f });
        AiLimitJob next = OvalJob("oval-suivant", Small);
        List<(string Stage, AiLimitResult Result)> delivered = [];
        IReadOnlyList<AiLimitResult> results = AiLimitGenerator.RunAll([failing, usable, next], new MemoryStore(), (job, result) => delivered.Add((job.StageId, result)), null, TestContext.Current.CancellationToken);
        Assert.Equal([AiLimitOutcome.Verdict, AiLimitOutcome.Skipped, AiLimitOutcome.Delivered], results.Select(r => r.Outcome));
        Assert.Equal(["oval-echec", "oval", "oval-suivant"], delivered.Select(d => d.Stage));
        LearnedLine verdict = results[0].Line!;
        Assert.Null(verdict.Limit);
        Assert.EndsWith(AiLimitGenerator.Stamp(failing), verdict.LimitVerdict);
        Assert.Null(results[1].Line);
        Assert.NotNull(results[2].Line!.Limit);
        // Le verdict porte les révisions et empreintes courantes : une relance saute le couple.
        Assert.Equal(AiLimitOutcome.Skipped, AiLimitGenerator.Run(failing with { Existing = verdict }, new MemoryStore(), null, TestContext.Current.CancellationToken).Outcome);
        Assert.Equal(AiLimitOutcome.Verdict, AiLimitGenerator.Run(failing with { Existing = verdict, Force = true }, new MemoryStore(), null, TestContext.Current.CancellationToken).Outcome);
    }
}
