using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal sealed class ScriptedDriver(IEnumerable<DriverInputs> commands) : IDriverCommandSource
{
    private readonly DriverInputs[] _commands = commands.ToArray();

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        if (step.StepNumber < 1 || step.StepNumber > _commands.Length)
            throw new InvalidOperationException($"Aucune commande scriptée pour le pas {step.StepNumber}.");

        return _commands[checked((int)(step.StepNumber - 1))];
    }
}
