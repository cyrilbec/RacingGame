using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

/// <summary>Builds the Godot view of a vehicle package (visual, dashboard LEDs and screens); data and specs come from the host.</summary>
internal static class VehicleAssembler
{
    /// <summary>Reads the package model and configures a <see cref="VehicleView"/> not yet in the tree. Frees the view on failure.</summary>
    internal static VehicleView CreateView(string packagePath, VehicleInfo vehicle, IGameSession host)
    {
        PackedScene model = VehiclePackageLoader.LoadScene(packagePath, vehicle.Visual.Model);
                VehicleView car = new() { Name = "Vehicle" };
        try
        {
            VehicleDynamicsInfo dynamics = vehicle.Dynamics;
            car.ConfigureVisual(vehicle.Visual, packagePath.GetBaseDir(), host.CreateWiperRehearsal);
            car.ConfigureTireHost(new TireHostLink(host.SetTireGeometry, host.ForceTireShape));
            car.ConfigureSoftParts(host.SettleSoftParts);
            car.SetModel(model, vehicle.Visual.ImportedWheelRadiusMeters, vehicle.Visual.ImportedFrontWheelRadiusMeters);
            car.ConfigureDashboard(ClientHost.Presentation.ReadDashboardLights(GodotContentStore.Instance, packagePath["res://".Length..]));
            car.ConfigureDisplay(vehicle.Visual.DashboardDisplay, new DashboardScreenLimits(
                dynamics.EngineIdleRpm, dynamics.EngineRedlineRpm, dynamics.WaterAlarmC, dynamics.OilAlarmC,
                dynamics.FuelCapacityKg, dynamics.FuelDensityKgPerLiter, dynamics.PitLimitKph, [.. dynamics.EngineMapNames]),
                vehicle.Visual.LapTimerDisplay);
            return car;
        }
        catch
        {
            car.Free();
            throw;
        }
    }
}
