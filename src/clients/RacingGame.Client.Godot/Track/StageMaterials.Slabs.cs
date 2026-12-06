using System.Text.Json;
using Godot;
using RacingGame.Host;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Teinte propre à chaque dalle de béton (clé <c>slabs</c> de <c>materials_look.json</c>) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    /// <summary>
    /// Valeurs <c>Slabs</c> de la description : teinte et <c>Cells</c>, qui donne, par matériau multicouche, le nombre de dalles
    /// par tuile UV (u, v) ; la teinte, tirée par dalle, varie de ± <c>tint</c> en luminosité. Absentes : rien ne change. Retourne le nombre de matériaux réglés.
    /// </summary>
    internal static int ApplySlabLook(Node3D visual, SlabValuesInfo? slabs)
    {
        if (slabs is null) return 0;
        float tint = slabs.Tint;
        Dictionary<string, Vector2> cells = slabs.Cells.ToDictionary(c => c.Key, c => new Vector2(c.Value[0], c.Value[1]));
        if (tint <= 0f || cells.Count == 0) return 0;
        HashSet<Material> done = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if ((instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is not ShaderMaterial { } material
                    || material.Shader?.ResourcePath != MultilayerShaderPath || !cells.TryGetValue(material.ResourceName, out Vector2 grid)
                    || material.GetShaderParameter("replace_base").AsBool() || !done.Add(material)) continue;
                material.SetShaderParameter("slab_cells", grid);
                material.SetShaderParameter("slab_tint", tint);
            }
        }
        GD.Print($"DALLES materiaux={done.Count} teinte={tint}");
        return done.Count;
    }
}
