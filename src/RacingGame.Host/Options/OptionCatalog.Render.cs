namespace RacingGame.Host;

// Groupe « render » : qualité et mode d'affichage (HostSettings, render-settings.json).
public sealed partial class OptionCatalog
{
    private static readonly IReadOnlyList<OptionChoice> QualityChoices =
        [new(nameof(HostRenderQuality.Low), "Bas"), new(nameof(HostRenderQuality.Medium), "Moyen"),
         new(nameof(HostRenderQuality.High), "Haut"), new(nameof(HostRenderQuality.Ultra), "Ultra")];

    private static readonly IReadOnlyList<OptionChoice> DisplayChoices =
        [new(nameof(HostDisplayMode.Windowed), "Fenêtré"), new(nameof(HostDisplayMode.Fullscreen), "Plein écran")];

    private void BuildRender()
    {
        Add(new(new("render.quality", "render", "Qualité graphique", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.RenderQuality.ToString()),
            v => _settings.SetRenderQuality(Enum.Parse<HostRenderQuality>(v.Choice!)))
        { Choices = () => QualityChoices });
        Add(new(new("render.display", "render", "Affichage", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.DisplayMode.ToString()),
            v => _settings.SetDisplayMode(Enum.Parse<HostDisplayMode>(v.Choice!)))
        { Choices = () => DisplayChoices });
    }
}
