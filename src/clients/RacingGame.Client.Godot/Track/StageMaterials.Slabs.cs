using System.Text.Json;
using Godot;
using RacingGame.Host;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Teinte propre à chaque dalle de béton (calques <c>SlabTint</c>) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    /// <summary>
    /// Calques <c>SlabTint</c> de la description : <c>Cells</c> donne, par matériau multicouche, le nombre de dalles par tuile UV (u, v) ;
    /// la teinte, tirée par dalle, varie de ± <c>Tint</c> en luminosité. Aucun calque : rien ne change. Retourne le nombre de matériaux réglés.
    /// </summary>
    internal static int ApplySlabLook(Node3D visual, IReadOnlyDictionary<string, SurfaceLayer> slabs)
    {
        if (slabs.Count == 0) return 0;
        HashSet<Material> done = [];
        float strongest = 0f;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if ((instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is not ShaderMaterial { } material
                    || material.Shader?.ResourcePath != MultilayerShaderPath || !slabs.TryGetValue(material.ResourceName, out SurfaceLayer? slab)
                    || slab.Tint is not > 0f || material.GetShaderParameter("replace_base").AsBool() || !done.Add(material)) continue;
                material.SetShaderParameter("slab_cells", new Vector2(slab.Cells!.Value.X, slab.Cells!.Value.Y));
                material.SetShaderParameter("slab_tint", slab.Tint.Value);
                strongest = Math.Max(strongest, slab.Tint.Value);
            }
        }
        GD.Print($"DALLES materiaux={done.Count} teinte={strongest}");
        return done.Count;
    }
}
