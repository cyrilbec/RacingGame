using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Replay;

/// <summary>
/// Sert à une session les commandes d'un replay, une par pas. Au-delà de la dernière, rend une commande neutre (frein léger,
/// rapport et type d'embrayage de la dernière commande) pour laisser la voiture s'arrêter ; <see cref="IsFinished"/> indique
/// que toutes les commandes enregistrées ont été servies.
/// </summary>
public sealed class ReplaySource(ReplayFile file) : IDriverCommandSource
{
    /// <summary>Frein appliqué après la dernière commande enregistrée, de 0 à 1.</summary>
    public const float NeutralBrake = .2f;

    private readonly ReplayFile _file = file ?? throw new ArgumentNullException(nameof(file));
    private long _served;

    public ReplayFile File => _file;
    /// <summary>Vrai quand la dernière commande enregistrée a été servie.</summary>
    public bool IsFinished => _served >= _file.StepCount;
    /// <summary>Numéro du dernier pas servi (0 avant le premier).</summary>
    public long StepsServed => _served;

    public void Reset() => _served = 0;

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        if (step.StepNumber < 1)
            throw new InvalidOperationException($"Numéro de pas invalide pour un replay : {step.StepNumber}.");
        _served = Math.Max(_served, step.StepNumber);
        if (step.StepNumber <= _file.StepCount) return _file.Commands[(int)(step.StepNumber - 1)];

        DriverInputs last = _file.StepCount > 0 ? _file.Commands[_file.StepCount - 1] : default;
        return new DriverInputs
        {
            Brake = NeutralBrake, RequestedGear = last.RequestedGear, DigitalClutch = last.DigitalClutch,
            ManualClutch = last.ManualClutch, ManualGate = last.ManualGate, Cockpit = last.Cockpit
        };
    }
}
