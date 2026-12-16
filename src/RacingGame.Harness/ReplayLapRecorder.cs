using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Replay;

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

    /// <summary>Un tour piloté par l'IA enregistré par un <see cref="ReplayRecorder"/>, avec l'état publié à chaque pas.</summary>
    public static LapRecording RecordLap(StageSetup stage, string stageId, string vehicleId, VehicleSpecs specs,
        string vehicleSha, string stageSha, float pace, float maxSeconds = 600f, RubberGrid? initialRubber = null)
    {
        DriverCapability capability = AiCapabilities.CapabilityOf(vehicleId, in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        ReplayRecorder recorder = new(new AiDriver(in specs, line, capability, pace), 30_000);
        TrackRubberState? rubber = initialRubber is null ? null : new(stage.Course.Road, initialRubber,
            new RubberSettings { DepositPerJoule = 1e-9f, MarblesPerJoule = 1e-9f });
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain, Rubber: rubber));
        PhysicsSession session = new(simulator, recorder, stage.Course, stage.Terrain);
        if (rubber is not null) session.ConfigureTrackRubber(rubber);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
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
        ReplayHeader header = new()
        {
            VehicleId = vehicleId, StageId = stageId, VehicleConfigSha256 = vehicleSha, StageConfigSha256 = stageSha,
            PhysicsHz = session.Rate.FrequencyHz, Origin = ReplayOrigin.VirtualDriver,
            DriverParameters = new Dictionary<string, string>
            {
                ["driver"] = nameof(AiDriver), ["pace"] = pace.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
            },
            Integrity = ReplayIntegrity.FromStep(in step)
        };
        return new LapRecording(recorder.ToFile(header, spawn, session.AttemptRubber, initialRubber is null ? 0f : 1f), step.Stage.IsFinished, states, stages);
    }

    public static List<PublishedStep> RunSteps(StageSetup stage, VehicleSpecs specs, IDriverCommandSource source, VehicleSpawn spawn, int steps)
    {
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, source, stage.Course, stage.Terrain);
        session.Reset(in spawn);
        List<PublishedStep> published = new(steps);
        for (int i = 0; i < steps; i++) published.Add(session.Advance());
        return published;
    }
}
