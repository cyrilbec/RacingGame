using RacingGame.Physics.Contracts;
using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Brakes;

/// <summary>Brake torque of a wheel and temperature of the four discs. The wheel rotation and the ABS stay with their owners.</summary>
internal sealed class BrakeModel
{
    /// <summary>Fallback disc heating: watts divided by this give kelvin per second (no thermal block).</summary>
    internal const float FallbackHeatDivisorW = 7000f;
    /// <summary>Fallback disc cooling per second and kelvin above ambient.</summary>
    internal const float FallbackCoolingPerSecond = 0.003f;
    /// <summary>Fallback disc ambient and initial temperature (°C).</summary>
    internal const float AmbientC = 20f;
    /// <summary>Fallback disc upper bound (°C).</summary>
    internal const float MaxC = 950f;

    /// <summary>Disc temperature per wheel (°C), front left first.</summary>
    internal readonly float[] DiscTempC = [AmbientC, AmbientC, AmbientC, AmbientC];

    internal void Reset() => Array.Fill(DiscTempC, AmbientC);

    internal void Save(ref StateWriter w) => w.WriteArray(DiscTempC);

    internal void Load(ref StateReader r) => r.ReadArray(DiscTempC);

    /// <summary>Full-pedal torque of a wheel; <paramref name="frontShare"/> is the cockpit front share, null without brake bias.</summary>
    internal float MaxTorque(int wheel, in VehicleSpecs specs, float? frontShare)
    {
        bool front = wheel < 2;
        float maxBrakeTorque = front ? specs.EffectiveFrontBrakeTorqueNm : specs.EffectiveRearBrakeTorqueNm;
        if (frontShare is { } share)
        {
            // The total torque stays the same; the bias moves the share between the axles.
            float total = specs.EffectiveFrontBrakeTorqueNm + specs.EffectiveRearBrakeTorqueNm;
            maxBrakeTorque = total * (front ? share : 1f - share);
        }
        if (specs.BrakeThermal is { } thermal)
        {
            BrakeDiscThermalSpecs disc = front ? thermal.Front : thermal.Rear;
            maxBrakeTorque *= BrakeThermal.FrictionFactor(disc.FrictionCurve, disc.NominalFriction, DiscTempC[wheel]);
        }
        return maxBrakeTorque;
    }

    /// <summary>Torque applied to a wheel: pedal through the ABS pressure, plus the handbrake on the rear axle.</summary>
    internal float WheelTorque(int wheel, in VehicleSpecs specs, float? frontShare, float pedal, float handbrake, float absPressure) =>
        pedal * MaxTorque(wheel, in specs, frontShare) * absPressure +
        (wheel >= 2 ? handbrake * specs.EffectiveHandbrakeTorqueNm : 0f);

    /// <summary>Advances the disc temperature of a wheel from the heat dissipated by braking.</summary>
    internal void StepDisc(int wheel, in VehicleSpecs specs, float brakeHeatWatts, float ambientC, float speedMps, float dt)
    {
        if (specs.BrakeThermal is { } thermal)
        {
            BrakeDiscThermalSpecs disc = wheel < 2 ? thermal.Front : thermal.Rear;
            DiscTempC[wheel] = (float)BrakeThermal.StepTemperature(DiscTempC[wheel], ambientC, brakeHeatWatts, speedMps, dt,
                disc.DiscMassKg, disc.SpecificHeatJPerKgK, disc.CoolingAreaM2, disc.ConvectionBaseWPerM2K, disc.ConvectionSpeedCoefficient,
                disc.Emissivity, disc.HeatToDiscFraction, disc.MaxTemperatureC);
        }
        else
            DiscTempC[wheel] = Math.Clamp(DiscTempC[wheel] +
                (brakeHeatWatts / FallbackHeatDivisorW - (DiscTempC[wheel] - AmbientC) * FallbackCoolingPerSecond) * dt, AmbientC, MaxC);
    }
}
