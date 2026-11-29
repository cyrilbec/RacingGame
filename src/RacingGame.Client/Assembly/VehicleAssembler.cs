using Godot;
using RacingGame.Client.Vehicle;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;

namespace RacingGame.Client;

/// <summary>Builds the Godot view of a vehicle package (visual, dashboard LEDs and screens); data and specs come from the host.</summary>
internal static class VehicleAssembler
{
    /// <summary>Reads the package model and configures a <see cref="VehicleView"/> not yet in the tree. Frees the view on failure.</summary>
    internal static VehicleView CreateView(string packagePath, VehicleSpecs specs, float fuelDensityKgPerLiter)
    {
        var (definition, model) = VehiclePackageLoader.Load(packagePath);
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
                specs.FuelCapacityKg, fuelDensityKgPerLiter, specs.PitLimiter?.SpeedLimitKph ?? PitLimiterSpecs.DefaultSpeedLimitKph,
                [.. specs.Cockpit?.EngineMaps?.Select(map => map.Name) ?? []]), definition.LapTimerDisplay);
            return car;
        }
        catch
        {
            car.Free();
            throw;
        }
    }
}
