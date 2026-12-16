using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References.Courses;

/// <summary>Départ arrêté et passages montants, GT3 R : régime, rapport et charges aux roues sur 16 s.</summary>
public sealed class ADepartPassagesGt3r() : ManeuverCourse("a-depart-passages-gt3r",
    "Porsche 992 GT3 R, piste plate, départ arrêté et passages montants (16 s)", "2024_porsche_992_gt3_r", "depart-arrete-passages-montants");

/// <summary>Rétrogradage et freinage ABS, GT3 R, avec la température moyenne des pneus.</summary>
public sealed class AFreinageAbsGt3r() : ManeuverCourse("a-freinage-abs-gt3r",
    "Porsche 992 GT3 R, piste plate, rétrogradage et freinage ABS (15 s)", "2024_porsche_992_gt3_r", "retrogradage-freinage-abs")
{
    protected override void Extras(ReferenceRecorder recorder, in VehicleFrame frame, in PhysicsTelemetry telemetry) =>
        recorder.Extra("tire_temp_mean_c", "°C", 0.5, 0.01, MeanTireTemperature(in frame));
}

/// <summary>Virage à la limite, Mercedes-AMG GT3 : lacet et charges sur 22 s.</summary>
public sealed class AVirageLimiteMercedes() : ManeuverCourse("a-virage-limite-mercedes",
    "Mercedes-AMG GT3, piste plate, virage à la limite (22 s)", "mercedes_amg_gt3", "virage-a-la-limite");
