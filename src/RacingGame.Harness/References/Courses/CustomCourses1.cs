using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness.References.Courses;

/// <summary>
/// Cercle de 35 m à vitesse croissante (50 km/h, +0,6 km/h par seconde), GT3 R : suiveur de cercle à cap proportionnel déterministe
/// (même régulation que le scénario de retournement), boucle fermée.
/// </summary>
public sealed class ACercle35mGt3r() : SolverCourse("a-cercle-35m-gt3r",
    "Porsche 992 GT3 R, piste plate, cercle de 35 m à vitesse croissante (40 s)", "2024_porsche_992_gt3_r", 400, 40f)
{
    private const float Radius = 35f, LaunchKph = 50f, RampKphPerSecond = .6f;
    private static readonly Vector2 Center = new(0f, Radius);
    private static readonly SolverFingerprintScenarios.Maneuver Circle =
        new("cercle-35m", 40f, (_, _) => default, LaunchKph: LaunchKph);

    protected override (VehicleSimulator Solver, VehicleFrame Frame) Build(VehicleSpecs specs) => SolverFingerprintScenarios.Create(specs, Circle);

    protected override DriverInputs Inputs(VehicleSpecs specs, int step, float seconds, in VehicleFrame last)
    {
        VehicleState state = last.State;
        float target = (LaunchKph + RampKphPerSecond * seconds) / 3.6f;
        Vector2 xy = new(state.PositionMeters.X, state.PositionMeters.Y);
        Vector2 radial = xy - Center;
        Vector3 fwd3 = Vector3.Transform(Vector3.UnitX, state.Orientation);
        Vector2 forward = Vector2.Normalize(new Vector2(fwd3.X, fwd3.Y));
        float v = state.LinearVelocityMps.Length();
        float angle = MathF.Atan2(radial.Y, radial.X) + MathF.Max(8f, v * .5f) / Radius;
        Vector2 aim = Center + Radius * new Vector2(MathF.Cos(angle), MathF.Sin(angle)) - xy;
        float alpha = MathF.Atan2(forward.X * aim.Y - forward.Y * aim.X, Vector2.Dot(forward, aim));
        float wheel = MathF.Atan(2f * specs.WheelbaseMeters * MathF.Sin(alpha) / aim.Length());
        float error = target - Vector2.Dot(new Vector2(state.LinearVelocityMps.X, state.LinearVelocityMps.Y), forward);
        return new DriverInputs
        {
            RequestedGear = v < 22f ? 3 : v < 30f ? 4 : 5, SteeringWheelAngleRad = wheel * specs.SteeringRatio,
            Throttle = Math.Clamp(.3f + error * .4f, 0f, 1f), Brake = Math.Clamp(-error * .3f, 0f, 1f)
        };
    }

    protected override void Extras(ReferenceRecorder recorder, in VehicleFrame frame, in PhysicsTelemetry telemetry)
    {
        Vector3 p = frame.State.PositionMeters;
        recorder.Extra("radius_error_m", "m", 0.05, 0, Vector2.Distance(new Vector2(p.X, p.Y), Center) - Radius);
        recorder.Extra("tire_temp_mean_c", "°C", 0.5, 0.01, MeanTireTemperature(in frame));
    }
}

/// <summary>
/// Départ puis freinage sous pluie (1,5 mm d'eau sur asphalte mouillé), GT3 R : températures de pneu et profondeur d'eau sous la roue
/// avant gauche. L'essuie-glace n'appartient pas au solveur : la course suit la charge et le glissement mouillés.
/// </summary>
public sealed class APluieEssuieGlaceGt3r() : SolverCourse("a-pluie-essuie-glace-gt3r",
    "Porsche 992 GT3 R, piste plate sous 1,5 mm d'eau, départ puis freinage (40 s)", "2024_porsche_992_gt3_r", 400, 40f)
{
    protected override (VehicleSimulator Solver, VehicleFrame Frame) Build(VehicleSpecs specs)
    {
        VehicleSimulator solver = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacWet, waterDepthMeters: .0015f)));
        float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
            specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
        VehicleFrame frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity));
        return (solver, frame);
    }

    protected override DriverInputs Inputs(VehicleSpecs specs, int step, float seconds, in VehicleFrame last) => seconds switch
    {
        < 14f => new DriverInputs { RequestedGear = Math.Min(5, 1 + (int)(seconds / 3f)), Throttle = .8f },
        < 20f => new DriverInputs { RequestedGear = 3, Brake = .5f },
        < 30f => new DriverInputs
        {
            RequestedGear = 3, Throttle = .5f, SteeringWheelAngleRad = .04f * specs.SteeringRatio * MathF.Sin(MathF.Tau * .25f * (seconds - 20f))
        },
        _ => new DriverInputs { RequestedGear = 2, Brake = .4f }
    };

    protected override void Extras(ReferenceRecorder recorder, in VehicleFrame frame, in PhysicsTelemetry telemetry)
    {
        recorder.Extra("tire_temp_mean_c", "°C", 0.5, 0.01, MeanTireTemperature(in frame));
        recorder.Extra("aquaplaning_fl", "-", 0.01, 0.02, telemetry.FrontLeft.AquaplaningLift01);
        recorder.Extra("slip_ratio_fl", "-", 0.01, 0.02, telemetry.FrontLeft.LongitudinalSlipRatio);
    }
}
