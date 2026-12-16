using RacingGame.Physics;
using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public sealed class FlatTrack(SurfaceType surface, float leftGrip = 1f, float rightGrip = 1f, float waterDepthMeters = 0f) : ITrackQuery
{
    public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
    {
        sample = new TrackSurfaceSample
        {
            HeightMeters = 0f, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Dirt,
            GripScale = point.Y >= 0f ? leftGrip : rightGrip, Surface = surface, WaterDepthMeters = waterDepthMeters
        };
        return true;
    }
}
