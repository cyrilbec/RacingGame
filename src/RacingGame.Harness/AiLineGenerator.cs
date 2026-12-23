using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Recherche puis validation de la ligne apprise d'un couple circuit et véhicule, sans entrée-sortie (plan 141, prompt 02) : cœur de l'outil <c>--ai-lines</c>.</summary>
public static class AiLineGenerator
{
    /// <summary>Essais de validation, chacun 1 % plus lent : jusqu'à 10 % de moins. Une ligne sûre un peu lente vaut mieux que pas de ligne (IndyCar à Long Beach).</summary>
    public const int MaxValidationAttempts = 12;
    public const float StartPace = .6f, ValidationPaceStep = .99f;

    public sealed record Outcome(LearnedLine? Line, string? Reason, OptimalLapResult? Search);

    /// <summary>Signature du mode de calcul, comme <c>TourOptimalScenarios.VerifyUpToDate</c>.</summary>
    public static string ModelSignatureOf(string vehicleId, VehicleConfiguration configuration) =>
        PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, PhysicsModelConfiguration.RevisionOf(configuration))]);

    /// <summary>Recherche puis validation d'un couple, sans entrée-sortie.</summary>
    public static Outcome Generate(StageSetup stage, string stageId, string vehicleId, in VehicleSpecs specs, string sourceHash, string modelSignature,
        int iterations, int parallelism, int validationLaps)
    {
        DriverCapability capability = DriverCapabilityProbe.Measure(in specs);
        OptimalLapResult result = OptimalLapSearch.Run(stage, in specs, capability, new OptimalLapOptions
        {
            Method = OptimalLapMethod.Learning, MaxIterations = iterations, MaxSeconds = double.PositiveInfinity, Seed = 0, Limits = TrackLimits.Curbs,
            MaxParallelism = parallelism, Run = new LapRunOptions { OpponentModel = true }, BrakeFraction = SpeedProfile.RobustBrakeFraction, StartPace = StartPace,
        });
        if (!result.Valid) return new Outcome(null, "aucun tour valide", result);

        LapRunOptions validation = new() { OpponentModel = true, TireStart = TireStartConditions.Optimal(in specs, 20f) };
        float pace = result.Pace;
        string reason = "";
        for (int attempt = 0; attempt < MaxValidationAttempts; attempt++)
        {
            AiDriver driver = new(in specs, new RacingLine(result.CreateCorridor(stage), result.LineOffsets), capability, pace, result.SpeedScale, brakeFraction: SpeedProfile.RobustBrakeFraction);
            StintRun stint = LapSimulation.RunStint(stage, in specs, driver, result.WarmupLaps, validationLaps, validation);
            if (!stint.Lost && stint.LimitExcessLaps == 0 && stint.LapSeconds.Count == validationLaps)
                return new Outcome(new LearnedLine
                {
                    StageId = stageId, VehicleId = vehicleId, SourceHash = sourceHash, ModelSignature = modelSignature, Learned = true, Limits = TrackLimits.Curbs,
                    NodeCount = result.LineOffsets.Count, LineOffsetsMeters = [.. result.LineOffsets], SpeedScale = [.. result.SpeedScale], Pace = pace, SearchPace = result.Pace,
                    WarmupLaps = result.WarmupLaps, Capability = capability, SearchLapSeconds = result.LapSeconds, RegularLapSeconds = result.RegularSeconds,
                    Iterations = result.Iterations, ValidationLapSeconds = [.. stint.LapSeconds],
                }, null, result);
            reason = stint.Lost ? $"validation : {stint.LossReason} au tour {stint.LostAtLap}" : "validation : hors limites";
            pace *= ValidationPaceStep;
        }
        return new Outcome(null, reason, result);
    }
}
