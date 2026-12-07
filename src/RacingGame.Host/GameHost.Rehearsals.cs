using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

// Répétitions (outils de vérification) : tant qu'une répétition est active, Tick publie son résultat à la place de la valeur du jeu.
public sealed partial class GameHost
{
    private const int MaxRehearsalSteps = 1_000_000;

    private DashboardRehearsal? _dashboardRehearsal;
    private DashboardScreenView _rehearsedScreen;
    private bool _wiperRehearsalActive;
    private WiperRehearsal? _wiperRehearsal;
    private WiperRehearsalView _rehearsedWipers;

    public DashboardScreenView RehearseDashboard(in DashboardRehearsalCommand command)
    {
        if (command.Active == 0)
        {
            _dashboardRehearsal = null;
            return default;
        }
        if (!double.IsFinite(command.TimeSeconds)) throw new ArgumentException("répétition du tableau de bord : temps non fini.");
        _dashboardRehearsal ??= new DashboardRehearsal(VehicleConfigurationInfo.Display(_definition.DashboardDisplay), _dashboardLimits,
            _fuelDensityKgPerLiter, DashboardLightsConversion.From(_definition.DashboardLights));
        _rehearsedScreen = _dashboardRehearsal.Present(in command);
        return _rehearsedScreen;
    }

    public WiperRehearsalView RehearseWipers(in WiperRehearsalCommand command)
    {
        if (command.Active == 0)
        {
            _wiperRehearsalActive = false;
            _wiperRehearsal = null;
            return default;
        }
        if ((uint)command.Mode > 3u) throw new ArgumentException($"répétition des essuie-glaces : commande {command.Mode} hors de 0 à 3.");
        if ((uint)command.Steps > MaxRehearsalSteps) throw new ArgumentException($"répétition des essuie-glaces : {command.Steps} pas hors bornes.");
        float dt = command.StepSeconds;
        if (command.Steps > 0 && !(dt > 0f && float.IsFinite(dt))) throw new ArgumentException("répétition des essuie-glaces : pas de temps non positif.");
        // Sans balais déclarés ou sans géométrie du moteur, seule l'eau avance : la vue reste au repos.
        if (!_wiperRehearsalActive || command.Restart != 0 || _wiperRehearsal is null)
            _wiperRehearsal = _options.WiperGeometryProvider?.Invoke() is { } geometry ? CreateWiperRehearsal(geometry) : null;
        _wiperRehearsalActive = true;

        Vector3 air = command.Air, force = command.SpecificForce;
        WipersView view = _wiperRehearsal?.View() ?? default;
        for (int step = 0; step < command.Steps; step++)
        {
            if (_wiperRehearsal is { } wipers)
            {
                if (command.Passive != 0) view = wipers.StepPassive(dt, air, force);
                else
                {
                    wipers.Step(dt, command.Mode, command.SweepFirst != 0 && step == 0, air, force);
                    view = wipers.View();
                }
            }
            _windscreen?.Advance(dt, command.RainRateMmPerH, 0f, in view, air, force);
        }
        if (command.Steps > 0) _windscreen?.Publish();
        _rehearsedWipers = new WiperRehearsalView { View = view, Parked = (byte)(_wiperRehearsal?.IsParked ?? true ? 1 : 0) };
        return _rehearsedWipers;
    }
}
