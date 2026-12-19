using System.Numerics;

namespace RacingGame.Frontend.Scene;

/// <summary>Constantes de l'herbe (Godot <c>Track/GrassBlades.cs</c>).</summary>
public sealed record GrassLayout(float ChunkMeters, float RadiusMeters, float MarginMeters, float ShadowMeters, float FullDensityMeters,
    float SparseDensityMeters, float FarDensity, int PointsPerSide, int BladesPerTuft, int Step)
{
    // Rayon de 50 m (80 avant le 2026-12-19) : au-delà, les brins font moins d'un pixel en 3440×1440 ; à Sebring, l'herbe coûtait 3,5 à 4 ms
    // par image dans les virages 2-3 (survol hitch-lap -Fly).
    public static GrassLayout Default { get; } = new(6f, 50f, 3f, 5f, 9f, 25f, 0.15f, 48, 8, 16);

    /// <summary>Au-delà de <c>EdgeStartMeters</c>, la densité décroît jusqu'à <c>EdgeDensity</c> (fraction) à <c>EdgeEndMeters</c> du bord du rayon.</summary>
    public float EdgeStartMeters { get; init; } = 28f;
    public float EdgeEndMeters { get; init; } = 45f;
    public float EdgeDensity { get; init; } = 0.06f;

    /// <summary>Loi de densité (0 à 1) à la distance <paramref name="meters"/> : palier lointain puis palier de bordure, produits.</summary>
    public float DensityAt(float meters)
    {
        float density = 1f - (1f - FarDensity) * SmoothStep(FullDensityMeters, SparseDensityMeters, meters);
        return density * (1f - (1f - EdgeDensity / FarDensity) * SmoothStep(EdgeStartMeters, EdgeEndMeters, meters));
    }

    /// <summary>La loi échantillonnée en <paramref name="samples"/> points réguliers de 0 à <see cref="RadiusMeters"/> inclus (<c>GrassInfo.DensityByDistance</c>).</summary>
    public float[] DensityTable(int samples)
    {
        float[] table = new float[samples];
        for (int i = 0; i < samples; i++) table[i] = DensityAt(RadiusMeters * i / (samples - 1));
        return table;
    }

    private static float SmoothStep(float from, float to, float x)
    {
        float t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Pente minimale (composante verticale de la normale) d'un triangle qui porte de l'herbe.</summary>
    public float MinUpNormal { get; init; } = 0.5f;

    /// <summary>Distance maximale d'une touffe au bord de la route (m).</summary>
    public float MaxRoadEdgeMeters { get; init; } = 30f;

    /// <summary>Revêtement posé sur l'herbe : entre le pied de la touffe (à 5 mm près) et le sommet des plus hauts brins ; marge horizontale du rayon d'une touffe.</summary>
    public float CoverBelowMeters { get; init; } = 0.005f;
    public float CoverAboveMeters { get; init; } = 0.12f;
    public float CoverMarginMeters { get; init; } = 0.1f;

    /// <summary>Points sondés autour d'une touffe pour le revêtement : centre puis +X, -X, +Y, -Y de <see cref="CoverMarginMeters"/> (jeu symétrique, indépendant du repère).</summary>
    /// <summary>Clé <c>ground.style</c> de <c>materials_look.json</c> : <c>Varied</c> (2) = nouvelle herbe et bordure de terre (carte des bas-côtés). Absente ou illisible : 0.</summary>
    public static int ReadStyle(Content.IContentStore store, string stageId)
    {
        using System.Text.Json.JsonDocument? document = SceneJson.Open(store, stageId, SceneJson.LookFileName);
        try
        {
            return document is not null && document.RootElement.TryGetProperty("ground", out System.Text.Json.JsonElement ground)
                && ground.TryGetProperty("style", out System.Text.Json.JsonElement style) && style.GetString() == "Varied" ? 2 : 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            return 0;
        }
    }

    public Vector2[] CoverProbes() =>
        [Vector2.Zero, new(CoverMarginMeters, 0f), new(-CoverMarginMeters, 0f), new(0f, CoverMarginMeters), new(0f, -CoverMarginMeters)];
}
