namespace RacingGame.Host;

/// <summary>Descriptions statiques et empreinte du solveur : délègue à <see cref="HostSceneDescriptions"/> et <see cref="HostDiagnostics"/>.</summary>
internal sealed class HostDescriptions : IHostDescriptions
{
    public StageSceneInfo Stage(IContentSource content, string stageId) => HostSceneDescriptions.Stage(HostContent.From(content), stageId);

    public VehicleSceneInfo Vehicle(IContentSource content, string vehicleId) => HostSceneDescriptions.Vehicle(HostContent.From(content), vehicleId);

    public string FamilyName(int family) => HostSceneDescriptions.FamilyName(family);

    public ulong SolverHash(IContentSource content, string vehicleId, string stageId, int steps) =>
        HostDiagnostics.SolverHash(HostContent.From(content), vehicleId, stageId, steps);
}
