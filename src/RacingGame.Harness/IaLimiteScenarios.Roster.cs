using RacingGame.AI;
using RacingGame.AI.Limit;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Scénarios L1 à L6 du rythme et de l'intégration du pilote à la limite (plan 143, prompt 06) : les pilotes sont fabriqués par <see cref="AiRoster"/>, donc par le chemin du jeu.</summary>
public sealed partial class IaLimiteScenarios
{
    /// <summary>Avertissements de la résolution des lignes (aucun attendu : le bloc du contenu est à jour).</summary>
    public IReadOnlyList<string> Warnings { get { lock (_warnings) return [.. _warnings]; } }

    private AiLineSource Lines()
    {
        lock (_warnings)
            return _lines ??= new AiLineSource(relative => { string path = Path.Combine(_content, relative.Replace('/', Path.DirectorySeparatorChar)); return File.Exists(path) ? path : null; },
                Path.Combine(Path.GetTempPath(), "rg-ia-roster-" + Environment.ProcessId.ToString()), message => { lock (_warnings) _warnings.Add(message); });
    }

    /// <summary>Le pilote de l'emplacement <paramref name="slot"/> d'une grille de ce couple, fabriqué par <see cref="AiRoster"/> ; <paramref name="personality"/> nul : tirée de la graine.</summary>
    public AiDriver RosterDriver(int slot, int level, Func<int, DriverPersonality>? personality = null, ulong seed = 1)
    {
        AiRosterCar car = new(VehicleId, _specs, _configuration);
        return (AiDriver)new AiRoster(Lines(), level, seed, personality).Factory(_stage, StageId, [.. Enumerable.Repeat(car, slot + 1)])(slot);
    }

    /// <summary>Un relais d'un pilote de la grille et ce qu'en dit le relevé : murs touchés, sorties de piste.</summary>
    public sealed record RosterStint(StintRun Run, int Contacts, int Offences)
    {
        public bool Lost => Run.Lost;
        public double Best => Run.LapSeconds.Count == 0 ? double.NaN : Run.LapSeconds.Min();

        public override string ToString() =>
            $"[{string.Join("; ", Run.LapSeconds.Select(t => t.ToString("F3")))}] perdu={Run.Lost} ({Run.LossReason}, tour {Run.LostAtLap}, nœud {Run.LostAtNode}) murs={Contacts} sorties={Offences}";
    }

    /// <summary>Un relais avec le modèle des adversaires : <paramref name="warmupLaps"/> tours d'échauffement puis <paramref name="laps"/> tours lancés.</summary>
    public RosterStint Stint(AiDriver driver, int warmupLaps, int laps)
    {
        LimitLapWatch watch = new(_specs, _stage, driver.Limit ?? throw new InvalidOperationException("le pilote de la grille n'est pas à la limite"), driver, 8);
        StintRun run = LapSimulation.RunStint(_stage, in _specs, driver, warmupLaps, laps, new LapRunOptions { OpponentModel = true, StepObserver = watch.See });
        return new RosterStint(run, watch.Contacts, watch.Offences);
    }

    /// <summary>L1 : huit emplacements au niveau 100, un tour d'échauffement et trois tours lancés.</summary>
    public RosterStint[] NiveauCent()
    {
        RosterStint[] stints = new RosterStint[8];
        Parallel.For(0, stints.Length, slot => stints[slot] = Stint(RosterDriver(slot, 100), 1, 3));
        return stints;
    }

    /// <summary>L2 : personnalité neutre, niveaux 50, 80 et 100, un tour d'échauffement et deux tours lancés.</summary>
    public RosterStint[] OrdreDesNiveaux()
    {
        int[] levels = [50, 80, 100];
        RosterStint[] stints = new RosterStint[levels.Length];
        Parallel.For(0, levels.Length, i => stints[i] = Stint(RosterDriver(0, levels[i], _ => DriverPersonality.Neutral), 1, 2));
        return stints;
    }

    /// <summary>L3 : emplacement 3, 3 % d'erreurs, niveau 100, un tour d'échauffement et dix tours lancés.</summary>
    public RosterStint DixTours() =>
        Stint(RosterDriver(3, 100, slot => DriverPersonality.Draw(1, slot) with { MistakeRate = .03f }), 1, 10);

    /// <summary>L4 : emplacement 2, deux fois un tour d'échauffement et deux tours lancés.</summary>
    public RosterStint[] MemeGraine()
    {
        RosterStint[] stints = new RosterStint[2];
        Parallel.For(0, stints.Length, i => stints[i] = Stint(RosterDriver(2, 100), 1, 2));
        return stints;
    }

    /// <summary>L5 : octets alloués par <c>GetCommand</c> pendant <paramref name="seconds"/> s simulées commencées <paramref name="before"/> s avant la fin du premier tour : la fenêtre couvre le changement de tour.</summary>
    public long ZeroAllocation(float seconds, float before)
    {
        AiDriver driver = RosterDriver(1, 100);
        MeasuringSource source = new(driver, seconds, (int)(before * _corridor.Count / ReferenceLapSeconds));
        LapSimulation.Run(_stage, in _specs, driver, 1, new LapRunOptions { OpponentModel = true, MaxSimulatedSeconds = 400f }, source);
        if (source.MeasuredSeconds < seconds) throw new InvalidOperationException($"seulement {source.MeasuredSeconds:F1} s mesurées sur {seconds:F0} s");
        if (source.LapsSeen < 1) throw new InvalidOperationException("la fenêtre ne couvre aucun changement de tour");
        return source.AllocatedBytes;
    }

    private sealed class MeasuringSource(AiDriver driver, float seconds, int nodesBeforeEnd) : IDriverCommandSource
    {
        private bool _measuring;
        public long AllocatedBytes { get; private set; }
        public float MeasuredSeconds { get; private set; }
        public int LapsSeen { get; private set; }
        public bool ReadsSharedTrackState => driver.ReadsSharedTrackState;
        public void Reset() => driver.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            if (!_measuring && driver.LoopsCompleted == 1 && driver.NodeIndex >= driver.Line.Corridor.Count - nodesBeforeEnd) _measuring = true;
            if (!_measuring || MeasuredSeconds >= seconds) return driver.GetCommand(in step, in observation);
            int loops = driver.LoopsCompleted;
            long before = GC.GetAllocatedBytesForCurrentThread();
            DriverInputs inputs = driver.GetCommand(in step, in observation);
            AllocatedBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            MeasuredSeconds += step.DeltaSeconds;
            if (driver.LoopsCompleted != loops) LapsSeen++;
            return inputs;
        }
    }

    /// <summary>Commandes d'un pilote pendant <paramref name="seconds"/> s simulées, une par pas.</summary>
    private static List<(float Wheel, float Throttle, float Brake, int Gear)> Record(StageSetup stage, in VehicleSpecs specs, AiDriver driver, float seconds)
    {
        List<(float, float, float, int)> log = [];
        LapSimulation.Run(stage, in specs, driver, 1, new LapRunOptions { OpponentModel = true, MaxSimulatedSeconds = seconds }, new RecordingSource(driver, log));
        return log;
    }

    private sealed class RecordingSource(AiDriver driver, List<(float, float, float, int)> log) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => driver.ReadsSharedTrackState;
        public void Reset() => driver.Reset();

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            DriverInputs inputs = driver.GetCommand(in step, in observation);
            log.Add((inputs.SteeringWheelAngleRad, inputs.Throttle, inputs.Brake, inputs.RequestedGear));
            return inputs;
        }
    }

    /// <summary>Résultat de L6 : nombre de commandes comparées, et si elles sont identiques au bit.</summary>
    public sealed record HistoricalRun(int Commands, bool Identical, IReadOnlyList<string> Warnings);

    /// <summary>
    /// L6 : le pilote de <see cref="AiRoster"/> contre le pilote construit comme au plan 141 sur la même ligne, 60 s. <paramref name="openStage"/> : une spéciale ouverte synthétique ;
    /// sinon l'ovale synthétique avec une ligne de version 1 dont l'enveloppe est impossible à mesurer (repli sur le pilote historique).
    /// </summary>
    public static HistoricalRun HistoriqueIdentique(string contentDirectory, bool openStage, string vehicleId = "porsche_992_gt3_cup")
    {
        string vehicleJson = Path.Combine(contentDirectory, "vehicles", vehicleId, "vehicle.json");
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(vehicleJson).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        StageSetup stage = openStage ? SyntheticStage.Chicane() : SyntheticStage.Oval();
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-ia-historique-"));
        List<string> warnings = [];
        try
        {
            string content = Path.Combine(root, "content"), cache = Path.Combine(root, "cache");
            string? Disk(string relative) { string path = Path.Combine(content, relative); return File.Exists(path) ? path : null; }
            LimitEnvelopeSource envelopes = new(Disk, cache, _ => null, warnings.Add);
            if (!openStage)
            {
                SyntheticStage.WriteOval(Path.Combine(content, "stages", "oval"));
                Directory.CreateDirectory(Path.Combine(content, "vehicles", vehicleId));
                File.Copy(vehicleJson, Path.Combine(content, "vehicles", vehicleId, "vehicle.json"));
            }
            const string stageId = "oval";
            AiLineSource lines = new(Disk, cache, warnings.Add, envelopes);
            LearnedLine computed = lines.Resolve(stage, stageId, vehicleId, in specs, configuration, out _);
            if (!openStage) LearnedLineFile.Save(LearnedLineFile.PathFor(Path.Combine(content, "stages"), stageId, vehicleId), computed with { SchemaVersion = 1, Learned = true });
            LearnedLine line = openStage ? computed : LearnedLineFile.Load(LearnedLineFile.PathFor(Path.Combine(content, "stages"), stageId, vehicleId));
            AiRosterCar car = new(vehicleId, specs, configuration);
            AiDriver fromRoster = (AiDriver)new AiRoster(new AiLineSource(Disk, cache, warnings.Add, envelopes), 80).Factory(stage, stageId, [car])(0);
            AiDriver byHand = new(in specs, line.LineOn(stage, in specs), line.Capability, line.Pace, line.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction)
            { Style = new DriverStyle(DriverPersonality.Draw(AiRoster.DefaultSeed, 0), 80, AiRoster.DefaultSeed, 0), BindsWetGrip = true };
            if (fromRoster.Limit is not null) return new HistoricalRun(0, false, warnings);
            List<(float Wheel, float Throttle, float Brake, int Gear)> a = Record(stage, in specs, fromRoster, 60f), b = Record(stage, in specs, byHand, 60f);
            return new HistoricalRun(a.Count, a.Count > 0 && a.SequenceEqual(b), warnings);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>L'énergie hybride du bloc et le nombre de stations où le pilote de la grille tient le bouton de déploiement.</summary>
    public (float Kilojoules, int BoostedStations) Hybrid()
    {
        AiDriver driver = RosterDriver(0, 100);
        int boosted = 0;
        foreach (float boost in driver.Limit!.Course.Boost) if (boost > 0f) boosted++;
        return (_block.HybridKilojoules, boosted);
    }

    /// <summary>Résolution d'un couple du contenu avec un cache à part, pour mesurer la composition : le pilote à la limite (<see cref="AiLineSource.ResolveLimit"/>) et le pilote historique (<see cref="AiLineSource.Resolve"/>).</summary>
    public sealed class CompositionRig(string contentDirectory, string stageId, string vehicleId, string cacheDirectory)
    {
        private readonly StageSetup _stage = HarnessLoader.LoadStage(Path.Combine(contentDirectory, "stages"), stageId);
        private readonly VehicleConfiguration _configuration = VehicleConfigLoader.LoadPackage(Path.Combine(contentDirectory, "vehicles", vehicleId, "vehicle.json")).Physics;
        private readonly List<string> _warnings = [];
        private AiLineSource? _lines;

        public IReadOnlyList<string> Warnings => _warnings;

        private AiLineSource Lines => _lines ??= new AiLineSource(relative => { string path = Path.Combine(contentDirectory, relative.Replace('/', Path.DirectorySeparatorChar)); return File.Exists(path) ? path : null; }, cacheDirectory, _warnings.Add);

        public LimitPlan? ResolveLimit() { VehicleSpecs specs = _configuration.ToVehicleSpecs(); return Lines.ResolveLimit(_stage, stageId, vehicleId, in specs, _configuration); }

        public LearnedLine ResolveHistorical(out LineOrigin origin) { VehicleSpecs specs = _configuration.ToVehicleSpecs(); return Lines.Resolve(_stage, stageId, vehicleId, in specs, _configuration, out origin); }
    }
}
