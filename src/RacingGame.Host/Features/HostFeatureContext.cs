using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Frontend.Wildlife;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;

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
    /// <summary>Pas de simulation par seconde (durées des bandeaux de course du HUD).</summary>
    public int StepsPerSecond { get; init; } = 1000;
    /// <summary>Option <c>hud.standings</c> du profil actif ; null : tour du classement toujours affichée.</summary>
    public Func<bool>? StandingsHudEnabled { get; init; }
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
    public required HostBuffers Buffers { get; init; }
    public required EngineCoordinates Coordinates { get; init; }
    public required ComposedSession Composed { get; init; }
    public required StageSetup Stage { get; init; }
    public required VehicleBodyMotion BodyMotion { get; init; }
    /// <summary>Rayon de pose des billes et débris (m), lu par le module à chaque reconstruction.</summary>
    public required Func<float> ScatterRadiusMeters { get; init; }
    /// <summary>Réglages utilisateur du véhicule (null tant que non lus), relus à chaque image.</summary>
    public required Func<RacingGame.Controls.VehicleUserSettings?> UserSettings { get; init; }
    public required PhotoMode Photo { get; init; }
    public required CameraRig Camera { get; init; }
    /// <summary>Passe à la vue suivante de la caméra de l'hôte.</summary>
    public required Action CycleCameraView { get; init; }
    public required Func<Vector3, float?> GroundHeightIso { get; init; }
    /// <summary>Oiseaux décrits par la spéciale ; null sans oiseaux (densité <c>None</c> ou pas de <c>wildlife.json</c>).</summary>
    public required BirdWorldDefinition? BirdDefinition { get; init; }
    public required HostBirdDensity BirdDensity { get; init; }
    /// <summary>Position ISO de la caméra réellement affichée, ou null tant que le moteur n'en a pas fourni.</summary>
    public required Func<Vector3?> ViewerIsoPosition { get; init; }
    /// <summary>Empreintes de <c>vehicle.json</c> et de <c>stage.json</c> (celles du replay) ; vides si non calculées ou illisibles.</summary>
    public string VehicleSha { get; init; } = "";
    public string StageSha { get; init; } = "";
    /// <summary>Journal de l'hôte (ligne d'information) ; null sans journal.</summary>
    public Action<string>? Log { get; init; }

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
