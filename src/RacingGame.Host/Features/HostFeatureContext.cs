using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Host.Features;

/// <summary>
/// Ce dont les modules ont besoin à la composition, et accès typé aux modules déjà créés (<see cref="Get{T}"/>) pour les sources croisées.
/// Construit une fois dans <c>GameHost.Compose</c>.
/// </summary>
internal sealed class HostFeatureContext
{
    private readonly List<IHostFeature> _created = [];

    public required HostOptions Options { get; init; }
    public required VehiclePackageDefinition Definition { get; init; }
    public required VehicleSpecs Specs { get; init; }
    public required IReadOnlyList<VehicleSpecs> OpponentSpecs { get; init; }
    public required float FuelDensityKgPerLiter { get; init; }
    public required double ReplayDurationSeconds { get; init; }
    public required SessionInfo Info { get; init; }
    public required HostSettings Settings { get; init; }
    public required IContentStore Store { get; init; }
    public required string StageId { get; init; }
    public required SiteInfo? Site { get; init; }
    public required DashboardLimits DashboardLimits { get; init; }
    /// <summary>Réglage de rendu effectif (qualité, réglage utilisateur, moteur), lu une fois à la composition.</summary>
    public required Func<HostRenderSetting, int> EffectiveRender { get; init; }
    /// <summary>Sources de la météo à chaque image (chronologie, eau, route, composé, vent).</summary>
    public required Func<WeatherSources> WeatherSources { get; init; }

    /// <summary>Module déjà créé de ce type, ou null.</summary>
    public T? Get<T>() where T : class, IHostFeature
    {
        foreach (IHostFeature feature in _created)
            if (feature is T typed) return typed;
        return null;
    }

    internal void Add(IHostFeature feature) => _created.Add(feature);

    internal IHostFeature[] Created() => [.. _created];
}
