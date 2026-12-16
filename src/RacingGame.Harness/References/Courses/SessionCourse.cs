using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness.References.Courses;

/// <summary>Circuits chargés une seule fois par processus (fixture paresseuse) pour les courses de référence du lot B.</summary>
internal static class CourseStages
{
    private static readonly Lazy<StageSetup> SebringStage = new(() => Load("sebring"));
    private static readonly Lazy<StageSetup> LongBeachStage = new(() => Load("long_beach"));

    public static StageSetup Sebring => SebringStage.Value;

    public static StageSetup LongBeach => LongBeachStage.Value;

    private static StageSetup Load(string id) =>
        HarnessLoader.LoadStage(Path.Combine(FrameViewLeaves.Repository(), "content", "stages"), id);
}

/// <summary>Une session de course : son premier état, sa cadence et son nombre de pas.</summary>
public sealed record SessionPlan(PhysicsSession Session, VehicleSpawn Spawn, int Hz, int Steps);

/// <summary>
/// Course de référence d'une session complète (circuit, pilote, adversaires) : l'état publié est échantillonné à 20 Hz, pas 0 compris,
/// dans un <see cref="ReferenceRecorder"/>. <c>perturb</c> s'applique aux spécifications avant la construction du solveur.
/// </summary>
public abstract class SessionCourse(string id, string description, string vehicle) : IReferenceCourse
{
    private const int SampleHz = 20;

    public string Id { get; } = id;

    protected string VehicleId { get; } = vehicle;

    /// <summary>Session posée, avant <c>Reset</c>.</summary>
    protected abstract SessionPlan Build(VehicleSpecs specs);

    /// <summary>Canaux propres à la course, appelés à chaque échantillon.</summary>
    protected virtual void Extras(ReferenceRecorder recorder, in PublishedStep step) { }

    /// <summary>Spécifications du véhicule avant perturbation (variante de pneus, par exemple).</summary>
    protected virtual VehicleSpecs LoadSpecs() => HarnessLoader.LoadSpecs(
        HarnessLoader.VehicleManifest(Path.Combine(FrameViewLeaves.Repository(), "content", "vehicles"), VehicleId));

    public virtual ReferenceTrace Run(Func<VehicleSpecs, VehicleSpecs>? perturb = null)
    {
        VehicleSpecs specs = LoadSpecs();
        if (perturb is not null) specs = perturb(specs);
        SessionPlan plan = Build(specs);
        ReferenceRecorder recorder = new(Id, description, plan.Hz, SampleHz);
        VehicleSpawn spawn = plan.Spawn;
        PublishedStep step = plan.Session.Reset(in spawn);
        Sample(recorder, in step);
        int every = plan.Hz / SampleHz;
        for (int i = 0; i < plan.Steps; i++)
        {
            step = plan.Session.Advance();
            if ((i + 1) % every == 0) Sample(recorder, in step);
        }
        return recorder.Build();
    }

    protected void Sample(ReferenceRecorder recorder, in PublishedStep step)
    {
        recorder.Sample(step.Vehicle.State, step.Telemetry.GetValueOrDefault(), step.Vehicle.Presentation.RoadWheelAngleRad ?? 0f);
        Extras(recorder, in step);
    }
}
