namespace RacingGame.Host;

/// <summary>Catalogues du menu (véhicules, spéciales) : délègue aux statiques de <see cref="HostSettings"/>.</summary>
internal sealed class HostCatalog : IHostCatalog
{
    public IReadOnlyList<VehicleOption> Vehicles(IContentSource content)
    {
        HostContent host = HostContent.From(content);
        return HostSettings.Vehicles(host, host.SceneExists, host.Warn);
    }

    public IReadOnlyList<StageOption> Stages(IContentSource content)
    {
        HostContent host = HostContent.From(content);
        return HostSettings.Stages(host, host.SceneExists, host.Warn);
    }

    public StageVisualLocation StageVisual(IContentSource content, string id) => HostSettings.StageVisual(HostContent.From(content), id);
}
