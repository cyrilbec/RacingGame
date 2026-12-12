using RacingGame.Host.Presentation;
using RacingGame.Physics.Configuration;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>
/// Répétition de l'écran de bord et de ses voyants (<see cref="IGameSession.RehearseDashboard"/>) : un <see cref="DashboardPublisher"/> et un
/// moteur de voyants à part, alimentés par les signaux de la commande. Le jeu normal lit la vue publiée par l'hôte.
/// </summary>
internal sealed class DashboardRehearsal
{
    private readonly DashboardPublisher _publisher = new();
    private readonly DashboardLightsEngine? _lights;
    private FrameView _view;

    internal DashboardRehearsal(VehiclePackageDefinition definition, DashboardLimits limits, float fuelDensityKgPerLiter, DashboardLightsConfiguration? lights)
    {
        _publisher.FuelDensityKgPerLiter = fuelDensityKgPerLiter;
        (DashExpandedScreen? main, DashExpandedScreen? lapTimer) = DashboardScreenLayout.Expand(definition);
        _publisher.Configure(main, lapTimer, limits);
        _lights = lights is null ? null : new DashboardLightsEngine(lights);
    }

    /// <summary>Une image : page, signaux, chrono et pneus de la commande ; les pneus absents restent sans valeur.</summary>
    internal DashboardScreenView Present(in DashboardRehearsalCommand command)
    {
        _view = default;
        _view.Dashboard = command.Signals;
        _view.Stage = command.Stage;
        _view.Tyres.TemperatureC = command.TyreTemperatureC;
        _view.Tyres.PressureBar = command.TyrePressureBar;
        _view.Tyres.BrakeDiscTemperatureC = command.DiscTemperatureC;
        _view.Tyres.OptimalTemperatureC = command.OptimalTemperatureC;
        // Bits de la commande (température, pression, disques, optimale) vers ceux de la présence publiée.
        byte given = command.TyrePresence;
        _view.Tyres.Presence = (byte)((given & 0b11) | ((given & 0b1100) << 1));
        _publisher.SetPage(command.Page);
        _publisher.SetClock(command.TimeSeconds);
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, 0d, default, false, 1f, in _view);
        _publisher.Publish(in context, ref _view);
        if (_lights is not null) DashboardPublisher.WriteLights(_lights, in command.Signals, command.TimeSeconds, ref _view.DashScreen);
        return _view.DashScreen;
    }
}
