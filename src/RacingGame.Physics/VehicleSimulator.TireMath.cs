using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

/// <summary>Tire helpers: temperature grip, cooling and grip-ellipse limits.</summary>
public sealed partial class VehicleSimulator
{
    private float _longitudinalTreadRise, _longitudinalTreadRiseFront, _lateralTreadRise, _lateralTreadRiseFront;

    /// <summary>Height the tread rises at the edge of the contact patch, per axle (the radius differs when <c>frontWheelRadiusMeters</c> is set).</summary>
    private void ConfigureTreadRise(in VehicleSpecs specs)
    {
        _longitudinalTreadRise = TreadRise(specs.WheelRadiusMeters, specs.ContactPatchHalfLengthMeters);
        _lateralTreadRise = TreadRise(specs.WheelRadiusMeters, specs.ContactPatchHalfWidthMeters);
        _longitudinalTreadRiseFront = TreadRise(specs.FrontWheelRadiusMeters, specs.ContactPatchHalfLengthMeters);
        _lateralTreadRiseFront = TreadRise(specs.FrontWheelRadiusMeters, specs.ContactPatchHalfWidthMeters);
        ConfigureWheelSpeedBound(in specs);
    }

    internal static float TireTemperatureGrip(float temperatureC, TireModelSettings settings)
    {
        if (temperatureC < settings.OptimalMinC)
        {
            float warmth = Math.Clamp((temperatureC - 20f) / MathF.Max(1f, settings.OptimalMinC - 20f), 0f, 1f);
            // Exponent above 1: the gain eases in at the window edge (zero slope at u = 1); absent, the historical linear rise.
            if (settings.ColdGripCurveExponent > 1f)
                return 1f - (1f - settings.ColdGripFloor) * MathF.Pow(1f - warmth, settings.ColdGripCurveExponent);
            return float.Lerp(settings.ColdGripFloor, 1f, warmth);
        }
        if (temperatureC <= settings.OptimalMaxC) return 1f;
        return float.Lerp(1f, 1f - settings.HotGripLoss,
            Math.Clamp((temperatureC - settings.OptimalMaxC) / 55f, 0f, 1f));
    }

    private void CoolTireTemperature(int wheel, float dt)
    {
        if (_specs.GetTireModel(wheel < 2).Thermal.HasValue)
        {
            AccumulateTireLayers(wheel, dt, _velocity.Length(), _wheelAngularSpeed[wheel], 0f, 0f, 0f, 0f, 0f);
            return;
        }
        _tireSpatial.Step(wheel, dt, _tireAirC, _velocity.Length(), _wheelAngularSpeed[wheel], 0f, 0f, 0f, 0f, 1f,
            0f, _specs.GetTireModel(wheel < 2));
        _tireTempC[wheel] = _tireSpatial.MeanTemperature(wheel);
    }

    /// <summary>Profile the solver reads for an axle and a surface, after <see cref="ConfigureSurfaceProfiles"/> (read-only, for the limit bench).</summary>
    internal SurfacePhysicsProfile ReadSurfaceProfile(bool front, SurfaceType surface) =>
        _surfaceProfiles[(front ? 0 : SurfaceCount) + (int)surface];
}
