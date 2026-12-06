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
    /// Clé facultative <c>fullDetail</c> de <c>materials_look.json</c> : expression des noms de matériaux du GLB dont les maillages
    /// gardent leur détail complet jusqu'à 200 m. Les niveaux de détail automatiques de l'import suppriment très près les parterres
    /// faits de petites cartes disjointes (fleurs de la fontaine de Long Beach). Absente : rien ne change.
    /// Journal : <c>DETAIL id maillages=n</c>. Retourne le nombre de maillages concernés.
    /// </summary>
    internal static int ApplyFullDetail(Node3D visual, string packageDirectory)
    {
        if (ReadFullDetail(packageDirectory) is not { } pattern) return 0;
        int meshes = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            if (!Enumerable.Range(0, mesh.GetSurfaceCount())
                    .Any(surface => mesh.SurfaceGetMaterial(surface) is { } material && pattern.IsMatch(material.ResourceName))) continue;
            instance.LodBias = FullDetailLodBias;
            instance.VisibilityRangeEnd = FullDetailRangeM;
            instance.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled;
            meshes++;
        }
        GD.Print($"DETAIL {packageDirectory.TrimEnd('/').GetFile()} maillages={meshes}");
        return meshes;
    }

    private static Regex? ReadFullDetail(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return null;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            return JsonDocument.Parse(file.GetAsText()).RootElement.TryGetProperty("fullDetail", out JsonElement value)
                && value.GetString() is { Length: > 0 } pattern ? new Regex(pattern) : null;
        }
        catch (System.Exception ex) when (ex is JsonException or System.InvalidOperationException or System.ArgumentException)
        {
            GD.PushWarning($"{path}: fullDetail is unreadable: {ex.Message}");
            return null;
        }
    }
}
