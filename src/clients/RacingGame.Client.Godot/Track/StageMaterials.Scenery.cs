using System.Globalization;
using System.Linq;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Finesse et distance du décor de <see cref="StageMaterials"/> (réglages GodotSceneryDetail et GodotSceneryDistance).</summary>
internal static partial class StageMaterials
{
    /// <summary>
    /// Décor du GLB du circuit : biais de niveau de détail <paramref name="lodBias"/> (1 = inchangé ; plus bas, les niveaux de
    /// détail de l'import arrivent plus tôt, ombres comprises) et, si <paramref name="distance"/> est positive, fin d'affichage à
    /// cette distance des objets de moins de <see cref="SceneConstants.SmallSceneryMeters"/> (ombre comprise). Restent intacts les maillages dont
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
                if (limit && LongestSide(visual, instance, mesh) <= SceneConstants.SmallSceneryMeters)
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

    /// <summary>Calque visuel 13 : maillages du décor de moins de <see cref="SceneConstants.SmallSceneryMeters"/>, que le réglage MirrorContent retire des rétroviseurs.</summary>
    internal const uint SmallSceneryLayer = 1u << 13;

    /// <summary>
    /// Pose <see cref="SmallSceneryLayer"/> sur les maillages du décor (hors <paramref name="ground"/>) dont la plus grande dimension
    /// ne dépasse pas <see cref="SceneConstants.SmallSceneryMeters"/>. Indépendant d'ApplyScenery. Journal : <c>DECOR id calque_petits=n</c>.
    /// </summary>
    internal static int MarkSmallScenery(Node3D visual, string packageDirectory, IReadOnlySet<string> ground)
    {
        int marked = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            if (Enumerable.Range(0, mesh.GetSurfaceCount()).Any(surface =>
                    (instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is { } material
                    && ground.Contains(material.ResourceName))) continue;
            if (LongestSide(visual, instance, mesh) > SceneConstants.SmallSceneryMeters) continue;
            instance.Layers |= SmallSceneryLayer;
            marked++;
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture, $"DECOR {packageDirectory.TrimEnd('/').GetFile()} calque_petits={marked}"));
        return marked;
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
