namespace RacingGame.Frontend.Scene;

/// <summary>Constantes de l'herbe (Godot <c>Track/GrassBlades.cs</c>).</summary>
public sealed record GrassLayout(float ChunkMeters, float RadiusMeters, float MarginMeters, float ShadowMeters, float FullDensityMeters,
    float SparseDensityMeters, float FarDensity, int PointsPerSide, int BladesPerTuft, int Step)
{
    public static GrassLayout Default => throw new NotImplementedException();
}
