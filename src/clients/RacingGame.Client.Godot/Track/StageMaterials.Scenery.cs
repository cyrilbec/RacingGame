using System.Globalization;
using System.Linq;
using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>Finesse et distance du décor de <see cref="StageMaterials"/> (réglages GodotSceneryDetail et GodotSceneryDistance).</summary>
internal static partial class StageMaterials
{
    /// <summary>Plus grande dimension (m) d'un petit objet du décor, seul concerné par la distance d'affichage.</summary>
    internal const float SmallSceneryMeters = 10f;

    /// <summary>
    /// Décor du GLB du circuit : biais de niveau de détail <paramref name="lodBias"/> (1 = inchangé ; plus bas, les niveaux de
    /// détail de l'import arrivent plus tôt, ombres comprises) et, si <paramref name="distance"/> est positive, fin d'affichage à
    /// cette distance des objets de moins de <see cref="SmallSceneryMeters"/> (ombre comprise). Restent intacts les maillages dont
    /// un matériau est dans <paramref name="ground"/> (route, vibreurs, sol, herbe, multicouches) et ceux qui ont déjà une portée
    /// de visibilité ou un biais. À appeler avant tout remplacement de matériau (noms d'origine du GLB) ; <c>KeepFullDetail</c>
    /// (<see cref="ApplyNodeBehaviors"/>) passe ensuite et prime. Journal : <c>DECOR id finesse=… distance=… simplifies=n masques=n</c>.
    /// </summary>
    internal static (int Simplified, int Limited) ApplyScenery(Node3D visual, string packageDirectory, IReadOnlySet<string> ground, float lodBias, float distance)
    {
        bool simplify = lodBias < 1f, limit = distance > 0f;
        int simplified = 0, limited = 0;
        if (simplify || limit)
            foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
            {
                if (instance.Mesh is not { } mesh || instance.LodBias != 1f
                    || instance.VisibilityRangeBegin != 0f || instance.VisibilityRangeEnd != 0f) continue;
                if (Enumerable.Range(0, mesh.GetSurfaceCount()).Any(surface =>
                        (instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is { } material
                        && ground.Contains(material.ResourceName))) continue;
                if (simplify)
                {
                    instance.LodBias = lodBias;
                    simplified++;
                }
                if (limit && LongestSide(visual, instance, mesh) <= SmallSceneryMeters)
                {
                    instance.VisibilityRangeEnd = distance;
                    instance.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
                    limited++;
                }
            }
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"DECOR {packageDirectory.TrimEnd('/').GetFile()} finesse={lodBias:0.###} distance={distance:0} simplifies={simplified} masques={limited}"));
        return (simplified, limited);
    }

    /// <summary>Plus grande dimension (m) du maillage dans le repère parent du circuit, sans passer par l'arbre de scène (pas encore attaché).</summary>
    private static float LongestSide(Node3D visual, Node3D instance, Mesh mesh)
    {
        Transform3D transform = instance.Transform;
        for (Node? parent = instance.GetParent(); parent is Node3D node && node != visual; parent = node.GetParent())
            transform = node.Transform * transform;
        return (visual.Transform * transform * mesh.GetAabb()).GetLongestAxisSize();
    }
}
