using Godot;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Détail géométrique conservé de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    private const float FullDetailLodBias = 128f;
    // Au-delà, le maillage n'est plus dessiné : évite de payer le détail complet sur tout le circuit.
    private const float FullDetailRangeM = 200f;

    /// <summary>
    /// Comportement <c>KeepFullDetail</c> de la description : noms de matériaux du GLB dont les maillages
    /// gardent leur détail complet jusqu'à 200 m. Les niveaux de détail automatiques de l'import suppriment très près les parterres
    /// faits de petites cartes disjointes (fleurs de la fontaine de Long Beach). Aucun nom : rien ne change.
    /// Journal : <c>DETAIL id maillages=n</c>. Retourne le nombre de maillages concernés.
    /// </summary>
    private static int ApplyFullDetail(Node3D visual, string packageDirectory, IReadOnlyList<string> fullDetail)
    {
        if (fullDetail.Count == 0) return 0;
        HashSet<string> pattern = [.. fullDetail];
        int meshes = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            if (!Enumerable.Range(0, mesh.GetSurfaceCount())
                    .Any(surface => mesh.SurfaceGetMaterial(surface) is { } material && pattern.Contains(material.ResourceName))) continue;
            instance.LodBias = FullDetailLodBias;
            instance.VisibilityRangeEnd = FullDetailRangeM;
            instance.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
            meshes++;
        }
        GD.Print($"DETAIL {packageDirectory.TrimEnd('/').GetFile()} maillages={meshes}");
        return meshes;
    }
}
