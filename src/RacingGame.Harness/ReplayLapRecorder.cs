using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;
using RacingGame.Physics.Configuration;

namespace RacingGame.Harness;

/// <summary>Enregistrement d'un tour piloté par l'IA, lu par l'outil <c>--ai-lap</c> et par les contrôles de rejeu.</summary>
public static class ReplayLapRecorder
{
    public const float AiPace = .85f;

    public sealed class LapRecording(ReplayFile file, bool finished, List<VehicleState> states, List<StageStatus> stages)
    {
        public ReplayFile File { get; } = file;
        public bool Finished { get; } = finished;
        public List<VehicleState> States { get; } = states;
        public List<StageStatus> Stages { get; } = stages;
    }

    /// <summary>
    /// Un tour piloté par l'IA enregistré par un <see cref="ReplayRecorder"/>, avec l'état publié à chaque pas. La session est
    /// assemblée par <see cref="SessionComposer"/>, comme celle du jeu (gomme, eau, pneus au départ, murs de pneus, objets mobiles,
    /// direction, impacts de roue) : sinon le rejeu par l'hôte diverge dès les premiers pas. <paramref name="rubberLevel"/> : part de
    /// la gomme de référence du circuit (<see cref="StageSetup.RubberBaseline"/>) posée au départ.
    /// </summary>
    public static LapRecording RecordLap(StageSetup stage, string stageId, string vehicleId, VehicleSpecs specs,
        string vehicleSha, string stageSha, float pace, float maxSeconds = 600f, float rubberLevel = 0f)
    {
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        ReplayRecorder recorder = new(new AiDriver(in specs, line, capability, pace), 30_000);
        ComposedSession composed = Compose(stage, specs, recorder, rubberLevel);
        PhysicsSession session = composed.Session;
        VehicleSpawn spawn = composed.Spawn;
        session.Reset(in spawn);
        List<VehicleState> states = [];
        List<StageStatus> stages = [];
        PublishedStep step = default;
        int limit = (int)(maxSeconds * session.Rate.FrequencyHz);
        while (states.Count < limit && !step.Stage.IsFinished)
        {
            step = session.Advance();
            states.Add(step.Vehicle.State);
            stages.Add(step.Stage);
        }
        ReplayHeader header = new ReplayHeader
        {
            VehicleId = vehicleId, StageId = stageId, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha,
            PhysicsHz = session.Rate.FrequencyHz, Origin = ReplayOrigin.VirtualDriver, PhysicsModelSignature = SignatureOf(vehicleId, in specs),
            DriverParameters = new Dictionary<string, string>
            {
                ["driver"] = nameof(AiDriver), ["pace"] = pace.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
            },
            Integrity = ReplayIntegrity.FromStep(in step)
        }.With(ReplayConditions.Of(stage));
        return new LapRecording(recorder.ToFile(header, spawn, session.AttemptRubber, rubberLevel), step.Stage.IsFinished, states, stages);
    }

    /// <summary>Session d'une voiture pilotée par <paramref name="source"/>, assemblée comme celle du jeu, hors rejeu.</summary>
    private static ComposedSession Compose(StageSetup stage, VehicleSpecs specs, IDriverCommandSource source, float rubberLevel) =>
        // La configuration ne sert qu'au pilote du jeu, remplacé ici par la source.
        SessionComposer.Compose(new(new VehicleConfiguration(), specs, stage, new SimulationRate(SimulationRate.ReferenceFrequencyHz),
            DriverOverride: source, RubberLevel: rubberLevel));

    /// <summary>Rejeu de <paramref name="file"/> assemblé comme celui du jeu (en-tête, gomme et conditions du fichier).</summary>
    public static List<PublishedStep> Replay(StageSetup stage, VehicleSpecs specs, ReplayFile file)
    {
        ComposedSession composed = SessionComposer.Compose(new(new VehicleConfiguration(), specs, stage, new SimulationRate(file.Header.PhysicsHz), file));
        composed.Session.Reset(composed.Spawn);
        List<PublishedStep> published = new(file.StepCount);
        for (int i = 0; i < file.StepCount; i++) published.Add(composed.Session.Advance());
        return published;
    }

    /// <summary>Mode de calcul d'une grille d'une seule voiture, comme l'écrit l'hôte : sans lui, le client refuse le rejeu.</summary>
    public static string SignatureOf(string vehicleId, in VehicleSpecs specs) =>
        PhysicsModelSignature.Build([new PhysicsModelCar(vehicleId, specs.PhysicsModel?.Revision ?? PhysicsModelRevision.Historical)]);

    public static List<PublishedStep> RunSteps(StageSetup stage, VehicleSpecs specs, IDriverCommandSource source, VehicleSpawn spawn, int steps)
    {
        PhysicsSession session = Compose(stage, specs, source, 0f).Session;
        session.Reset(in spawn);
        List<PublishedStep> published = new(steps);
        for (int i = 0; i < steps; i++) published.Add(session.Advance());
        return published;
    }
}
