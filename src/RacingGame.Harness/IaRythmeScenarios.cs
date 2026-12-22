using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Briques des scénarios du rythme des IA (plan 141, contrat-scenarios.md) : Sebring, <c>porsche_992_gt3_cup</c>, ligne apprise livrée,
/// une IA seule sur la piste avec le modèle des adversaires et un <see cref="DriverStyle"/>. Les seuils sont dans <c>IaRythmeTests</c>.
/// </summary>
public sealed class IaRythmeScenarios
{
    public const string StageId = "sebring";
    public const string VehicleId = "porsche_992_gt3_cup";

    private readonly StageSetup _stage;
    private readonly VehicleSpecs _specs;
    private readonly LearnedLine _line;

    private IaRythmeScenarios(StageSetup stage, VehicleSpecs specs, LearnedLine line)
    {
        _stage = stage;
        _specs = specs;
        _line = line;
        ReferenceLapSeconds = line.ValidationLapSeconds.Min();
    }

    /// <summary>Tour de référence T_ref : le plus court des tours de validation du fichier de ligne, en secondes.</summary>
    public double ReferenceLapSeconds { get; }

    /// <summary>Charge la ligne livrée ; échoue avec « régénérer : --ai-lines » si elle n'est pas utilisable.</summary>
    public static IaRythmeScenarios Load(string contentDirectory)
    {
        string stages = Path.Combine(contentDirectory, "stages");
        string vehicleJson = Path.Combine(contentDirectory, "vehicles", VehicleId, "vehicle.json");
        LearnedLine line = LearnedLineFile.Load(LearnedLineFile.PathFor(stages, StageId, VehicleId));
        StageSetup stage = HarnessLoader.LoadStage(stages, StageId);
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        string hash = OptimalTrajectoryFile.ComputeSourceHash(vehicleJson, Path.Combine(stages, StageId, "stage.json"));
        LineStatus status = LearnedLineFile.Check(line, stage, in specs, hash, AiLineGenerator.ModelSignatureOf(VehicleId, configuration));
        if (status != LineStatus.Usable) throw new InvalidOperationException($"ligne apprise {status} : régénérer : --ai-lines --stage {StageId} --vehicle {VehicleId}");
        return new IaRythmeScenarios(stage, specs, line);
    }

    /// <summary>Un pilote de la ligne livrée, avec le style donné (ou sans).</summary>
    public AiDriver CreateDriver(DriverStyle? style) =>
        new(in _specs, _line.LineOn(_stage, in _specs), _line.Capability, _line.Pace, _line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction) { Style = style };

    /// <summary>Un relais avec le modèle des adversaires : <paramref name="warmupLaps"/> tours d'échauffement puis <paramref name="laps"/> tours lancés.</summary>
    public StintRun Stint(DriverPersonality personality, int slot, int level, int warmupLaps, int laps, ulong seed = 1) =>
        LapSimulation.RunStint(_stage, in _specs, CreateDriver(new DriverStyle(personality, level, seed, slot)), warmupLaps, laps,
            new LapRunOptions { OpponentModel = true });

    /// <summary>S8 : relais sous une pluie constante de <paramref name="millimetersPerHour"/> mm/h, avec le modèle des adversaires et un pilote
    /// <c>BindsWetGrip</c> dont l'eau est liée par <see cref="IDriverCommandSource.BindTrackState"/>, comme le fait le monde de la course.</summary>
    public StintRun WetStint(DriverPersonality personality, int slot, int level, int warmupLaps, int laps, float millimetersPerHour = 50f, ulong seed = 1)
    {
        StageSetup wet = _stage.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, millimetersPerHour, 0, 1), InitialTrackWater.FromWeather, null);
        TrackWaterState water = wet.CreateWater()!;
        AiDriver driver = new(in _specs, _line.LineOn(wet, in _specs), _line.Capability, _line.Pace, _line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
        { Style = new DriverStyle(personality, level, seed, slot), BindsWetGrip = true };
        driver.BindTrackState(water);
        return LapSimulation.RunStint(wet, in _specs, driver, warmupLaps, laps, new LapRunOptions { OpponentModel = true }, water: water);
    }

    /// <summary>Octets alloués par <c>AiDriver.GetCommand</c> pendant <paramref name="seconds"/> s simulées, après <paramref name="warmupLaps"/> tour d'échauffement.</summary>
    public long MeasureGetCommandAllocations(DriverPersonality personality, int slot, int level, int warmupLaps, float seconds)
    {
        AiDriver driver = CreateDriver(new DriverStyle(personality, level, 1, slot));
        MeasuringSource source = new(driver, warmupLaps, seconds);
        LapSimulation.Run(_stage, in _specs, driver, warmupLaps, new LapRunOptions { OpponentModel = true, MaxSimulatedSeconds = 300f }, source);
        if (source.MeasuredSeconds < seconds) throw new InvalidOperationException($"seulement {source.MeasuredSeconds:F1} s mesurées sur {seconds:F0} s");
        return source.AllocatedBytes;
    }

    private sealed class MeasuringSource(AiDriver driver, int warmupLaps, float seconds) : IDriverCommandSource
    {
        public long AllocatedBytes { get; private set; }
        public float MeasuredSeconds { get; private set; }
        public bool ReadsSharedTrackState => driver.ReadsSharedTrackState;
        public void Reset() => driver.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            if (driver.LoopsCompleted < warmupLaps || MeasuredSeconds >= seconds) return driver.GetCommand(in step, in observation);
            long before = GC.GetAllocatedBytesForCurrentThread();
            DriverInputs inputs = driver.GetCommand(in step, in observation);
            AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            MeasuredSeconds += step.DeltaSeconds;
            return inputs;
        }
    }
}
