using RacingGame.Frontend.Scene;

namespace RacingGame.Host;

/// <summary>
/// Règles pures de la scène statique que le client applique sans les copier (partie « chargement » de la frontière, avec
/// <see cref="StageSceneInfo"/>) : constantes de la carte des bas-côtés, des rubans et du bord de piste.
/// Aucun état ; mêmes valeurs que la description du cœur (<c>RacingGame.Frontend.Scene</c>).
/// </summary>
public static class SceneRules
{
    /// <summary>Taille du tableau de passages couverts du shader de pluie.</summary>
    public const int MaxUnderpasses = Underpass.Max;

    /// <summary>Rubans : cellule de regroupement, soulèvement au-dessus de la route, longueur minimale d'un maillage de joint (m).</summary>
    public const float RibbonCellMeters = RibbonLayout.CellMeters, RibbonLiftMeters = RibbonLayout.LiftMeters,
        MinJointMeshMeters = RibbonLayout.MinJointMeshMeters;

    /// <summary>Petit décor : plus long côté (m) en deçà duquel un objet de décor est coupé plus tôt (ombre comprise).</summary>
    public const float SmallSceneryMeters = 10f;

    /// <summary>Bord de piste : cellule (m) de <see cref="TracksideInfo.Cell"/> et fins de LOD0 et de LOD1 par défaut (m).</summary>
    public const float TracksideCellMeters = TracksideLayout.CellMeters;
    public static float TracksideNearLodMeters => TracksideLayout.NearLodMeters;
    public static float TracksideFarLodMeters => TracksideLayout.FarLodMeters;

    /// <summary>Carte des bas-côtés : fenêtre carrée de <see cref="VergeTexels"/> texels, distance codée sur un octet jusqu'à <see cref="VergeMaxMeters"/>.</summary>
    public const int VergeTexels = VergeMap.Texels;
    public const float VergeTexelMeters = VergeMap.TexelMeters, VergeMaxMeters = VergeMap.MaxMeters, VergeWindowMeters = VergeMap.WindowMeters;
}
