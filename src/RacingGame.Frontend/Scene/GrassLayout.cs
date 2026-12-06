namespace RacingGame.Frontend.Scene;

/// <summary>Constantes de l'herbe (Godot <c>Track/GrassBlades.cs</c>).</summary>
public sealed record GrassLayout(float ChunkMeters, float RadiusMeters, float MarginMeters, float ShadowMeters, float FullDensityMeters,
    float SparseDensityMeters, float FarDensity, int PointsPerSide, int BladesPerTuft, int Step)
{
    public static GrassLayout Default { get; } = new(6f, 80f, 3f, 5f, 9f, 40f, 0.25f, 48, 8, 16);
}
