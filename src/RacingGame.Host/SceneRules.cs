using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Frontend.Scene;

namespace RacingGame.Host;

/// <summary>
/// Règles pures de la scène statique que le client applique sans les copier (partie « chargement » de la frontière, avec
/// <see cref="StageSceneInfo"/>) : tirages stables du placement, carte des bas-côtés, constantes des rubans et du bord de piste.
/// Aucun état ; mêmes valeurs que la description du cœur (<c>RacingGame.Frontend.Scene</c>).
/// </summary>
public static class SceneRules
{
    /// <summary>Taille du tableau de passages couverts du shader de pluie.</summary>
    public const int MaxUnderpasses = Underpass.Max;

    /// <summary>Rubans : cellule de regroupement, soulèvement au-dessus de la route, longueur minimale d'un maillage de joint (m).</summary>
    public const float RibbonCellMeters = RibbonLayout.CellMeters, RibbonLiftMeters = RibbonLayout.LiftMeters,
        MinJointMeshMeters = RibbonLayout.MinJointMeshMeters;

    /// <summary>Bord de piste : cellule (m) de <see cref="TracksideInfo.Cell"/> et fins de LOD0 et de LOD1 par défaut (m).</summary>
    public const float TracksideCellMeters = TracksideLayout.CellMeters;
    public static float TracksideNearLodMeters => TracksideLayout.NearLodMeters;
    public static float TracksideFarLodMeters => TracksideLayout.FarLodMeters;

    /// <summary>Carte des bas-côtés : fenêtre carrée de <see cref="VergeTexels"/> texels, distance codée sur un octet jusqu'à <see cref="VergeMaxMeters"/>.</summary>
    public const int VergeTexels = VergeMap.Texels;
    public const float VergeTexelMeters = VergeMap.TexelMeters, VergeMaxMeters = VergeMap.MaxMeters, VergeWindowMeters = VergeMap.WindowMeters;

    /// <summary>Tirage stable dans [0, 1[ attaché à une cellule (herbe, gomme).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Unit(int x, int z, int salt) => ScatterHash.Unit(x, z, salt);

    /// <summary>Empreinte des cellules de gomme des stations [first, end) (RGB, <paramref name="width"/> stations par rangée).</summary>
    public static ulong HashChunk(ReadOnlySpan<byte> rgb, int first, int end, int lateralCells, int width) =>
        ScatterHash.HashChunk(rgb, first, end, lateralCells, width);

    /// <summary>Distance au bitume de chaque texel (octets, rangée par rangée) pour des triangles (X, Z monde, six flottants chacun) et l'origine de la fenêtre.</summary>
    public static byte[] BuildVergeMap(ReadOnlySpan<float> triangles, Vector2 origin) => VergeMap.Build(triangles, origin);
}
