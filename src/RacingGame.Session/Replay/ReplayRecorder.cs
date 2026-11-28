using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session.Replay;

/// <summary>
/// Décorateur qui enregistre la commande de chaque pas d'une autre source, sans la modifier. Un <see cref="PhysicsSession"/>
/// qui n'en reçoit pas ne paie rien : l'enregistrement n'existe que si l'appelant enveloppe sa source.
/// </summary>
public sealed class ReplayRecorder(IDriverCommandSource inner, int initialCapacity = 0) : IDriverCommandSource
{
    private readonly IDriverCommandSource _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly List<DriverInputs> _commands = new(Math.Max(0, initialCapacity));

    public bool UsesTarmacAssist => _inner.UsesTarmacAssist;
    public float SteeringLockExcessRadians => _inner.SteeringLockExcessRadians;

    /// <summary>Nombre de commandes enregistrées depuis le dernier <see cref="Reset"/>.</summary>
    public int Count => _commands.Count;

    /// <summary>Relaie le reset à la source enveloppée et démarre un nouvel enregistrement.</summary>
    public void Reset()
    {
        _inner.Reset();
        _commands.Clear();
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        DriverInputs command = _inner.GetCommand(in step, in observation);
        long index = step.StepNumber - 1;
        if (index < 0 || index > _commands.Count)
            throw new InvalidOperationException(
                $"Le pas {step.StepNumber} ne suit pas les {_commands.Count} commandes enregistrées : l'enregistrement doit commencer au pas 1 après un Reset.");
        // Une même demande répétée remplace la précédente : la dernière commande servie au solveur fait foi.
        if (index < _commands.Count) _commands.RemoveRange((int)index, _commands.Count - (int)index);
        _commands.Add(command);
        return command;
    }

    /// <summary>Fige l'enregistrement en un replay ; l'enregistreur peut continuer ou être réinitialisé ensuite.</summary>
    public ReplayFile ToFile(ReplayHeader header, in VehicleSpawn spawn, RubberGrid? rubberStart = null, float rubberLevel = 0f) =>
        new(header, spawn, _commands.ToArray(), rubberStart, rubberLevel);
}
