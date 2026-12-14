using RacingGame.Physics.Components.Tires;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private readonly TireContaminationModel _tireContamination = new();

    internal float TakeShedContamination(int wheel, out SurfaceType origin) =>
        _tireContamination.TakeShed(wheel, out origin);
}
