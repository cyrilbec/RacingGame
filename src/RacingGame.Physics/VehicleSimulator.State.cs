using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

// Snapshot of the solver state (plan 29, prompt 03 fills it in).
public sealed partial class VehicleSimulator : ISimulationStateStore
{
    public int StateSizeBytes => throw new NotImplementedException();
    public void SaveState(Span<byte> destination) => throw new NotImplementedException();
    public void LoadState(ReadOnlySpan<byte> source) => throw new NotImplementedException();
}
