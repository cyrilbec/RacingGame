namespace RacingGame.Host;

public sealed partial class GameHost
{
    /// <summary>Catalogue d'options de la partie, branché sur les réglages de la session (prompt 05).</summary>
    public OptionCatalog Options => _optionCatalog ??= OptionCatalog.OpenInGame(_options.Content, Controls,
        new(Path.GetFileName(_vehicleDirectory), CockpitSpecs, DefaultFrontBrakePercent));

    private OptionCatalog? _optionCatalog;
}
