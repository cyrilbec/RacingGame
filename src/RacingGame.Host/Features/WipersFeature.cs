using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Host.Features;

/// <summary>
/// Seul écrivain du bloc <c>Wipers</c> : angles publiés par le solveur, ou, tant qu'une répétition est active (outils de vérification),
/// balais joués hors boucle par <see cref="Rehearse"/>, qui fait aussi avancer l'eau du pare-brise.
/// </summary>
internal sealed class WipersFeature(VehiclePackageDefinition definition, Func<WiperGeometry?>? geometryProvider, Func<WindscreenBuffer?> windscreen) : IHostFeature
{
    private const int MaxRehearsalSteps = 1_000_000;

    private bool _active;
    private WiperRehearsal? _rehearsal;
    private WiperRehearsalView _rehearsed;

    public string Name => "wipers";

    public void Publish(in FrameContext context, ref FrameView view)
    {
        VehiclePresentation presentation = context.Player.Presentation;
        FrameViewBuilder.FillWipers(in presentation, ref view.Wipers);
        if (_active) view.Wipers = _rehearsed.View;
    }

    /// <summary>Répétition des essuie-glaces : <paramref name="command"/> actif, joue ses pas et fige le résultat dans la vue jusqu'à la commande inactive.</summary>
    internal WiperRehearsalView Rehearse(in WiperRehearsalCommand command)
    {
        if (command.Active == 0)
        {
            _active = false;
            _rehearsal = null;
            return default;
        }
        if ((uint)command.Mode > 3u) throw new ArgumentException($"répétition des essuie-glaces : commande {command.Mode} hors de 0 à 3.");
        if ((uint)command.Steps > MaxRehearsalSteps) throw new ArgumentException($"répétition des essuie-glaces : {command.Steps} pas hors bornes.");
        float dt = command.StepSeconds;
        if (command.Steps > 0 && !(dt > 0f && float.IsFinite(dt))) throw new ArgumentException("répétition des essuie-glaces : pas de temps non positif.");
        // Sans balais déclarés ou sans géométrie du moteur, seule l'eau avance : la vue reste au repos.
        if (!_active || command.Restart != 0 || _rehearsal is null)
            _rehearsal = geometryProvider?.Invoke() is { } geometry && definition.Visual.Wipers is { } wipers
                ? new WiperRehearsal(VehicleConfigurationInfo.ResolveSpecs(wipers, geometry)) : null;
        _active = true;

        Vector3 air = command.Air, force = command.SpecificForce;
        WipersView view = _rehearsal?.View() ?? default;
        WindscreenBuffer? water = windscreen();
        for (int step = 0; step < command.Steps; step++)
        {
            if (_rehearsal is { } wipers)
            {
                if (command.Passive != 0) view = wipers.StepPassive(dt, air, force);
                else
                {
                    wipers.Step(dt, command.Mode, command.SweepFirst != 0 && step == 0, air, force);
                    view = wipers.View();
                }
            }
            water?.Advance(dt, command.RainRateMmPerH, 0f, in view, air, force);
        }
        if (command.Steps > 0) water?.Publish();
        _rehearsed = new WiperRehearsalView { View = view, Parked = (byte)(_rehearsal?.IsParked ?? true ? 1 : 0) };
        return _rehearsed;
    }
}
