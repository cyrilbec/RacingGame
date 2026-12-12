using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

/// <summary>Tire helpers: temperature grip, cooling, implicit static slip and grip-ellipse limits.</summary>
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
    }

    private static float TireTemperatureGrip(float temperatureC, TireModelSettings settings)
    {
        if (temperatureC < settings.OptimalMinC)
            return float.Lerp(settings.ColdGripFloor, 1f, Math.Clamp((temperatureC - 20f) /
                MathF.Max(1f, settings.OptimalMinC - 20f), 0f, 1f));
        if (temperatureC <= settings.OptimalMaxC) return 1f;
        return float.Lerp(1f, 1f - settings.HotGripLoss,
            Math.Clamp((temperatureC - settings.OptimalMaxC) / 55f, 0f, 1f));
    }

    private void CoolTireTemperature(int wheel, float dt)
    {
        if (_modelState is not null && _specs.GetTireModel(wheel < 2).Thermal.HasValue)
        {
            AccumulateTireLayers(wheel, dt, 0f, 0f, 0f, 0f, 0f, 0f, 0f);
            return;
        }
        _tireSpatial.Step(wheel, dt, _tireAirC, 0f, 0f, 0f, 0f, 0f, 0f, 1f,
            0f, _specs.GetTireModel(wheel < 2));
        _tireTempC[wheel] = _tireSpatial.MeanTemperature(wheel);
    }

    private float ImplicitStaticSlip(float treadSpeed, float roadSpeed, float radius, float load,
        float previousDeflection, float decay, float driveTorque, float brakeTorque, float dt)
    {
        float treadPerTorque = radius * dt / _wheelInertiaKgM2;
        float treadPerForce = treadPerTorque * radius;
        float forceAtZeroSlip = -load * _staticStiffness * previousDeflection * decay;
        float forcePerSlipSpeed = load * (_staticVelocityDamping + _staticStiffness * dt * decay);
        // Solve the longitudinal bristle spring and wheel inertia together before
        // limiting the resulting effort by the patch grip ellipse.
        float residualTread = treadSpeed + treadPerTorque * driveTorque +
            treadPerForce * (forcePerSlipSpeed * roadSpeed - forceAtZeroSlip);
        float brakedTread = MathF.CopySign(MathF.Max(0f, MathF.Abs(residualTread) - treadPerTorque * brakeTorque), residualTread);
        return brakedTread / (1f + treadPerForce * forcePerSlipSpeed) - roadSpeed;
    }

    /// <summary>Profile the solver reads for an axle and a surface, after <see cref="ConfigureSurfaceProfiles"/> (read-only, for the limit bench).</summary>
    internal SurfacePhysicsProfile ReadSurfaceProfile(bool front, SurfaceType surface) =>
        _surfaceProfiles[(front ? 0 : SurfaceCount) + (int)surface];

    internal static float SmoothUnit(float value)
    {
        float unit = Math.Clamp(value, 0f, 1f);
        return unit * unit * (3f - 2f * unit);
    }

    private static float GripUsage(float x, float y, float limitX, float limitY, float minLimit)
    {
        float ratioX = x / MathF.Max(limitX, minLimit);
        float ratioY = y / MathF.Max(limitY, minLimit);
        return MathF.Sqrt(ratioX * ratioX + ratioY * ratioY);
    }

    private static void ClampGrip(ref float x, ref float y, float limitX, float limitY, float minLimit = 1f)
    {
        float usage = GripUsage(x, y, limitX, limitY, minLimit);
        if (usage <= 1f) return;
        x /= usage;
        y /= usage;
    }
}
