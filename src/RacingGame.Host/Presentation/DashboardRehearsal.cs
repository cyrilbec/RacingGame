using RacingGame.Session;
using System.Numerics;

namespace RacingGame.Host;

/// <summary>
/// Écran de bord joué hors boucle pour les outils de vérification du client : un <see cref="DashboardPublisher"/> alimenté par des signaux
/// et des valeurs de pneus donnés, publié en <see cref="DashboardScreenView"/>. Le jeu normal lit la vue publiée par l'hôte.
/// </summary>
public sealed class DashboardRehearsal : IDashboardRehearsal
{
    private readonly DashboardPublisher _publisher = new();
    private FrameView _view;

    public DashboardRehearsal(DashboardDisplayInfo? display, float idleRpm, float redlineRpm, float waterAlarmC, float oilAlarmC, float fuelDensityKgPerLiter,
        float pitLimitKph, IReadOnlyList<string> engineMapNames)
    {
        _publisher.FuelDensityKgPerLiter = fuelDensityKgPerLiter;
        _publisher.Configure(display, new DashboardLimits(idleRpm, redlineRpm, waterAlarmC, oilAlarmC, pitLimitKph, engineMapNames));
    }

    /// <summary>Une image : <paramref name="page"/> est l'indice de la page affichée ; les pneus absents restent sans valeur.</summary>
    public DashboardScreenView Present(in DashboardView signals, in StageView stage, int page, double deltaSeconds, Vector4? temperatureC, Vector4? pressureBar,
        Vector4? brakeTemperatureC, Vector4? optimalTemperatureC)
    {
        _view = default;
        _view.Dashboard = signals;
        _view.Stage = stage;
        byte presence = 0;
        if (temperatureC is { } t) { _view.Tyres.TemperatureC = t; presence |= 1; }
        if (pressureBar is { } p) { _view.Tyres.PressureBar = p; presence |= 1 << 1; }
        if (brakeTemperatureC is { } b) { _view.Tyres.BrakeDiscTemperatureC = b; presence |= 1 << 3; }
        if (optimalTemperatureC is { } o) { _view.Tyres.OptimalTemperatureC = o; presence |= 1 << 4; }
        _view.Tyres.Presence = presence;
        _publisher.SetPage(page);
        PublishedStep none = default;
        FrameContext context = new(in none, in none, 1f, deltaSeconds, default, false, 1f, in _view);
        _publisher.Publish(in context, ref _view);
        return _view.DashScreen;
    }
}
