namespace RacingGame.Host;

/// <summary>
/// Constantes de la scène statique et du souffle que le client lit sans appeler l'hôte (mêmes valeurs que la description du cœur ;
/// le scénario « contrat d'hôte : constantes de scène » les compare à <c>SceneRules</c> et <c>WakeSelector</c>).
/// </summary>
public static class SceneConstants
{
    public const int MaxUnderpasses = 16;
    public const float RibbonCellMeters = 100f, RibbonLiftMeters = 0.002f, MinJointMeshMeters = 0.12f;
    public const float TracksideCellMeters = 25f, TracksideNearLodMeters = 30f, TracksideFarLodMeters = 90f;
    public const int VergeTexels = 512;
    public const float VergeTexelMeters = 0.25f, VergeMaxMeters = 5f, VergeWindowMeters = VergeTexels * VergeTexelMeters;
    public const float GrassTexelMeters = 0.08f, RutTexelMeters = 0.04f;
    public const int WakeMaxCars = 8;
    public const float WakeMinSpeedMps = 10f;
}

/// <summary>Tailles des tampons publiés (mêmes valeurs que les tampons de l'hôte).</summary>
public static class HostBufferLimits
{
    public const int FfbTelemetryCapacity = 1200;
    public const int GroundFieldTexels = 512;
    public const int SoilRutTexels = 1024;
    public const int EventCapacity = 64;
    public const int ParticleSpawnCapacity = 4096;
}
