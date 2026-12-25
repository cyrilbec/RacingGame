using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

/// <summary>Water on the track seen by the tyres: wetness rule, aquaplaning lift and wheel passes. Without a
/// <see cref="TrackWaterState"/> every helper reproduces the binary rule of the track samples.</summary>
public sealed partial class VehicleSimulator
{
    private TrackWaterState? _water;
    private RoadAlignment? _road;
    private readonly RoadProjection[] _wheelRoad = new RoadProjection[4];
    private RoadProjection _sampledRoad;
    // Mémo des projections de cette voiture (voir RoadAlignment.Project) : sans effet sur le résultat.
    private int _roadHint;

    /// <summary>The only place the wetness w of a depth is computed (1 - exp(-h / H0)).</summary>
    private float WetnessOf(float depthMeters) => TrackWaterState.Wetness(depthMeters, _water!.Settings.WetnessReferenceMeters);

    /// <summary>Wetness the rubber sees: explicit wet asphalt counts as fully wet, else the depth decides.</summary>
    private float SampleWetness(in TrackSurfaceSample sample) => _water is null
        ? (sample.Surface == SurfaceType.TarmacWet || sample.WaterDepthMeters > 0f ? 1f : 0f)
        : (sample.Surface == SurfaceType.TarmacWet ? 1f : WetnessOf(sample.WaterDepthMeters));

    /// <summary>Wetness of a patch entry for the continuous rule of kerbs, grass and dirt.</summary>
    private float EntryWetness(in TireSurface entry) => _water is null ? (entry.WaterDepth > 0f ? 1f : 0f) : WetnessOf(entry.WaterDepth);

    private static bool IsPaved(int index) => index <= (int)SurfaceType.TarmacWet || index == (int)SurfaceType.Curb;

    /// <summary>Samples the water under the contact: one projection per wheel and step, shared with the rubber and the wheel pass.</summary>
    private float SampledWaterDepth(in RoadProjection road) => _water is { } water ? water.DepthMeters(road.Station, road.Offset) : 0f;

    /// <summary>Aquaplaning lift of a wheel from the water under its paved samples; 0 without a water state.</summary>
    private float WheelAquaplaningLift(int wheel, ReadOnlySpan<TireSurface> patch, float speedMps)
    {
        if (_water is null) return 0f;
        float depth = 0f, weight = 0f;
        for (int i = 0; i < patch.Length; i++)
        {
            if (patch[i].Weight <= 0f || !IsPaved(i)) continue;
            depth += patch[i].WaterDepth * patch[i].Weight;
            weight += patch[i].Weight;
        }
        if (weight <= 0f) return 0f;
        return Aquaplaning.Lift(depth / weight, _tireSpatial.PressureBar(wheel) * 100f, speedMps, _specs.EvacuationMeters, 1f - _tireSpatial.MeanWear(wheel));
    }

    /// <summary>Grip scale of the aquaplaning for one patch entry: the old speed ramp without a water state, else the lift.</summary>
    private float AquaplaningScale(in SurfacePhysicsProfile profile, in TireSurface entry, int index, float speed, float lift)
    {
        if (_water is not null) return IsPaved(index) ? 1f - Aquaplaning.GripLoss * lift : 1f;
        float waterDepth = MathF.Max(profile.WaterDepthMeters, entry.WaterDepth);
        return waterDepth > 0f && profile.AquaplaningSpeedMps > 0f && speed > profile.AquaplaningSpeedMps
            ? Math.Clamp(1f - (speed - profile.AquaplaningSpeedMps) * waterDepth * 1.8f, 0.2f, 1f) : 1f;
    }

    /// <summary>The wheel writes its pass into the water through its only entry point.</summary>
    private void PassThroughWater(int wheel, bool front, Vector3 pointVelocity, float dt)
    {
        if (_water is null) return;
        RoadProjection road = _wheelRoad[wheel];
        _water.ApplyWheelPass(road.Station, road.Offset, _specs.GetTireModel(front).WidthMeters,
            MathF.Sqrt(pointVelocity.X * pointVelocity.X + pointVelocity.Y * pointVelocity.Y), dt);
    }
}
