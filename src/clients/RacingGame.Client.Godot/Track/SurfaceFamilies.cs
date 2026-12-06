using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>Famille de matériaux hors route. L'entier est la valeur de l'uniforme <c>family</c> de TrackSurface.gdshader.</summary>
internal enum SurfaceFamily { Beton = 0, Metal = 1, Pneus = 2, Grillage = 3, Tole = 4, Toile = 5, Crepi = 6, Vitrage = 7, Vehicule = 8, Coque = 9 }

/// <summary>
/// Définition des familles (textures CC0, échelle, force, rugosité, porosité) propres à Godot. Le classement des matériaux
/// et les rôles de <c>materials_look.json</c> viennent de la description du cœur.
/// </summary>
internal static class SurfaceFamilies
{
    internal sealed record Definition(
        SurfaceFamily Family, string Name, string? TextureDirectory, string? TextureId,
        float TileMeters, float Strength, float Porosity, Vector4 RoughnessCurve);

    /// <summary>Rugosité de base = clamp(a - b * lum, lo, hi), dans l'ordre (a, b, lo, hi).</summary>
    internal static readonly Definition[] All =
    [
        new(SurfaceFamily.Beton, "beton", "res://assets/textures/beton/", "concrete_wall_001", 2.0f, 0.7f, 1.0f, new Vector4(0.95f, 0.35f, 0.55f, 0.95f)),
        new(SurfaceFamily.Metal, "metal", "res://assets/textures/metal/", "painted_metal_shutter", 1.5f, 0.5f, 0.2f, new Vector4(0.75f, 0.3f, 0.35f, 0.75f)),
        new(SurfaceFamily.Pneus, "pneus", null, null, 0.6f, 0.4f, 0.4f, new Vector4(0.85f, 0f, 0.85f, 0.85f)),
        // Grillages : Grillage.gdshader (alpha regonflé par mipmap), pas de texture de détail.
        new(SurfaceFamily.Grillage, "grillage", null, null, 1.0f, 0f, 0f, new Vector4(0.6f, 0f, 0.6f, 0.6f)),
        // Familles procédurales (aucune texture) : tôle ondulée, toile à trame fine, crépi grenu.
        new(SurfaceFamily.Tole, "tole", null, null, 1.0f, 0.6f, 0.3f, new Vector4(0.7f, 0.25f, 0.4f, 0.7f)),
        new(SurfaceFamily.Toile, "toile", null, null, 1.0f, 0.5f, 0.6f, new Vector4(0.9f, 0f, 0.9f, 0.9f)),
        new(SurfaceFamily.Crepi, "crepi", null, null, 1.0f, 0.5f, 0.9f, new Vector4(0.95f, 0.2f, 0.7f, 0.95f)),
        // Vitrage : réglage en place du matériau du GLB (rugosité basse, reflets des sondes et du ciel), pas de shader.
        new(SurfaceFamily.Vitrage, "vitrage", null, null, 1.0f, 0f, 0f, new Vector4(0.06f, 0f, 0.06f, 0.06f)),
        // Véhicules : réglage en place du matériau du GLB (albédo cuit trop sombre relevé par Strength, peinture semi-brillante).
        new(SurfaceFamily.Vehicule, "vehicule", null, null, 1.0f, 2.2f, 0f, new Vector4(0.38f, 0f, 0.38f, 0.38f)),
        // Coques de bateaux : même réglage en place, albédo déjà clair (à peine relevé), gelcoat plus lisse que la peinture.
        new(SurfaceFamily.Coque, "coque", null, null, 1.0f, 1.15f, 0f, new Vector4(0.22f, 0f, 0.22f, 0.22f))
    ];

    internal static Definition Of(SurfaceFamily family) => All[(int)family];

    /// <summary>
    /// Noms de nœuds d'un rôle de la description (noms du GLB) avec leur forme après l'import de Godot, qui retire ou remplace
    /// <c>. : / @ " %</c> : un nœud est retenu si son nom importé est l'une de ces formes.
    /// </summary>
    internal static HashSet<string> NodeNames(IEnumerable<string> glbNames)
    {
        HashSet<string> names = [];
        foreach (string name in glbNames)
        {
            names.Add(name);
            names.Add(string.Concat(name.Select(c => ".:/@\"%".Contains(c) ? '_' : c)));
            names.Add(string.Concat(name.Where(c => !".:/@\"%".Contains(c))));
        }
        return names;
    }

    /// <summary>Famille d'un matériau selon la description du cœur (<c>SessionInfo.StageScene.SurfaceFamilies</c>) ; null si aucune.</summary>
    internal static SurfaceFamily? Classify(IReadOnlyDictionary<string, SurfaceFamily> families, string materialName) =>
        families.TryGetValue(materialName, out SurfaceFamily family) ? family : null;
}
