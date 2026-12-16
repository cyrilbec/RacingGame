using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References.Courses;

/// <summary>Haute vitesse avec appui actif, Mercedes-AMG GT3.</summary>
public sealed class AAeroHauteVitesseMercedes() : ManeuverCourse("a-aero-haute-vitesse-mercedes",
    "Mercedes-AMG GT3, piste plate, haute vitesse et aéro active (28 s)", "mercedes_amg_gt3", "haute-vitesse-aero");

/// <summary>Accélération en virage avec antipatinage, GT3 Cup : glissement longitudinal des roues arrière.</summary>
public sealed class ATractionVirageCup() : ManeuverCourse("a-traction-virage-cup",
    "Porsche 992 GT3 Cup, piste plate, accélération en virage avec antipatinage (12 s)", "porsche_992_gt3_cup", "acceleration-en-virage-antipatinage")
{
    protected override void Extras(ReferenceRecorder recorder, in VehicleFrame frame, in PhysicsTelemetry telemetry)
    {
        recorder.Extra("slip_ratio_rl", "-", 0.01, 0.02, telemetry.RearLeft.LongitudinalSlipRatio);
        recorder.Extra("slip_ratio_rr", "-", 0.01, 0.02, telemetry.RearRight.LongitudinalSlipRatio);
    }
}

/// <summary>Limiteur de vitesse de stand, IndyCar.</summary>
public sealed class ALimiteurStandIndycar() : ManeuverCourse("a-limiteur-stand-indycar",
    "IndyCar 2026 route, piste plate, limiteur de stand (12 s)", "indycar_2026_road", "limiteur-de-stand");
