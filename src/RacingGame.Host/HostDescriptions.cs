namespace RacingGame.Host;

/// <summary>Descriptions statiques et empreinte du solveur : délègue à <see cref="HostSceneDescriptions"/> et <see cref="HostDiagnostics"/>.</summary>
internal sealed class HostDescriptions : IHostDescriptions
{
    public StageSceneInfo Stage(string contentRoot, string stageId) => HostSceneDescriptions.Stage(Disk(contentRoot), stageId);

    public VehicleSceneInfo Vehicle(string contentRoot, string vehicleId) => HostSceneDescriptions.Vehicle(Disk(contentRoot), vehicleId);

    public string FamilyName(int family) => HostSceneDescriptions.FamilyName(family);

    public ulong SolverHash(string contentRoot, string vehicleId, string stageId, int steps) =>
        HostDiagnostics.SolverHash(Disk(contentRoot), vehicleId, stageId, steps);

    // Lecture seule du contenu : ni réglages ni verrou, le dossier utilisateur n'est pas lu.
    private static DirectoryHostContent Disk(string contentRoot) => new(contentRoot, Path.GetTempPath(), HostEngine.Godot);
}
