using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>
/// Génération d'un couple (<c>contrat-generation.md</c>) avec des relais factices, sans simulation : départ à chaud, validations en parallèle, couples de front,
/// reprise. Les vrais relais et l'affinage ne sont pas touchés ici.
/// </summary>
public sealed class AiLimitGeneratorTests
{
    private const string Car = "porsche_992_gt3_cup";
    private static readonly StageSetup Oval = SyntheticStage.Oval();

    /// <summary>Des nombres distincts pour reconnaître chaque sorte de relais par ses tours.</summary>
    private static readonly AiLimitOptions Small = new()
    {
        CoarseGenerations = 5, CoarseLaps = 2, ProbeLaps = 2, FineGenerations = 3, FineLaps = 2, PartsLaps = 6, ValidationLaps = 4, HotLaps = 1, Population = 4, Elites = 2, Threads = 4,
    };

    private sealed class Gauge
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, int> _jobs = [];
        private int _total;
        public int MaxTotal { get; private set; }
        public int MaxJobs { get; private set; }

        public void Enter(string id)
        {
            lock (_gate)
            {
                _total++;
                _jobs[id] = _jobs.GetValueOrDefault(id) + 1;
                MaxTotal = Math.Max(MaxTotal, _total);
                MaxJobs = Math.Max(MaxJobs, _jobs.Count(j => j.Value > 0));
            }
        }

        public void Exit(string id) { lock (_gate) { _total--; _jobs[id]--; } }
    }

    /// <summary>Relais factices : valides par défaut, temps au tour fonction du réglage et des parts ; l'affinage ajoute à un décalage, reprenable.</summary>
    private sealed class Fake(string id, Gauge? gauge = null, int delayMs = 0) : IAiLimitEngine
    {
        public int LineCalls, CoarseRefines, FineRefines, ProbeRelays, WetCompleted, ResumedAt = -1;
        public Func<AiLimitRelayRequest, bool> Valid { get; init; } = _ => true;
        public bool Throws { get; init; }
        public bool WetWaitsForAbandon { get; init; }

        public float[] OptimizedLine(DrivableCorridor corridor)
        {
            Interlocked.Increment(ref LineCalls);
            return new float[corridor.Count];
        }

        public AiLimitRelay Drive(AiLimitRelayRequest r, DrivableCorridor corridor)
        {
            if (Throws) throw new InvalidOperationException("faux relais en erreur");
            gauge?.Enter(id);
            try
            {
                if (delayMs > 0) Thread.SpinWait(delayMs * 400_000);
                if (r.Kind == AiLimitRelayKind.Dry && r.Laps == Small.ProbeLaps) Interlocked.Increment(ref ProbeRelays);
                if (r.Kind == AiLimitRelayKind.Wet && WetWaitsForAbandon)
                {
                    r.Cancel.WaitHandle.WaitOne(2000);
                    r.Cancel.ThrowIfCancellationRequested();
                    Interlocked.Increment(ref WetCompleted);
                }
                bool ok = Valid(r);
                double lap = 100 + r.Tuning.OffsetsMeters[0] + (1 - r.Use.Lateral) + (r.Kind == AiLimitRelayKind.Wet ? 10 : r.Kind == AiLimitRelayKind.Hot ? -.5 : 0);
                StintRun run = new() { LapSeconds = ok ? [.. Enumerable.Repeat(lap, r.Laps)] : [], Lost = !ok, LossReason = "faux", LostAtLap = 1, LostAtNode = 2 };
                return new AiLimitRelay(run, 0, 0, r.Laps);
            }
            finally { gauge?.Exit(id); }
        }

        public LimitTuning Refine(AiLimitRefineRequest q, DrivableCorridor corridor, Action<LimitRefineProgress> report, LimitRefineState? resume, Action<LimitRefineState> checkpoint)
        {
            if (q.Generations == Small.CoarseGenerations) Interlocked.Increment(ref CoarseRefines); else Interlocked.Increment(ref FineRefines);
            if (resume is not null) ResumedAt = resume.Generation;
            float[] mean = resume is null ? new float[3] : (float[])resume.Mean.Clone();
            for (int g = resume?.Generation ?? 0; g < q.Generations; g++)
            {
                mean[0] += .01f * (g + 1) + q.Seed * .001f;
                LimitTuning best = Shifted(q.Start, mean[0]);
                report(new LimitRefineProgress(g, 100 - mean[0], 100 - mean[0], 0, best, best));
                checkpoint(new LimitRefineState(g + 1, (float[])mean.Clone(), (float[])mean.Clone(), 100 - mean[0], best));
            }
            return Shifted(q.Start, mean[0]);
        }

        private static LimitTuning Shifted(LimitTuning start, float by)
        {
            float[] offsets = [.. start.OffsetsMeters];
            offsets[0] += by;
            return start with { OffsetsMeters = offsets };
        }
    }

    /// <summary>États gardés en mémoire par couple, sérialisés comme dans un fichier ; <see cref="OnSave"/> peut interrompre.</summary>
    private sealed class MemoryStore : IAiLimitStore
    {
        private readonly Dictionary<string, string> _json = [];
        public Action<AiLimitState>? OnSave { get; init; }
        public string? Json(string stageId) { lock (_json) return _json.GetValueOrDefault(stageId); }
        public void Put(string stageId, string json) { lock (_json) _json[stageId] = json; }

        public AiLimitState? LoadState(AiLimitJob job) => Json(job.StageId) is { } json ? AiLimitStateFile.Parse(json) : null;

        public void SaveState(AiLimitJob job, AiLimitState state)
        {
            Put(job.StageId, AiLimitStateFile.Serialize(state));
            OnSave?.Invoke(state);
        }
    }

    private static AiLimitJob Job(string stageId, IAiLimitEngine engine, AiLimitOptions? options = null, LearnedLine? existing = null, string physics = "physique")
    {
        VehicleSpecs specs = TestVehicles.Specs(Car);
        int count = new DrivableCorridor(Oval, new LimitCorridor(0f, .3f, .08f, .1f, true).ToOptions(in specs)).Count;
        float[] ones = new float[count];
        Array.Fill(ones, 1f);
        return new AiLimitJob
        {
            StageId = stageId, VehicleId = Car, Stage = Oval, Specs = specs, PhysicsHash = physics, ModelSignature = "signature",
            Envelope = new LimitEnvelopeRecord { ProbeRevision = LimitRevisions.Current.Probe, VehicleId = Car, Compound = specs.TireCompoundName, MassKg = specs.MassKg, PhysicsHash = physics, ModelSignature = "signature", Data = LimitFixtures.Data() },
            Historical = new LearnedLine
            {
                StageId = stageId, VehicleId = Car, SourceHash = "source", ModelSignature = "signature", NodeCount = count, LineOffsetsMeters = new float[count], SpeedScale = ones,
                Capability = new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f),
            },
            Existing = existing, Options = options ?? Small, Engine = engine,
        };
    }

    private static AiLimitResult Run(AiLimitJob job, MemoryStore store, List<string>? log = null, CancellationToken? cancel = null) =>
        AiLimitGenerator.Run(job, store, log is null ? null : line => { lock (log) log.Add(line); }, cancel ?? TestContext.Current.CancellationToken);

    // Départ à chaud.

    [Fact(DisplayName = "Génération : un bloc affiné périmé par la physique donne un départ à chaud, sans choix du couloir ni affinage large")]
    public void Stale_physics_gives_a_warm_start()
    {
        AiLimitResult first = Run(Job("a", new Fake("a")), new MemoryStore());
        Assert.Equal(AiLimitOutcome.Delivered, first.Outcome);
        Fake fake = new("a");
        MemoryStore store = new();
        List<string> log = [];
        AiLimitResult warm = Run(Job("a", fake, existing: first.Line, physics: "physique-2"), store, log);
        Assert.Equal(AiLimitOutcome.Delivered, warm.Outcome);
        Assert.Equal("physique-2", warm.Line!.Limit!.PhysicsHash);
        Assert.Equal(0, fake.LineCalls);
        Assert.Equal(0, fake.CoarseRefines);
        Assert.Equal(1, fake.FineRefines);
        Assert.Equal(1, fake.ProbeRelays);
        Assert.Contains(log, l => l.Contains("départ à chaud") && l.Contains("valide"));
        Assert.True(AiLimitStateFile.Parse(store.Json("a")!).WarmStart);
        Assert.Equal(AiLimitOptions.Show(first.Line!.Limit!.Use), AiLimitOptions.Show(warm.Line.Limit!.Use));
    }

    [Fact(DisplayName = "Génération : circuit incompatible, bloc optimisé ou --from-scratch donnent un départ de zéro, au même résultat qu'une première génération")]
    public void Incompatible_block_or_from_scratch_starts_from_zero()
    {
        AiLimitResult first = Run(Job("a", new Fake("a")), new MemoryStore());
        LimitLine block = first.Line!.Limit!;
        Fake reference = new("a");
        AiLimitResult fromNothing = Run(Job("a", reference, physics: "physique-2"), new MemoryStore());
        (string Name, LearnedLine Existing, AiLimitOptions Options, string Why)[] cases =
        [
            ("circuit", first.Line with { Limit = block with { CourseHash = "autre circuit" } }, Small, "incompatible"),
            ("optimisé", first.Line with { Limit = block with { Kind = LimitKind.Optimized } }, Small, "optimisé"),
            ("from-scratch", first.Line, Small with { FromScratch = true }, "--from-scratch"),
        ];
        foreach ((string name, LearnedLine existing, AiLimitOptions options, string why) in cases)
        {
            Fake fake = new("a");
            MemoryStore store = new();
            List<string> log = [];
            AiLimitResult result = Run(Job("a", fake, options, existing, "physique-2"), store, log);
            Assert.True(fake.LineCalls > 0 && fake.CoarseRefines == 1, name);
            Assert.Contains(log, l => l.Contains("départ de zéro") && l.Contains(why));
            Assert.DoesNotContain(log, l => l.Contains("départ à chaud"));
            Assert.False(AiLimitStateFile.Parse(store.Json("a")!).WarmStart, name);
            Assert.Equal(LearnedLineFile.Serialize(fromNothing.Line!), LearnedLineFile.Serialize(result.Line!));
        }
    }

    [Fact(DisplayName = "Génération : relais de contrôle invalide aux parts du bloc, essai aux parts communes ; invalide aux deux, retour au départ de zéro")]
    public void Control_relay_falls_back_to_common_parts_then_to_zero()
    {
        AiLimitResult first = Run(Job("a", new Fake("a")), new MemoryStore());
        // Seules les parts communes tiennent : le départ à chaud les prend.
        Fake careful = new("a") { Valid = r => r.Use == LimitLevel.CommonUse };
        List<string> log = [];
        AiLimitResult result = Run(Job("a", careful, existing: first.Line, physics: "physique-2"), new MemoryStore(), log);
        Assert.Equal(AiLimitOutcome.Delivered, result.Outcome);
        Assert.Equal(0, careful.LineCalls);
        Assert.Equal(2, careful.ProbeRelays);
        Assert.Equal(LimitLevel.CommonUse, result.Line!.Limit!.Use);
        Assert.Contains(log, l => l.Contains("départ à chaud, relais de contrôle") && l.Contains(AiLimitOptions.Show(LimitLevel.CommonUse)));
        // Aucun relais de contrôle ne tient : retour au départ de zéro, dit dans le journal avant le choix du couloir.
        Fake none = new("a") { Valid = r => r.Laps != Small.ProbeLaps };
        log.Clear();
        AiLimitResult zero = Run(Job("a", none, existing: first.Line, physics: "physique-2"), new MemoryStore(), log);
        int why = log.FindIndex(l => l.Contains("départ de zéro : relais de contrôle"));
        Assert.True(why >= 0 && log.FindIndex(l => l.Contains("aucun relais valide sur la ligne optimisée")) > why);
        Assert.True(none.LineCalls > 0);
        Assert.NotEqual(AiLimitOutcome.Skipped, zero.Outcome);
    }

    // Validations.

    [Fact(DisplayName = "Génération : les validations en parallèle donnent le même fichier et le même journal pour un fil que pour plusieurs")]
    public void Parallel_validations_match_a_single_thread()
    {
        List<(LearnedLine Line, string[] Journal)> runs = [];
        foreach (int threads in new[] { 1, 4 })
        {
            List<string> log = [];
            AiLimitResult result = Run(Job("a", new Fake("a"), Small with { Threads = threads }), new MemoryStore(), log);
            runs.Add((result.Line!, [.. log]));
        }
        Assert.Equal(LearnedLineFile.Serialize(runs[0].Line), LearnedLineFile.Serialize(runs[1].Line));
        Assert.Equal(runs[0].Journal, runs[1].Journal);
        int dry = Array.FindIndex(runs[1].Journal, l => l.Contains("validation Refined", StringComparison.Ordinal)), wet = Array.FindIndex(runs[1].Journal, l => l.Contains("pluie", StringComparison.Ordinal));
        Assert.True(dry >= 0 && wet > dry);
        Assert.True(runs[1].Line.Limit!.WetValidated);
        Assert.Single(runs[1].Line.Limit!.HotLapSeconds);
    }

    [Fact(DisplayName = "Génération : si le relais sec échoue, la pluie et les pneus chauds sont abandonnés et ignorés")]
    public void Failing_dry_relay_abandons_the_others()
    {
        Fake fake = new("a") { Valid = r => !(r.Kind == AiLimitRelayKind.Dry && r.Laps == Small.ValidationLaps), WetWaitsForAbandon = true };
        List<string> log = [];
        AiLimitResult result = Run(Job("a", fake, Small with { Threads = 4 }), new MemoryStore(), log);
        Assert.Equal(AiLimitOutcome.Verdict, result.Outcome);
        Assert.Equal(0, fake.WetCompleted);
        Assert.DoesNotContain(log, l => l.Contains("pluie", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Génération : une ligne affinée qui perd sa validation est reprise avec un peu de marge avant la ligne optimisée")]
    public void Refined_line_is_retried_with_a_margin()
    {
        float full = float.NaN;
        Fake fake = new("a")
        {
            Valid = r =>
            {
                if (r.Kind != AiLimitRelayKind.Dry || r.Laps != Small.ValidationLaps) return true;
                if (float.IsNaN(full)) full = r.Use.Lateral;
                return r.Use.Lateral < full;
            },
        };
        List<string> log = [];
        AiLimitResult result = Run(Job("a", fake, Small), new MemoryStore(), log);
        Assert.Equal(LimitKind.Refined, result.Line!.Limit!.Kind);
        Assert.Equal(.985f * full, result.Line.Limit.Use.Lateral, 4);
    }

    [Fact(DisplayName = "Génération : une panne sèche après huit tours sur dix valide le relais, plus tôt non")]
    public void Empty_tank_is_not_a_driving_fault()
    {
        static AiLimitRelay Relay(int laps, string reason) => new(new StintRun { LapSeconds = [.. Enumerable.Repeat(70d, laps)], Lost = true, LossReason = reason, LostAtLap = laps + 1, LostAtNode = 1, MaxOffLineMeters = 0f, LimitExcessLaps = 0 }, 0, 0, 10);
        Assert.True(Relay(9, "fuel").Valid);
        Assert.True(Relay(8, "fuel").Valid);
        Assert.False(Relay(7, "fuel").Valid);
        Assert.False(Relay(9, "timeout").Valid);
    }

    // Couples de front.

    private static AiLimitJob[] Jobs(Func<string, int, IAiLimitEngine> engine, params string[] ids) => [.. ids.Select((id, i) => Job(id, engine(id, i)))];

    [Fact(DisplayName = "Génération : deux couples de front se livrent dans l'ordre, un à la fois depuis le fil appelant, dans le budget de fils, aux mêmes fichiers qu'en série")]
    public void Two_pairs_deliver_in_order_within_the_thread_budget()
    {
        string[] ids = ["a", "b", "c", "d", "e"];
        Dictionary<string, string> serial = [];
        AiLimitGenerator.RunAll(Jobs((id, _) => new Fake(id), ids), new MemoryStore(), (job, result) => serial[job.StageId] = LearnedLineFile.Serialize(result.Line!), null, TestContext.Current.CancellationToken);
        Gauge gauge = new();
        int caller = Environment.CurrentManagedThreadId, loaded = 0, delivering = 0, maxDelivering = 0, delivered = 0, overLoaded = 0;
        HashSet<int> threads = [];
        List<string> order = [];
        IEnumerable<AiLimitJob> Lazy()
        {
            foreach (AiLimitJob job in Jobs((id, i) => new Fake(id, gauge, i == 0 ? 4 : 1), ids))
            {
                threads.Add(Environment.CurrentManagedThreadId);
                loaded++;
                yield return job;
            }
        }
        IReadOnlyList<AiLimitResult> results = AiLimitGenerator.RunAll(Lazy(), new MemoryStore(), (job, result) =>
        {
            maxDelivering = Math.Max(maxDelivering, Interlocked.Increment(ref delivering));
            threads.Add(Environment.CurrentManagedThreadId);
            delivered++;
            if (loaded > delivered + 4) overLoaded++;
            Thread.SpinWait(800_000);
            order.Add(job.StageId);
            Assert.Equal(serial[job.StageId], LearnedLineFile.Serialize(result.Line!));
            Interlocked.Decrement(ref delivering);
        }, null, TestContext.Current.CancellationToken, pairs: 2, threads: 3);
        Assert.Equal(ids, order);
        Assert.Equal(1, maxDelivering);
        Assert.Equal([caller], threads);
        Assert.Equal(0, overLoaded);
        Assert.Equal(2, gauge.MaxJobs);
        Assert.InRange(gauge.MaxTotal, 2, 3);
        Assert.All(results, r => Assert.True(r.Elapsed > TimeSpan.Zero));
    }

    [Fact(DisplayName = "Génération : un couple en erreur n'arrête pas les autres, qui sont livrés dans l'ordre")]
    public void An_error_does_not_stop_the_other_pairs()
    {
        List<string> order = [], log = [];
        IReadOnlyList<AiLimitResult> results = AiLimitGenerator.RunAll(Jobs((id, _) => id == "b" ? new Fake(id) { Throws = true } : new Fake(id), "a", "b", "c"), new MemoryStore(),
            (job, _) => order.Add(job.StageId), line => { lock (log) log.Add(line); }, TestContext.Current.CancellationToken, pairs: 2, threads: 3);
        Assert.Equal(["a", "b", "c"], order);
        Assert.Equal([AiLimitOutcome.Delivered, AiLimitOutcome.Error, AiLimitOutcome.Delivered], results.Select(r => r.Outcome));
        Assert.Contains(log, l => l.StartsWith("b ", StringComparison.Ordinal) && l.Contains("erreur"));
    }

    [Fact(DisplayName = "Génération : l'annulation arrête les couples en cours, livre dans l'ordre ceux qui sont finis et lève l'annulation")]
    public void Cancellation_stops_the_running_pairs()
    {
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        List<string> order = [];
        Assert.ThrowsAny<OperationCanceledException>(() => AiLimitGenerator.RunAll(Jobs((id, _) => new Fake(id, null, 1), "a", "b", "c", "d"), new MemoryStore(), (job, _) =>
        {
            order.Add(job.StageId);
            stop.Cancel();
        }, null, stop.Token, pairs: 2, threads: 3));
        Assert.NotEmpty(order);
        Assert.Equal("a", order[0]);
        Assert.Equal(order.Order(), order);
        Assert.DoesNotContain("d", order);
    }

    // Reprise.

    [Fact(DisplayName = "Génération : interrompue après une génération de l'affinage fin puis reprise, le fichier est celui d'une traite")]
    public void Resumed_run_gives_the_same_file()
    {
        AiLimitResult straight = Run(Job("a", new Fake("a")), new MemoryStore());
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        MemoryStore interrupted = new() { OnSave = s => { if (s.Step == 3 && s.Refine?.Generation == 1) stop.Cancel(); } };
        Assert.ThrowsAny<OperationCanceledException>(() => Run(Job("a", new Fake("a")), interrupted, null, stop.Token));
        Fake resumedFake = new("a");
        List<string> log = [];
        AiLimitResult resumed = Run(Job("a", resumedFake), interrupted, log);
        Assert.Equal(1, resumedFake.ResumedAt);
        Assert.Equal(0, resumedFake.LineCalls);
        Assert.Contains(log, l => l.Contains("reprise après l'étape 3, génération 1"));
        Assert.Equal(LearnedLineFile.Serialize(straight.Line!), LearnedLineFile.Serialize(resumed.Line!));
    }

    [Fact(DisplayName = "Génération : un départ à chaud interrompu puis repris n'est pas relancé, et le fichier est celui d'une traite")]
    public void Resumed_warm_start_keeps_its_start()
    {
        AiLimitResult first = Run(Job("a", new Fake("a")), new MemoryStore());
        AiLimitResult straight = Run(Job("a", new Fake("a"), existing: first.Line, physics: "physique-2"), new MemoryStore());
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        MemoryStore interrupted = new() { OnSave = s => { if (s.Step == 3 && s.Refine?.Generation == 1) stop.Cancel(); } };
        Assert.ThrowsAny<OperationCanceledException>(() => Run(Job("a", new Fake("a"), existing: first.Line, physics: "physique-2"), interrupted, null, stop.Token));
        Fake fake = new("a");
        AiLimitResult resumed = Run(Job("a", fake, existing: first.Line, physics: "physique-2"), interrupted);
        Assert.Equal(0, fake.ProbeRelays);
        Assert.Equal(0, fake.CoarseRefines);
        Assert.Equal(LearnedLineFile.Serialize(straight.Line!), LearnedLineFile.Serialize(resumed.Line!));
    }
}
