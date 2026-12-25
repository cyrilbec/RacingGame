using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Un relais dans les conditions demandées, avec ce qu'en dit le relevé.</summary>
public sealed record AiLimitRelay(StintRun Run, int Contacts, int Offences, int Laps)
{
    /// <summary>Sans perte, tous les tours, sans contact ni sortie (<c>contrat-generation.md</c>, § 3).</summary>
    public bool Valid => (!Run.Lost && Run.LapSeconds.Count == Laps || OutOfFuel) && Contacts == 0 && Offences == 0;

    /// <summary>Le réservoir du manifeste ne couvre pas le relais : ce n'est pas une faute de conduite, et huit tours sur dix au moins ont été jugés.</summary>
    private bool OutOfFuel => Run.LossReason == "fuel" && Run.LapSeconds.Count >= Math.Max(1, (int)Math.Ceiling(.8 * Laps));


    public double Mean => Run.LapSeconds.Count == 0 ? double.PositiveInfinity : Run.LapSeconds.Average();
    public double Best => Run.LapSeconds.Count == 0 ? double.PositiveInfinity : Run.LapSeconds.Min();

    public string Why => Run.Lost ? $"perte ({Run.LossReason}) au tour {Run.LostAtLap} nœud {Run.LostAtNode}"
        : Run.LapSeconds.Count != Laps ? $"{Run.LapSeconds.Count} tours sur {Laps}"
        : Contacts > 0 ? $"{Contacts} contact(s)" : $"{Offences} sortie(s)";
}

/// <summary>Conditions d'un relais : sec à froid (celles du jeu), sous la pluie, ou à pneus chauds.</summary>
public enum AiLimitRelayKind { Dry, Wet, Hot }

/// <summary>Un relais à conduire. <see cref="Cancel"/> l'abandonne (une exception d'annulation) ; <see cref="OnFault"/> est appelé une fois, dès le premier contact ou la première sortie.</summary>
public sealed record AiLimitRelayRequest
{
    public AiLimitRelayKind Kind { get; init; }
    public required LimitTuning Tuning { get; init; }
    public LimitUse Use { get; init; }
    public float SlipTarget { get; init; } = .08f;
    public float HybridKilojoules { get; init; }
    public int Laps { get; init; }
    public CancellationToken Cancel { get; init; }
    public Action? OnFault { get; init; }
    /// <summary>Numéro du relais parmi ceux qui courent ensemble, et suivi de sa voiture depuis son propre fil ; nul : aucun. Ne change pas le résultat.</summary>
    public int Car { get; init; }
    public Action<LimitLiveSample>? Live { get; init; }
}

/// <summary>Un affinage : réglage de départ, réglages de la recherche et graine.</summary>
public sealed record AiLimitRefineRequest(LimitTuning Start, LimitUse Use, float SlipTarget, float HybridKilojoules, int Generations, int Laps, float LineSpreadMeters, float SpeedSpread, float BrakeSpread, ulong Seed, bool Hot)
{
    /// <summary>Reçoit tout ce que chaque génération a essayé (visualisation) ; nul : rien n'est relevé. Ne change pas le résultat.</summary>
    public Action<LimitRefineGeneration>? Observer { get; init; }
    /// <summary>Suit les essais pendant qu'ils roulent ; nul : aucun. Ne change pas le résultat.</summary>
    public Action<LimitLiveSample>? Live { get; init; }
}

/// <summary>
/// Les calculs de simulation d'un couple, seuls coûteux de <see cref="AiLimitGenerator"/> : remplaçables dans les tests par des relais factices.
/// Les méthodes sont appelées depuis plusieurs fils à la fois (relais en parallèle) et ne gardent aucun état modifiable partagé.
/// </summary>
public interface IAiLimitEngine
{
    float[] OptimizedLine(DrivableCorridor corridor);
    AiLimitRelay Drive(AiLimitRelayRequest request, DrivableCorridor corridor);
    /// <param name="resume">État d'un affinage interrompu ; ignoré s'il ne correspond pas à la recherche.</param>
    LimitTuning Refine(AiLimitRefineRequest request, DrivableCorridor corridor, Action<LimitRefineProgress> report, LimitRefineState? resume, Action<LimitRefineState> checkpoint);
}

/// <summary>Le vrai calcul : simulation du jeu et affinage de <see cref="LimitRefiner"/>.</summary>
public sealed class AiLimitEngine : IAiLimitEngine
{
    /// <summary>Relais de pluie : intensité (mm/h) et tours lancés ; le rapport minimal à son meilleur tour sec (L8) est jugé par <see cref="AiLimitGenerator"/>.</summary>
    public const float WetMillimetersPerHour = 50f;
    public const int WetLaps = 3;

    private readonly AiLimitJob _job;
    private readonly AiLimitOptions _o;
    private readonly VehicleSpecs _specs;
    private readonly LimitEnvelope _envelope;

    /// <summary>Ordonnanceur commun à tous les couples en cours (budget de fils) ; nul : le pool. À passer à <c>LimitRefineOptions.Scheduler</c> (voir <see cref="Refine"/>).</summary>
    public TaskScheduler? Scheduler { get; }

    public AiLimitEngine(AiLimitJob job, TaskScheduler? scheduler)
    {
        (_job, Scheduler, _o, _specs) = (job, scheduler, job.Options, job.Specs);
        _envelope = new LimitEnvelope(job.Envelope.Data);
    }

    public float[] OptimizedLine(DrivableCorridor corridor)
    {
        (RacingLine line, _) = LimitLineOptimizer.Optimize(RacingLine.Constant(corridor, 0f), _envelope, new LimitLineOptions { InsetMeters = 0f, YawAccelerationCost = 2e-6f });
        return [.. line.Offsets];
    }

    private LapRunOptions Conditions(bool hot, Action<PublishedStep>? observer = null) => new()
    {
        OpponentModel = true, TireStart = hot ? TireStartConditions.Optimal(in _specs, 20f) : null, FailureOffLineMeters = _o.FailureOffLineMeters,
        MaxSimulatedSeconds = _o.MaxSimulatedSeconds, StepObserver = observer,
    };

    private static LimitGains Gains(float slip, float hybridKilojoules) => new() { SlipTarget = slip, HybridKilojoules = hybridKilojoules };

    private AiDriver NewDriver(DrivableCorridor corridor, LimitControl control) =>
        new(in _specs, new RacingLine(corridor, control.Path.NodeOffsets), new DriverCapability([1f, 1f], [1f, 1f], 1f, 0f, 90f)) { Limit = control, MaxWheelRateRadPerSec = 16f, BindsWetGrip = true };

    /// <summary>
    /// Un relais : un tour depuis l'arrêt, puis les tours comptés. Sous la pluie (L8), 50 mm/h et eau liée au pilote, avec un budget de temps simulé triple (un tour
    /// mouillé dure de deux à trois fois le sec). Chaque relais a ses propres objets de simulation ; seuls le circuit, l'enveloppe et le réglage, jamais modifiés, sont partagés.
    /// </summary>
    public AiLimitRelay Drive(AiLimitRelayRequest request, DrivableCorridor corridor)
    {
        bool wet = request.Kind == AiLimitRelayKind.Wet, hot = request.Kind == AiLimitRelayKind.Hot;
        StageSetup stage = _job.Stage;
        TrackWaterState? water = null;
        if (wet)
        {
            stage = _job.Stage.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, WetMillimetersPerHour, 0, 1), InitialTrackWater.FromWeather, null);
            water = stage.CreateWater()!;
        }
        LimitControl control = request.Tuning.CreateControl(in _specs, corridor, _envelope, request.Use, Gains(request.SlipTarget, request.HybridKilojoules));
        control.StartTires(Conditions(hot).TireStart, hot ? 1f : ColdTirePlateau.Of(_job.VehicleId));
        AiDriver driver = NewDriver(corridor, control);
        if (water is not null) driver.BindTrackState(water);
        LimitLapWatch watch = new(_specs, stage, control, driver, 8);
        bool faulted = false;
        LimitPathRecorder? recorder = request.Live is { } live ? new(watch, driver, (lap, at) => live(new LimitLiveSample(request.Car, LimitLiveState.Running, lap, at))) : null;
        LapRunOptions run = Conditions(hot, step =>
        {
            request.Cancel.ThrowIfCancellationRequested();
            if (recorder is null) watch.See(step); else recorder.See(step);
            if (!faulted && request.OnFault is not null && watch.Contacts + watch.Offences > 0) { faulted = true; request.OnFault(); }
        });
        if (wet) run = run with { MaxSimulatedSeconds = 3f * _o.MaxSimulatedSeconds };
        StintRun result = LapSimulation.RunStint(stage, in _specs, driver, 1, request.Laps, run, water: water);
        AiLimitRelay relay = new(result, watch.Contacts, watch.Offences, request.Laps);
        request.Live?.Invoke(new LimitLiveSample(request.Car, relay.Valid ? LimitLiveState.Done : LimitLiveState.Lost, 0, default, relay.Mean));
        return relay;
    }

    public LimitTuning Refine(AiLimitRefineRequest request, DrivableCorridor corridor, Action<LimitRefineProgress> report, LimitRefineState? resume, Action<LimitRefineState> checkpoint)
    {
        LimitRefiner refiner = new(_job.Stage, in _specs, corridor, _envelope, request.Use, Gains(request.SlipTarget, request.HybridKilojoules), new LimitRefineOptions
        {
            Generations = request.Generations, Laps = request.Laps, Population = _o.Population, Elites = _o.Elites,
            LineSpreadMeters = request.LineSpreadMeters, SpeedSpread = request.SpeedSpread, BrakeSpread = request.BrakeSpread,
            Seed = request.Seed, Threads = _o.Threads, TirePlateau = request.Hot ? 1f : ColdTirePlateau.Of(_job.VehicleId), Run = Conditions(request.Hot),
            Scheduler = Scheduler, PatienceGenerations = request.Hot ? _o.CoarsePatience : _o.FinePatience, MinGainSeconds = _o.MinGainSeconds, Observer = request.Observer, Live = request.Live,
        }, c => NewDriver(corridor, c));
        if (resume is not null && resume.Mean.Length != refiner.StateLength) resume = null;
        return refiner.Run(request.Start, report, resume, checkpoint);
    }
}
