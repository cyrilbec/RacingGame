using RacingGame.Session;

namespace RacingGame.Host;

// Groupe « simulation » : cadence de simulation (simulation-settings.json), prise en compte au prochain lancement.
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> RateChoices =
        [.. SimulationRate.SupportedFrequenciesHz.ToArray().Select(hz => new OptionChoice(Invariant(hz), Invariant(hz) + " Hz"))];

    private void BuildSimulation()
    {
        Add(new(new("simulation.rate", "simulation", "Fréquence de simulation", OptionKind.Choice, OptionApply.NextLaunch, 0, 0, 0, "Hz"),
            () => OptionValue.Of(Invariant(_settings.Simulation.FrequencyHz)),
            v => Controls?.SetSimulationRate(int.Parse(v.Choice!, System.Globalization.CultureInfo.InvariantCulture))
                ?? _settings.SetSimulationRate(int.Parse(v.Choice!, System.Globalization.CultureInfo.InvariantCulture)))
        { Choices = () => RateChoices });
    }
}
