namespace RacingGame.Host;

// Groupe « wildlife » : densité des oiseaux (wildlife-settings.json), prise en compte au prochain lancement.
public sealed partial class OptionCatalog
{
    private static readonly string[] BirdLabels = ["Aucun (performance)", "Peu", "Normal"];

    private static readonly IReadOnlyList<OptionChoice> BirdChoices =
        [.. Enum.GetValues<HostBirdDensity>().Select(d => new OptionChoice(d.ToString(), BirdLabels[(int)d]))];

    private void BuildWildlife()
    {
        Add(new(new("wildlife.birds", "wildlife", "Oiseaux", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.Wildlife.Birds.ToString()),
            v => _settings.SetWildlife(new(Enum.Parse<HostBirdDensity>(v.Choice!))))
        { Choices = () => BirdChoices, InRequest = true });
    }
}
