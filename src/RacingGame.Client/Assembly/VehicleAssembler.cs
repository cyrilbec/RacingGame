using Godot;
using RacingGame.Client.Assembly;
using RacingGame.Client.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client;

/// <summary>Builds the Godot view of a vehicle package (visual, dashboard LEDs and screens); data and specs come from the host.</summary>
internal static class VehicleAssembler
{
    /// <summary>Reads the package model and configures a <see cref="VehicleView"/> not yet in the tree. Frees the view on failure.</summary>
    internal static VehicleView CreateView(string packagePath, VehicleInfo vehicle, GameHost host)
    {
        PackedScene model = VehiclePackageLoader.LoadScene(packagePath, vehicle.Visual.Model);
        var definition = HostSettings.ReadVehiclePackage(GodotContentStore.Instance, packagePath["res://".Length..]);
        VehicleView car = new() { Name = "Vehicle" };
        try
        {
            VehicleDynamicsInfo dynamics = vehicle.Dynamics;
            car.ConfigureVisual(vehicle.Visual, packagePath.GetBaseDir(), definition.Visual.Wipers);
            car.ConfigureTireHost(new TireHostLink(host.SetTireGeometry, host.ForceTireShape));
            car.SetModel(model, vehicle.Visual.ImportedWheelRadiusMeters);
            car.ConfigureDashboard(HostSettings.ReadDashboardLights(GodotContentStore.Instance, packagePath["res://".Length..]));
            car.ConfigureDisplay(definition.DashboardDisplay, new DashboardScreenLimits(
                dynamics.EngineIdleRpm, dynamics.EngineRedlineRpm, dynamics.WaterAlarmC, dynamics.OilAlarmC,
                dynamics.FuelCapacityKg, dynamics.FuelDensityKgPerLiter, dynamics.PitLimitKph, [.. dynamics.EngineMapNames]),
                definition.LapTimerDisplay);
            return car;
        }
        catch
        {
            car.Free();
            throw;
        }
    }
}
