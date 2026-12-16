using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References.Courses;

/// <summary>
/// Course de référence du solveur seul, sur piste plate : la manœuvre est jouée pas à pas à <c>hz</c>, l'état est échantillonné à 20 Hz
/// (pas 0 compris) dans un <see cref="ReferenceRecorder"/>. <c>perturb</c> s'applique aux spécifications avant la construction du solveur.
/// </summary>
public abstract class SolverCourse(string id, string description, string vehicle, int hz, float seconds) : IReferenceCourse
{
    private const int SampleHz = 20;

    public string Id { get; } = id;

    protected string VehicleId { get; } = vehicle;

    /// <summary>Solveur posé et son premier cadre.</summary>
    protected abstract (VehicleSimulator Solver, VehicleFrame Frame) Build(VehicleSpecs specs);

    /// <summary>Commande du pas <paramref name="step"/> (instant <paramref name="seconds"/>), connaissant le dernier cadre.</summary>
    protected abstract DriverInputs Inputs(VehicleSpecs specs, int step, float seconds, in VehicleFrame last);

    /// <summary>Canaux propres à la course, appelés à chaque échantillon.</summary>
    protected virtual void Extras(ReferenceRecorder recorder, in VehicleFrame frame, in PhysicsTelemetry telemetry) { }

    public ReferenceTrace Run(Func<VehicleSpecs, VehicleSpecs>? perturb = null)
    {
        VehicleSpecs specs = CourseSupport.Specs(VehicleId, perturb);
        (VehicleSimulator solver, VehicleFrame frame) = Build(specs);
        ReferenceRecorder recorder = new(Id, description, hz, SampleHz);
        Sample(recorder, solver, in frame);
        int steps = (int)(seconds * hz), every = hz / SampleHz;
        float dt = 1f / hz;
        for (int i = 0; i < steps; i++)
        {
            DriverInputs inputs = Inputs(specs, i, (float)i / hz, in frame);
            frame = solver.Step(dt, in inputs);
            if ((i + 1) % every == 0) Sample(recorder, solver, in frame);
        }
        return recorder.Build();
    }

    private void Sample(ReferenceRecorder recorder, VehicleSimulator solver, in VehicleFrame frame)
    {
        ((IPhysicsTelemetrySource)solver).TryReadTelemetry(out PhysicsTelemetry telemetry);
        recorder.Sample(frame.State, telemetry, frame.Presentation.RoadWheelAngleRad ?? 0f);
        Extras(recorder, in frame, in telemetry);
    }

    /// <summary>Moyenne des quatre températures de pneu publiées (0 si absentes).</summary>
    protected static double MeanTireTemperature(in VehicleFrame frame) =>
        frame.Presentation.TireTemperatureC is Vector4 t ? (t.X + t.Y + t.Z + t.W) / 4.0 : 0.0;
}

internal static class CourseSupport
{
    public static VehicleSpecs Specs(string vehicleId, Func<VehicleSpecs, VehicleSpecs>? perturb)
    {
        string manifest = HarnessLoader.VehicleManifest(Path.Combine(FrameViewLeaves.Repository(), "content", "vehicles"), vehicleId);
        VehicleSpecs specs = HarnessLoader.LoadSpecs(manifest);
        return perturb is null ? specs : perturb(specs);
    }
}

/// <summary>Course dont la commande vient d'une manœuvre de <see cref="SolverFingerprintScenarios.Maneuvers"/> (boucle ouverte).</summary>
public abstract class ManeuverCourse(string id, string description, string vehicle, string maneuver, int hz = 400)
    : SolverCourse(id, description, vehicle, hz, Find(maneuver).Seconds)
{
    private readonly SolverFingerprintScenarios.Maneuver _maneuver = Find(maneuver);

    private static SolverFingerprintScenarios.Maneuver Find(string name) =>
        SolverFingerprintScenarios.Maneuvers.First(m => m.Name == name);

    protected override (VehicleSimulator Solver, VehicleFrame Frame) Build(VehicleSpecs specs) =>
        SolverFingerprintScenarios.Create(specs, _maneuver);

    protected override DriverInputs Inputs(VehicleSpecs specs, int step, float seconds, in VehicleFrame last) =>
        _maneuver.Inputs(seconds, specs.SteeringRatio);
}
