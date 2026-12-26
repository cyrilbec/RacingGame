using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using RacingGame.Frontend.Sky;

namespace RacingGame.Host;

/// <summary>Descriptions statiques et empreinte du solveur : délègue à <see cref="HostSceneDescriptions"/> et <see cref="HostDiagnostics"/>.</summary>
internal sealed class HostDescriptions : IHostDescriptions
{
    public StageSceneInfo Stage(string contentRoot, string stageId) => HostSceneDescriptions.Stage(Disk(contentRoot), stageId);

    public VehicleSceneInfo Vehicle(string contentRoot, string vehicleId) => HostSceneDescriptions.Vehicle(Disk(contentRoot), vehicleId);

    // Aperçu de la dernière spéciale réglée : les noms de son GLB ne sont lus qu'une fois.
    private (string Root, string Stage, StageLookPreview Reader)? _preview;

    public StageSceneInfo StageLookPreview(string contentRoot, string stageId, string lookJson)
    {
        if (_preview is not { } preview || preview.Root != contentRoot || preview.Stage != stageId)
            _preview = preview = (contentRoot, stageId, new StageLookPreview(Disk(contentRoot).AsContentStore(), stageId));
        return SessionInfoBuilder.StageLook(preview.Reader.Read(lookJson));
    }

    public SkyView SkyPreview(string contentRoot, string stageId, int dayNumber, float localMinutes)
    {
        IContentStore store = Disk(contentRoot).AsContentStore();
        return SiteData.Load(store, stageId) is { } site ? SkyPublisher.At(site, SeasonData.LoadClimate(store, stageId), dayNumber, localMinutes) : default;
    }

    public WeatherLookView WeatherPreview(float cloudCover01, float rain01) => WeatherPublisher.Look(cloudCover01, rain01, rain01);

    public string FamilyName(int family) => HostSceneDescriptions.FamilyName(family);

    public ulong SolverHash(string contentRoot, string vehicleId, string stageId, int steps) =>
        HostDiagnostics.SolverHash(Disk(contentRoot), vehicleId, stageId, steps);

    // Lecture seule du contenu : ni réglages ni verrou, le dossier utilisateur n'est pas lu.
    private static DirectoryHostContent Disk(string contentRoot) => new(contentRoot, Path.GetTempPath(), HostEngine.Godot);
}
