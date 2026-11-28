using Godot;
using RacingGame.Audio;
using RacingGame.Client.Vehicle;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;

namespace RacingGame.Client;

/// <summary>Everything the scene needs from a vehicle package; the view is not yet in the tree.</summary>
internal sealed record LoadedVehicle(VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleView Car, AudioProfile Audio,
    float FuelDensityKgPerLiter, string VehicleId);

/// <summary>Reads a vehicle package and configures its view (visual, dashboard LEDs and screens). Frees the view on failure.</summary>
internal static class VehicleAssembler
{
    internal static LoadedVehicle Load(string packagePath, float? fuelLoadKg, float? driverMassKg, string? tireCompound = null)
    {
        var (definition, model) = VehiclePackageLoader.Load(packagePath);
        AudioProfile audio = AudioProfile.FromVehicle(definition.Audio) with
        {
            IdleRpm = definition.Physics.Engine.IdleRpm,
            RedlineRpm = definition.Physics.Engine.RedlineRpm
        };
        VehicleSpecs specs = definition.Physics.ToVehicleSpecs(fuelLoadKg, driverMassKg,
            RacingGame.Session.Replay.ReplayConditionsCodec.ResolveCompound(definition.Physics, tireCompound));
        float fuelDensity = definition.Physics.Fuel?.DensityKgPerLiter ?? 0.745f;
        VehicleView car = new() { Name = "Vehicle" };
        try
        {
            car.ConfigureVisual(definition.Visual, packagePath.GetBaseDir());
            car.SetModel(model, definition.Visual.ImportedWheelRadiusMeters);
            car.ConfigureDashboard(definition.DashboardLights);
            car.ConfigureDisplay(definition.DashboardDisplay, new DashboardScreenLimits(
                specs.EngineIdleRpm, specs.EngineRedlineRpm,
                specs.EngineThermal?.WaterAlarmC ?? EngineThermalSpecs.DefaultWaterAlarmC,
                specs.EngineThermal?.OilAlarmC ?? EngineThermalSpecs.DefaultOilAlarmC,
                specs.FuelCapacityKg, fuelDensity, specs.PitLimiter?.SpeedLimitKph ?? PitLimiterSpecs.DefaultSpeedLimitKph,
                [.. specs.Cockpit?.EngineMaps?.Select(map => map.Name) ?? []]), definition.LapTimerDisplay);
            return new LoadedVehicle(definition.Physics, specs, car, audio, fuelDensity, definition.Id);
        }
        catch
        {
            car.Free();
            throw;
        }
    }
}
