using System.Collections.Concurrent;
using System.Globalization;
using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Réglages de la génération d'un couple (<c>contrat-generation.md</c>, § 3) ; les valeurs par défaut sont celles du contrat.</summary>
public sealed record AiLimitOptions
{
    public float[] KerbHeights { get; init; } = [.10f, .07f, .05f];
    public LimitUse FirstUse { get; init; } = new(.92f, .65f, 1f, .60f);
    public int ProbeLaps { get; init; } = 3;
    public int CoarseGenerations { get; init; } = 40;
    public int CoarseLaps { get; init; } = 3;
    public int Population { get; init; } = 15;
    public int Elites { get; init; } = 5;
    public int PartsLaps { get; init; } = 10;
    public float[] PartsLateral { get; init; } = [.90f, .92f, .95f, .97f, 1f];
    public float[] PartsBrake { get; init; } = [.65f, .72f];
    public float[] PartsTrail { get; init; } = [.60f, .70f];
    public int FineGenerations { get; init; } = 20;
    public int FineLaps { get; init; } = 4;
    public float FineLineSpreadMeters { get; init; } = .12f;
    public float FineSpeedSpread { get; init; } = .012f;
    public float FineBrakeSpread { get; init; } = .04f;
    public int ValidationLaps { get; init; } = 10;
    public int HotLaps { get; init; } = 3;
    public ulong Seed { get; init; } = 1;
    public int Threads { get; init; } = Math.Max(1, Environment.ProcessorCount - 1);
    public float FailureOffLineMeters { get; init; } = 6f;
    public float MaxSimulatedSeconds { get; init; } = 300f;

    /// <summary>Les quatre parts, en notation invariante.</summary>
    public static string Show(LimitUse use) => string.Create(CultureInfo.InvariantCulture, $"({use.Lateral:0.###} ; {use.Brake:0.###} ; {use.Drive:0.###} ; {use.Trail:0.###})");

    /// <summary>Ce qui change le résultat : un état écrit avec d'autres valeurs n'est pas repris. Le nombre de fils n'y entre pas (résultat indépendant).</summary>
    public string Key => string.Create(CultureInfo.InvariantCulture,
        $"{string.Join(',', KerbHeights)}|{Show(FirstUse)}|{ProbeLaps}|{CoarseGenerations}x{CoarseLaps}|{Population}/{Elites}|{PartsLaps}|{string.Join(',', PartsLateral)}|{string.Join(',', PartsBrake)}|{string.Join(',', PartsTrail)}|{FineGenerations}x{FineLaps}|{FineLineSpreadMeters}/{FineSpeedSpread}/{FineBrakeSpread}|{ValidationLaps}|{HotLaps}|{Seed}|{FailureOffLineMeters}|{MaxSimulatedSeconds}");
}

/// <summary>Réglages importés d'un affinage fait ailleurs : le couple saute les étapes 2 et 3.</summary>
public sealed record AiLimitImport(LimitTuning Tuning, LimitUse Use, LimitCorridor Search, LimitCorridor Drive, float SlipTarget = .08f, float HybridKilojoules = 0f);

/// <summary>Un couple circuit et véhicule à traiter, avec tout ce qu'il faut pour le calculer sans entrée-sortie.</summary>
public sealed record AiLimitJob
{
    public required string StageId { get; init; }
    public required string VehicleId { get; init; }
    public required StageSetup Stage { get; init; }
    public required VehicleSpecs Specs { get; init; }
    public required string PhysicsHash { get; init; }
    public required string ModelSignature { get; init; }
    public required LimitEnvelopeRecord Envelope { get; init; }
    /// <summary>Partie historique du fichier (pilote historique) : reprise telle quelle dans le fichier livré.</summary>
    public required LearnedLine Historical { get; init; }
    /// <summary>Fichier livré actuellement, ou nul.</summary>
    public LearnedLine? Existing { get; init; }
    public AiLimitImport? Import { get; init; }
    public AiLimitOptions Options { get; init; } = new();
    /// <summary>Refait même un couple utilisable.</summary>
    public bool Force { get; init; }
}

public enum AiLimitOutcome { Delivered, Skipped, Verdict, Error }

/// <summary>Résultat d'un couple : le fichier à écrire (nul si le couple est sauté ou en erreur) et ce qu'on peut dire de la génération.</summary>
public sealed record AiLimitResult(AiLimitOutcome Outcome, LearnedLine? Line, string Reason);

/// <summary>Où l'état de chaque couple est gardé : fichier pour l'outil, mémoire pour les tests.</summary>
public interface IAiLimitStore
{
    AiLimitState? LoadState(AiLimitJob job);
    void SaveState(AiLimitJob job, AiLimitState state);
}

/// <summary>
/// Génération du bloc « pilote à la limite » d'un couple circuit et véhicule, sans entrée-sortie (plan 143, prompt 04) : cœur de <c>--ai-limit</c>.
/// Les étapes sont celles de <c>contrat-generation.md</c>, § 3 ; l'état est écrit à chaque génération d'un affinage et à chaque étape, puis relu à la reprise.
/// </summary>
public static class AiLimitGenerator
{
    /// <summary>Traite les couples un par un ; un couple en échec ou en erreur n'arrête pas les suivants. <paramref name="deliver"/> reçoit chaque résultat dès qu'il est connu.</summary>
    public static IReadOnlyList<AiLimitResult> RunAll(IEnumerable<AiLimitJob> jobs, IAiLimitStore store, Action<AiLimitJob, AiLimitResult> deliver, Action<string>? log = null, CancellationToken cancel = default)
    {
        List<AiLimitResult> results = [];
        foreach (AiLimitJob job in jobs)
        {
            cancel.ThrowIfCancellationRequested();
            AiLimitResult result;
            try { result = Run(job, store, log, cancel); }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or InvalidDataException or IOException)
            {
                result = new AiLimitResult(AiLimitOutcome.Error, null, exception.Message);
                log?.Invoke($"{job.StageId} {job.VehicleId} : erreur ({exception.Message})");
            }
            results.Add(result);
            deliver(job, result);
        }
        return results;
    }

    /// <summary>Marque des révisions et empreintes courantes, écrite à la fin d'un verdict : un verdict qui la porte est à jour.</summary>
    public static string Stamp(AiLimitJob job) => LimitFingerprint.Stamp(job.PhysicsHash, LimitFingerprint.Envelope(job.Envelope.Data), FreeCourse(job));

    private static string FreeCourse(AiLimitJob job) => LimitFingerprint.Course(new DrivableCorridor(job.Stage, new CorridorOptions { KeepPinches = true }));

    /// <summary>Le couple est-il à jour : bloc utilisable, ou verdict portant les révisions et empreintes courantes.</summary>
    public static bool IsCurrent(AiLimitJob job)
    {
        if (job.Existing is not { } existing) return false;
        if (existing.Limit is { } block)
        {
            DrivableCorridor drive = new(job.Stage, block.DriveCorridor.ToOptions(job.Specs));
            return LimitLine.Check(block, drive, job.Specs, job.PhysicsHash, job.ModelSignature, LimitFingerprint.Envelope(job.Envelope.Data)) == LimitStatus.Usable;
        }
        return existing.LimitVerdict is { } verdict && verdict.EndsWith(Stamp(job), StringComparison.Ordinal);
    }

    public static AiLimitResult Run(AiLimitJob job, IAiLimitStore store, Action<string>? log = null, CancellationToken cancel = default)
    {
        string name = $"{job.StageId} {job.VehicleId}";
        if (!job.Force && IsCurrent(job))
        {
            log?.Invoke($"{name} : à jour, sauté");
            return new AiLimitResult(AiLimitOutcome.Skipped, null, "à jour");
        }
        Pair pair = new(job, store, log, cancel);
        (LearnedLine line, bool delivered, string reason) = pair.Run();
        return new AiLimitResult(delivered ? AiLimitOutcome.Delivered : AiLimitOutcome.Verdict, line, reason);
    }

    /// <summary>Un relais dans les conditions demandées, avec ce qu'en dit le relevé.</summary>
    private sealed record Relay(StintRun Run, int Contacts, int Offences, int Laps)
    {
        public bool Valid => !Run.Lost && Run.LapSeconds.Count == Laps && Contacts == 0 && Offences == 0;
        public double Mean => Run.LapSeconds.Count == 0 ? double.PositiveInfinity : Run.LapSeconds.Average();
        public double Best => Run.LapSeconds.Count == 0 ? double.PositiveInfinity : Run.LapSeconds.Min();

        public string Why => Run.Lost ? $"perte ({Run.LossReason}) au tour {Run.LostAtLap} nœud {Run.LostAtNode}"
            : Run.LapSeconds.Count != Laps ? $"{Run.LapSeconds.Count} tours sur {Laps}"
            : Contacts > 0 ? $"{Contacts} contact(s)" : $"{Offences} sortie(s)";
    }

    private static readonly LimitRefineOptions Coarse = new();

    /// <summary>Relais de pluie : intensité, tours lancés et rapport minimal à son meilleur tour sec (L8).</summary>
    private const float WetMillimetersPerHour = 50f, WetSlowerThan = 1.02f;
    private const int WetLaps = 3;

    private sealed class Pair
    {
        private readonly AiLimitJob _job;
        private readonly IAiLimitStore _store;
        private readonly Action<string>? _log;
        private readonly CancellationToken _cancel;
        private readonly AiLimitOptions _o;
        private readonly VehicleSpecs _specs;
        private readonly LimitEnvelope _envelope;
        private readonly string _name, _envelopeHash;
        private readonly ConcurrentDictionary<LimitCorridor, DrivableCorridor> _corridors = [];
        private AiLimitState _state = null!;
        private string _lastWhy = "";

        public Pair(AiLimitJob job, IAiLimitStore store, Action<string>? log, CancellationToken cancel)
        {
            (_job, _store, _log, _cancel, _o, _specs) = (job, store, log, cancel, job.Options, job.Specs);
            _envelope = new LimitEnvelope(job.Envelope.Data);
            _envelopeHash = LimitFingerprint.Envelope(job.Envelope.Data);
            _name = $"{job.StageId} {job.VehicleId}";
        }

        private void Log(string text) { _log?.Invoke($"{_name} : {text}"); _state = _state with { Journal = [.. _state.Journal, text] }; }

        private DrivableCorridor Corridor(LimitCorridor c) => _corridors.GetOrAdd(c, key => new DrivableCorridor(_job.Stage, key.ToOptions(_specs)));

        private void Save()
        {
            _store.SaveState(_job, _state);
            _cancel.ThrowIfCancellationRequested();
        }

        private AiLimitState Fresh() => new()
        {
            Revisions = LimitRevisions.Current, PhysicsHash = _job.PhysicsHash, ModelSignature = _job.ModelSignature, EnvelopeHash = _envelopeHash,
            CourseHash = FreeCourse(_job), OptionsKey = _o.Key,
            // Une voiture à hybride part de la recharge entière d'un tour ; l'étape 1 la garde si le relais est valide et plus rapide qu'à 0.
            HybridKilojoules = _specs.Hybrid is not null ? LimitLine.DefaultHybridKilojoules : 0f,
        };

        /// <summary>Un état est repris s'il porte les révisions, les empreintes et les réglages courants ; sinon le couple repart de zéro.</summary>
        private AiLimitState? Resumable(AiLimitState? state)
        {
            if (state is null) return null;
            string? why = state.SchemaVersion != AiLimitState.CurrentSchemaVersion ? "schéma"
                : state.Revisions != LimitRevisions.Current ? "révisions"
                : state.PhysicsHash != _job.PhysicsHash || state.ModelSignature != _job.ModelSignature ? "physique"
                : state.EnvelopeHash != _envelopeHash ? "enveloppe"
                : state.CourseHash != FreeCourse(_job) ? "circuit"
                : state.OptionsKey != _o.Key ? "réglages" : null;
            if (why is not null) { _log?.Invoke($"{_name} : état ignoré ({why} différent), le couple repart de zéro"); return null; }
            return state;
        }

        public (LearnedLine Line, bool Delivered, string Reason) Run()
        {
            _state = Resumable(_store.LoadState(_job)) ?? Fresh();
            if (_state.Step > 0) _log?.Invoke($"{_name} : reprise après l'étape {_state.Step}{(_state.Refine is { } r ? $", génération {r.Generation}" : "")}");
            bool imported = _job.Import is not null;
            if (_state.Step < 1) { Step1(); Save(); }
            if (_state.Tuning is not null)
            {
                if (!imported && _state.Step < 2) { Refine(_o.CoarseGenerations, _o.CoarseLaps, Coarse.LineSpreadMeters, Coarse.SpeedSpread, Coarse.BrakeSpread, 0, hot: true, step: 2); }
                if (!imported && _state.Step < 3) { Parts(); }
                if (_state.Step < 3) { _state = _state with { Step = 3, PreFine = _state.Tuning, PreFineUse = _state.Use }; Save(); }
                for (int attempt = _state.Attempt; attempt <= 1; attempt++)
                {
                    if (_state.Step < 4) Refine(_o.FineGenerations, _o.FineLaps, _o.FineLineSpreadMeters, _o.FineSpeedSpread, _o.FineBrakeSpread, attempt, hot: false, step: 4);
                    if (Validated(_state.Tuning!, _state.Use, LimitKind.Refined) is { } delivered) return delivered;
                    if (_state.PreFine is { } before && !ReferenceEquals(before, _state.Tuning) && Validated(before, _state.PreFineUse, LimitKind.Refined) is { } fallback) return fallback;
                    _state = _state with { Step = 3, Attempt = attempt + 1, Refine = null, Tuning = _state.PreFine, Use = _state.PreFineUse };
                    Save();
                }
            }
            return Cran2();
        }

        // Étape 1 : couloir, ligne optimisée et premier relais (ou import).
        private void Step1()
        {
            if (_job.Import is { } import)
            {
                _state = _state with { Step = 1, Tuning = import.Tuning, Use = import.Use, SearchCorridor = import.Search, DriveCorridor = import.Drive, SlipTarget = import.SlipTarget, HybridKilojoules = import.HybridKilojoules };
                Log("réglages importés, étapes 2 et 3 sautées");
                return;
            }
            foreach (LimitUse use in new[] { _o.FirstUse, LimitLevel.CommonUse })
            {
                (LimitCorridor Search, LimitTuning Tuning, Relay Relay)[] tried = new (LimitCorridor, LimitTuning, Relay)[_o.KerbHeights.Length];
                Parallel.For(0, tried.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(_o.Threads, tried.Length) }, i =>
                {
                    LimitCorridor search = new(.1f, .3f, .08f, _o.KerbHeights[i], true);
                    LimitTuning tuning = LimitTuning.Of(OptimizedLine(search));
                    tried[i] = (search, tuning, Drive(Corridor(search with { InsetMeters = 0f }), tuning, use, .08f, _o.ProbeLaps, hot: false));
                });
                int best = -1;
                for (int i = 0; i < tried.Length; i++)
                {
                    Log(string.Create(CultureInfo.InvariantCulture, $"vibreur {tried[i].Search.MaxCurbHeightMeters:F2} m, parts {AiLimitOptions.Show(use)} : {(tried[i].Relay.Valid ? $"valide, moyenne {tried[i].Relay.Mean:F3} s" : tried[i].Relay.Why)}"));
                    if (tried[i].Relay.Valid && (best < 0 || tried[i].Relay.Mean < tried[best].Relay.Mean)) best = i;
                }
                if (best >= 0)
                {
                    _state = _state with { Step = 1, Tuning = tried[best].Tuning, Use = use, SearchCorridor = tried[best].Search, DriveCorridor = tried[best].Search with { InsetMeters = 0f } };
                    if (_state.HybridKilojoules > 0f)
                    {
                        Relay without = Drive(Corridor(tried[best].Search with { InsetMeters = 0f }), tried[best].Tuning, use, .08f, _o.ProbeLaps, hot: false, hybrid: 0f);
                        bool keep = !without.Valid || tried[best].Relay.Mean <= without.Mean;
                        Log(string.Create(CultureInfo.InvariantCulture, $"hybride {_state.HybridKilojoules:F0} kJ : moyenne {tried[best].Relay.Mean:F3} s contre {(without.Valid ? $"{without.Mean:F3} s" : "relais invalide")} sans ; {(keep ? "gardé" : "écarté")}"));
                        if (!keep) _state = _state with { HybridKilojoules = 0f };
                    }
                    return;
                }
            }
            LimitCorridor first = new(.1f, .3f, .08f, _o.KerbHeights[0], true);
            _state = _state with { Step = 1, Tuning = null, SearchCorridor = first, DriveCorridor = first with { InsetMeters = 0f }, Use = LimitLevel.CommonUse };
            Log("aucun relais valide sur la ligne optimisée");
        }

        private float[] OptimizedLine(LimitCorridor search)
        {
            DrivableCorridor corridor = Corridor(search);
            (RacingLine line, _) = LimitLineOptimizer.Optimize(RacingLine.Constant(corridor, 0f), _envelope, new LimitLineOptions { InsetMeters = 0f, YawAccelerationCost = 2e-6f });
            return [.. line.Offsets];
        }

        private LapRunOptions Conditions(bool hot, Action<PublishedStep>? observer = null) => new()
        {
            OpponentModel = true, TireStart = hot ? TireStartConditions.Optimal(in _specs, 20f) : null, FailureOffLineMeters = _o.FailureOffLineMeters,
            MaxSimulatedSeconds = _o.MaxSimulatedSeconds, StepObserver = observer,
        };

        private LimitGains Gains(float slip, float? hybrid = null) => new() { SlipTarget = slip, HybridKilojoules = hybrid ?? _state.HybridKilojoules };

        private AiDriver NewDriver(DrivableCorridor corridor, LimitControl control) =>
            new(in _specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f, BindsWetGrip = true };

        /// <summary>Un relais : un tour depuis l'arrêt, puis les tours comptés.</summary>
        private Relay Drive(DrivableCorridor corridor, LimitTuning tuning, LimitUse use, float slip, int laps, bool hot, float? hybrid = null)
        {
            LimitControl control = tuning.CreateControl(in _specs, corridor, _envelope, use, Gains(slip, hybrid));
            control.StartTires(Conditions(hot).TireStart, hot ? 1f : ColdTirePlateau.Of(_job.VehicleId));
            AiDriver driver = NewDriver(corridor, control);
            LimitLapWatch watch = new(_specs, _job.Stage, control, driver, 8);
            StintRun run = LapSimulation.RunStint(_job.Stage, in _specs, driver, 1, laps, Conditions(hot, watch.See));
            return new Relay(run, watch.Contacts, watch.Offences, laps);
        }

        private Relay Drive(LimitCorridor drive, LimitTuning tuning, LimitUse use, float slip, int laps, bool hot) => Drive(Corridor(drive), tuning, use, slip, laps, hot);

        /// <summary>Un relais sous la pluie (L8) : <see cref="WetLaps"/> tours lancés après un tour d'échauffement, 50 mm/h, eau liée au pilote.</summary>
        private Relay DriveWet(DrivableCorridor corridor, LimitTuning tuning, LimitUse use, float slip)
        {
            StageSetup wet = _job.Stage.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, WetMillimetersPerHour, 0, 1), InitialTrackWater.FromWeather, null);
            TrackWaterState water = wet.CreateWater()!;
            LimitControl control = tuning.CreateControl(in _specs, corridor, _envelope, use, Gains(slip));
            control.StartTires(null, ColdTirePlateau.Of(_job.VehicleId));
            AiDriver driver = NewDriver(corridor, control);
            driver.BindTrackState(water);
            LimitLapWatch watch = new(_specs, wet, control, driver, 8);
            // Un tour mouillé dure de deux à trois fois le sec : le budget de temps simulé suit.
            StintRun run = LapSimulation.RunStint(wet, in _specs, driver, 1, WetLaps, Conditions(false, watch.See) with { MaxSimulatedSeconds = 3f * _o.MaxSimulatedSeconds }, water: water);
            return new Relay(run, watch.Contacts, watch.Offences, WetLaps);
        }

        // Étapes 2 et 4 : affinage, repris à sa dernière génération.
        private void Refine(int generations, int laps, float line, float speed, float brake, int attempt, bool hot, int step)
        {
            if (generations <= 0) { _state = _state with { Step = step, Refine = null }; Save(); return; }
            DrivableCorridor corridor = Corridor(_state.DriveCorridor!);
            LimitUse use = _state.Use;
            float slip = _state.SlipTarget;
            LimitRefiner refiner = new(_job.Stage, in _specs, corridor, _envelope, use, Gains(slip), new LimitRefineOptions
            {
                Generations = generations, Laps = laps, Population = _o.Population, Elites = _o.Elites, LineSpreadMeters = line, SpeedSpread = speed, BrakeSpread = brake,
                Seed = _o.Seed + (ulong)attempt, Threads = _o.Threads, TirePlateau = hot ? 1f : ColdTirePlateau.Of(_job.VehicleId), Run = Conditions(hot),
            }, c => NewDriver(corridor, c));
            LimitRefineState? resume = _state.Refine is { } saved && saved.Mean.Length == refiner.StateLength && _state.Step == step - 1 ? saved : null;
            LimitTuning best = refiner.Run(_state.Tuning!, p => Log(string.Create(CultureInfo.InvariantCulture, $"étape {step}, génération {p.Generation + 1}/{generations} : centre {p.MeanSeconds:F3} s, meilleur {p.BestSeconds:F3} s, perdus {p.Lost}")), resume, state =>
            {
                _state = _state with { Refine = state };
                Save();
            });
            _state = _state with { Step = step, Tuning = best, Refine = null };
            Save();
        }

        // Étape 3 : parts, un relais de PartsLaps tours par combinaison.
        private void Parts()
        {
            DrivableCorridor corridor = Corridor(_state.DriveCorridor!);
            (float Lateral, float Brake, float Trail)[] combos = [.. _o.PartsLateral.SelectMany(l => _o.PartsBrake.SelectMany(b => _o.PartsTrail.Select(t => (l, b, t))))];
            Relay[] relays = new Relay[combos.Length];
            Parallel.For(0, combos.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(_o.Threads, combos.Length) },
                i => relays[i] = Drive(corridor, _state.Tuning!, new LimitUse(combos[i].Lateral, combos[i].Brake, _state.Use.Drive, combos[i].Trail), _state.SlipTarget, _o.PartsLaps, hot: false));
            int best = -1;
            for (int i = 0; i < combos.Length; i++)
                if (relays[i].Valid && (best < 0 || relays[i].Mean < relays[best].Mean)) best = i;
            LimitUse chosen = best < 0 ? _state.Use : new LimitUse(combos[best].Lateral, combos[best].Brake, _state.Use.Drive, combos[best].Trail);
            Log(best < 0 ? "parts : aucune combinaison valide, parts gardées" : string.Create(CultureInfo.InvariantCulture, $"parts {AiLimitOptions.Show(chosen)}, moyenne {relays[best].Mean:F3} s"));
            _state = _state with { Step = 3, Use = chosen, PreFine = _state.Tuning, PreFineUse = chosen };
            Save();
        }

        // Étape 5 : dix tours en conditions du jeu, puis trois tours à pneus chauds. Nul si le relais échoue.
        private (LearnedLine, bool, string)? Validated(LimitTuning tuning, LimitUse use, LimitKind kind)
        {
            LimitCorridor driveCorridor = _state.DriveCorridor!;
            DrivableCorridor corridor = Corridor(driveCorridor);
            Relay relay = Drive(corridor, tuning, use, _state.SlipTarget, _o.ValidationLaps, hot: false);
            Log(string.Create(CultureInfo.InvariantCulture, $"validation {kind} : {(relay.Valid ? $"valide, meilleur {relay.Best:F3} s, moyenne {relay.Mean:F3} s" : relay.Why)}"));
            if (!relay.Valid) { _lastWhy = relay.Why; return null; }
            // Le relais de pluie : valide et plus lent d'au moins 2 % que le meilleur tour sec, sinon le bloc n'est pas validé à la pluie (le jeu garde alors le pilote historique).
            Relay rain = DriveWet(corridor, tuning, use, _state.SlipTarget);
            bool wetValid = rain.Valid && rain.Best > WetSlowerThan * relay.Best;
            Log(string.Create(CultureInfo.InvariantCulture, $"pluie {WetMillimetersPerHour:F0} mm/h : {(rain.Valid ? $"valide, meilleur {rain.Best:F3} s ({rain.Best / relay.Best:F3} x le sec)" : rain.Why)} ; {(wetValid ? "validée" : "non validée")}"));
            double[] hot = _o.HotLaps > 0 ? [.. Drive(corridor, tuning, use, _state.SlipTarget, _o.HotLaps, hot: true).Run.LapSeconds] : [];
            LimitLine block = new()
            {
                Revisions = LimitRevisions.Current, Kind = kind, PhysicsHash = _job.PhysicsHash, ModelSignature = _job.ModelSignature, CourseHash = LimitFingerprint.Course(corridor),
                EnvelopeHash = _envelopeHash, Compound = _specs.TireCompoundName, MassKg = _specs.MassKg, SearchCorridor = _state.SearchCorridor!, DriveCorridor = driveCorridor,
                Use = use, SlipTarget = _state.SlipTarget, HybridKilojoules = _state.HybridKilojoules, OffsetsMeters = tuning.OffsetsMeters, SpeedScale = tuning.SpeedScale, BrakeScale = tuning.BrakeScale,
                ValidationLapSeconds = [.. relay.Run.LapSeconds], HotLapSeconds = hot, WetValidated = wetValid,
            };
            if (LimitLine.Check(block, corridor, in _specs, _job.PhysicsHash, _job.ModelSignature, _envelopeHash) != LimitStatus.Usable)
                throw new InvalidOperationException("Le bloc généré n'est pas utilisable par son propre contrôle.");
            LearnedLine line = _job.Historical with { SchemaVersion = LearnedLine.CurrentSchemaVersion, Limit = block, LimitVerdict = null };
            return (line, true, kind.ToString());
        }

        // Étape 6 : ligne optimisée, non affinée, aux parts communes.
        private (LearnedLine Line, bool Delivered, string Reason) Cran2()
        {
            LimitCorridor search = _state.SearchCorridor ?? new(.1f, .3f, .08f, _o.KerbHeights[0], true);
            _state = _state with { SearchCorridor = search, DriveCorridor = _state.DriveCorridor ?? search with { InsetMeters = 0f }, SlipTarget = _state.SlipTarget };
            LimitTuning tuning = LimitTuning.Of(OptimizedLine(search));
            if (Validated(tuning, LimitLevel.CommonUse, LimitKind.Optimized) is { } delivered) return delivered;
            string reason = $"{_lastWhy} {Stamp(_job)}";
            Log("aucun cran valide : verdict écrit");
            return (_job.Historical with { SchemaVersion = LearnedLine.CurrentSchemaVersion, Limit = null, LimitVerdict = reason }, false, reason);
        }
    }
}
