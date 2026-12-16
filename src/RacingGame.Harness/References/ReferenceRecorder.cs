using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References;

public sealed class ReferenceRecorder(string id, string description, int hz, int sampleHz = 20)
{
    private readonly string _id = id;
    private readonly string _description = description;
    private readonly int _hz = hz;
    private readonly int _sampleHz = sampleHz;

    public string Id => _id;

    public void Sample(in VehicleState state, in PhysicsTelemetry telemetry, float roadWheelAngleRad) => throw new NotImplementedException();

    public void Extra(string name, string unit, double abs, double rel, double value) => throw new NotImplementedException();

    public ReferenceTrace Build() => throw new NotImplementedException();
}
