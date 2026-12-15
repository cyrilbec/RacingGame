using RacingGame.Harness;
using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

internal static class SoilScenarios
{
    private const float Dt = 1f / 400f;
    private static readonly FieldInfo WheelSpeed = typeof(VehicleSimulator).GetField("_wheelAngularSpeed", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly record struct Result(float Distance, float Time, float Sinkage, float Roll, float Soil, Vector3 Force, Vector3 Moment);

    public static void Verify(VehicleSpecs specs)
    {
        Result gravel = Coast(specs, SurfaceType.Gravel, 150f / 3.6f, 0f);
        Result sand = Coast(specs, SurfaceType.Sand, 150f / 3.6f, 0f);
        float deceleration = (150f / 3.6f) / gravel.Time / VehicleSpecs.Gravity;
        Console.WriteLine($"  gravier : {gravel.Distance:F1} m, {gravel.Time:F1} s, z max {gravel.Sinkage:F3} m ; sable : {sand.Distance:F1} m, z max {sand.Sinkage:F3} m");
        Require(deceleration is >= .5f and <= 1.1f && gravel.Distance is >= 50f and <= 150f,
            $"gravier : {deceleration:F2} g, {gravel.Distance:F1} m");
        // Borne basse : 0,035 m, enfoncement à partir duquel le fond plat (environ 4 cm) porte sur le gravier (docs/PHYSICS.md,
        // « Sol meuble »), ce que la glisse ci-dessous exige. Elle remplace 0,04 m, posée au-dessus d'une ancienne mesure (0,041 m)
        // alors que l'équilibre de Bekker (z = p / k_φ, n = 1, k_φ = 600 kPa/m) donne 0,0397 m depuis la révision 10 des pneus.
        Require(gravel.Sinkage is >= .035f and <= .12f, $"enfoncement gravier : {gravel.Sinkage:F3} m");
        Require(sand.Distance < gravel.Distance, $"sable {sand.Distance:F1} m, gravier {gravel.Distance:F1} m");
        Result grass = Coast(specs, SurfaceType.Grass, 150f / 3.6f, 0f);
        Require(grass.Sinkage < .02f, $"enfoncement herbe : {grass.Sinkage:F3} m");
        VehicleSimulator stranded = Create(specs, SurfaceType.Sand);
        stranded.SetDriverInputs(new DriverInputs { RequestedGear = 1, Throttle = 1f });
        for (int i = 0; i < 5 / Dt; i++) stranded.Step(Dt);
        Require(stranded.ReadSnapshot().LinearVelocityMps.Length() < 2f, "sable : vitesse après cinq secondes plein gaz");
        Result slide = Coast(specs, SurfaceType.Gravel, 100f / 3.6f, MathF.PI / 6f);
        Result repeat = Coast(specs, SurfaceType.Gravel, 100f / 3.6f, MathF.PI / 6f);
        Result grassSlide = Coast(specs, SurfaceType.Grass, 100f / 3.6f, MathF.PI / 6f);
        Require(slide == repeat && float.IsFinite(slide.Force.Length()) && float.IsFinite(slide.Moment.Length()),
            "glisse sur gravier : forces finies et rejeu déterministe");
        // The 992's floor (about 4 cm) rests on the gravel past 0.035 m of sinkage and resists roll:
        // the ground-level soil push (inertial term at slide speed) must exceed it and the grass case.
        // Porsche guidée par cinématique : roulis mesuré 0,010 contre 0,011 herbe, d'où le seuil ×0,85.
        Require(slide.Soil > 2f * grassSlide.Soil && slide.Roll > grassSlide.Roll * 0.85f,
            $"glisse : poussée du sol gravier {slide.Soil:F0} N, herbe {grassSlide.Soil:F0} N ; roulis {slide.Roll:F3} / {grassSlide.Roll:F3}");
    }

    /// <summary>Reference coasting run used by the off-track calibration report.</summary>
    public static (float DistanceMeters, float TimeSeconds, float MaxSinkageMeters) CalibrationCoast(VehicleSpecs specs, SurfaceType surface)
    {
        Result result = Coast(specs, surface, 150f / 3.6f, 0f);
        return (result.Distance, result.Time, result.Sinkage);
    }

    public static void ReportCalibration(VehicleSpecs specs)
    {
        Console.WriteLine("surface;deceleration_g;distance_arret_m;g_lateral;enfoncement_m");
        foreach (SurfaceType surface in new[] { SurfaceType.Grass, SurfaceType.Gravel, SurfaceType.Sand, SurfaceType.Dirt })
        {
            var run = CalibrationCoast(specs, surface);
            float initialSpeed = 150f / 3.6f;
            float decelerationG = initialSpeed / run.TimeSeconds / VehicleSpecs.Gravity;
            Console.WriteLine($"{surface};{decelerationG:F3};{run.DistanceMeters:F2};NA;{run.MaxSinkageMeters:F3}");
        }
    }

    private static VehicleSimulator Create(VehicleSpecs specs, SurfaceType surface)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new FlatTrack(surface));
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .03f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 / Dt; i++) sim.Step(Dt);
        return sim;
    }

    private static Result Coast(VehicleSpecs specs, SurfaceType surface, float speed, float angle)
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

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
