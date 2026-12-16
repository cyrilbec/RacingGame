using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References.Courses;

/// <summary>Consommation de carburant, Mercedes-AMG GT3 : niveau de carburant et températures de l'eau et de l'huile sur 40 s.</summary>
public sealed class ACarburantTemperaturesMercedes() : ManeuverCourse("a-carburant-temperatures-mercedes",
    "Mercedes-AMG GT3, piste plate, consommation de carburant et températures moteur (40 s)", "mercedes_amg_gt3", "consommation-de-carburant")
{
    protected override void Extras(ReferenceRecorder recorder, in VehicleFrame frame, in PhysicsTelemetry telemetry)
    {
        recorder.Extra("fuel_kg", "kg", 0.005, 0.001, telemetry.FuelLevelKg);
        recorder.Extra("water_temp_c", "°C", 0.2, 0.005, telemetry.WaterTempC);
        recorder.Extra("oil_temp_c", "°C", 0.2, 0.005, telemetry.OilTempC);
    }
}
