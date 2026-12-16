using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>Roue libre sur sol meuble, partagée par le contrôle du sol et le rapport <c>--offtrack-calibration</c>.</summary>
public static class SoilCoast
{
    private const float Dt = 1f / 400f;
    private static readonly FieldInfo WheelSpeed = typeof(VehicleSimulator).GetField("_wheelAngularSpeed", BindingFlags.Instance | BindingFlags.NonPublic)!;

    public readonly record struct Result(float Distance, float Time, float Sinkage, float Roll, float Soil, Vector3 Force, Vector3 Moment);

    /// <summary>Reference coasting run used by the off-track calibration report.</summary>
    public static (float DistanceMeters, float TimeSeconds, float MaxSinkageMeters) CalibrationCoast(VehicleSpecs specs, SurfaceType surface)
    {
        Result result = Coast(specs, surface, 150f / 3.6f, 0f);
        return (result.Distance, result.Time, result.Sinkage);
    }

    public static VehicleSimulator Create(VehicleSpecs specs, SurfaceType surface)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new FlatTrack(surface));
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .03f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 / Dt; i++) sim.Step(Dt);
        return sim;
    }

    public static Result Coast(VehicleSpecs specs, SurfaceType surface, float speed, float angle)
    {
        VehicleSimulator sim = Create(specs, SurfaceType.TarmacDry);
        sim.SetTrackQuery(new FlatTrack(surface));
        ChassisContactFields.LinearVelocity.SetValue(sim, new Vector3(speed * MathF.Cos(angle), speed * MathF.Sin(angle), 0f));
        Array.Fill((float[])WheelSpeed.GetValue(sim)!, speed * MathF.Cos(angle) / specs.WheelRadiusMeters);
        Vector3 start = sim.ReadSnapshot().PositionMeters;
        float distance = 0f, sink = 0f, roll = 0f, soil = 0f, time = 0f;
        PhysicsTelemetry telemetry = default;
        for (int i = 0; i < 30 / Dt; i++)
        {
            sim.Step(Dt);
            time += Dt;
            VehicleRenderSnapshot state = sim.ReadSnapshot();
            telemetry = sim.ReadTelemetry();
            distance = Vector2.Distance(new(start.X, start.Y), new(state.PositionMeters.X, state.PositionMeters.Y));
            sink = MathF.Max(sink, MathF.Max(MathF.Max(telemetry.FrontLeft.SinkageMeters, telemetry.FrontRight.SinkageMeters),
                MathF.Max(telemetry.RearLeft.SinkageMeters, telemetry.RearRight.SinkageMeters)));
            roll = MathF.Max(roll, MathF.Abs(Vector3.Transform(Vector3.UnitY, state.Orientation).Z));
            soil = MathF.Max(soil, telemetry.FrontLeft.SoilResistanceNewtons + telemetry.FrontRight.SoilResistanceNewtons +
                telemetry.RearLeft.SoilResistanceNewtons + telemetry.RearRight.SoilResistanceNewtons);
            if (state.LinearVelocityMps.Length() < .5f) break;
        }
        return new(distance, time, sink, roll, soil, telemetry.TotalForceNewtons, telemetry.TotalMomentNm);
    }

    /// <summary>Décélération moyenne (g) d'une roue libre de vitesse initiale <paramref name="initialSpeed"/> arrêtée en <paramref name="time"/>.</summary>
    public static float DecelerationG(float initialSpeed, float time) => initialSpeed / time / VehicleSpecs.Gravity;
}
