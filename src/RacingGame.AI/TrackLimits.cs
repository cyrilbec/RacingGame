using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.AI;

/// <summary>Which part of the road the optimal-lap driver may use, as a track-limits rule.</summary>
public enum TrackLimits
{
    /// <summary>Asphalt only; the whole car (outer face of the outer tyres) stays on it. A kerb is out of bounds.</summary>
    Strict,
    /// <summary>Asphalt and kerbs; the whole car stays on that surface. The default of the optimal-lap mode.</summary>
    Curbs,
    /// <summary>Asphalt and kerbs with no margin: the car centre may reach the edge, so the outer wheels can run past it.
    /// This is what the regular driver (<see cref="CorridorOptions"/> defaults) has always done.</summary>
    Free,
}

public static class TrackLimitsExtensions
{
    /// <summary>
    /// Half the width of the car over the outer faces of its tyres, in metres: half of the wider axle track, plus half
    /// the tyre width (<see cref="VehicleSpecs.TireWidthMeters"/>, or 0.64 wheel radii when the vehicle gives none).
    /// This is the lateral reach of the body from its centre line, whatever the centre of mass offset.
    /// </summary>
    public static float CarHalfWidthMeters(in VehicleSpecs specs)
    {
        float tire = specs.TireWidthMeters ?? specs.WheelRadiusMeters * .64f;
        return MathF.Max(specs.FrontTrackMeters, specs.RearTrackMeters) * .5f + tire * .5f;
    }

    /// <summary>
    /// Distance kept between the car centre line and the edge of the allowed surface: the car half width for
    /// <see cref="TrackLimits.Strict"/> and <see cref="TrackLimits.Curbs"/> (so the outer tyre face never goes past the
    /// edge when the car follows the line), zero for <see cref="TrackLimits.Free"/>.
    /// </summary>
    public static float EdgeMarginMeters(this TrackLimits limits, in VehicleSpecs specs) =>
        limits == TrackLimits.Free ? 0f : CarHalfWidthMeters(in specs);

    /// <summary>The corridor options of a rule: surfaces allowed and margin of the car centre from the edge.</summary>
    public static CorridorOptions ToCorridorOptions(this TrackLimits limits, in VehicleSpecs specs, CorridorOptions? baseline = null) =>
        (baseline ?? new CorridorOptions()) with
        {
            EdgeMarginMeters = limits.EdgeMarginMeters(in specs),
            DrivableMaterials = limits == TrackLimits.Strict
                ? [SurfaceMaterialId.Asphalt] : [SurfaceMaterialId.Asphalt, SurfaceMaterialId.Curb],
        };
}
