using System.Text.Json;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Teinte propre à chaque dalle de béton (clé <c>slabs</c> de <c>materials_look.json</c>) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    /// <summary>
    /// Clé facultative <c>slabs</c> : <c>{"tint":0.07,"cells":{"ac_ml_7":[4,8],…}}</c>. <c>cells</c> donne, par matériau multicouche, le nombre de dalles
    /// par tuile UV (u, v) ; la teinte, tirée par dalle, varie de ± <c>tint</c> en luminosité. Absente : rien ne change. Retourne le nombre de matériaux réglés.
    /// </summary>
    internal static int ApplySlabLook(Node3D visual, string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return 0;
        float tint;
        Dictionary<string, Vector2> cells = [];
        using (FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read))
        {
            try
            {
                JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
                if (!root.TryGetProperty("slabs", out JsonElement slabs)) return 0;
                tint = slabs.TryGetProperty("tint", out JsonElement t) ? t.GetSingle() : 0f;
                if (slabs.TryGetProperty("cells", out JsonElement c))
                    foreach (JsonProperty entry in c.EnumerateObject())
                        cells[entry.Name] = new Vector2(entry.Value[0].GetSingle(), entry.Value[1].GetSingle());
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
            {
                GD.PushWarning($"{path}: slabs is unreadable: {ex.Message}");
                return 0;
            }
        }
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
        GD.Print($"DALLES {packageDirectory.TrimEnd('/').GetFile()} materiaux={done.Count} teinte={tint}");
        return done.Count;
    }
}
