using System.Text.Json;
using Godot;

namespace RacingGame.Client.Godot.Track;

// Réglages d'aspect et de coût des arbres propres à un circuit : alphaFloor vient de la description (Values), vegetation.haut reste lue ici (rendu Godot pur).
internal sealed partial class VegetationField
{
    // Les matériaux des essences sont partagés entre circuits (MaterialCache) : la valeur est reposée à chaque chargement, 0 compris.
    private void SetAlphaFloor(float floor)
    {
        foreach (Group group in _groups)
        foreach (Mesh mesh in group.Model.Meshes)
        {
            if (mesh is QuadMesh quad) ((ShaderMaterial)quad.Material).SetShaderParameter("alpha_floor", floor);
            else
                for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                    (mesh.SurfaceGetMaterial(s) as ShaderMaterial)?.SetShaderParameter("alpha_floor", floor);
        }
    }

    /// <summary>Clé <c>vegetation.haut</c> de <c>materials_look.json</c>, en préréglage Haut seul : <c>lodMeters</c> (fin des niveaux LOD0, LOD1
    /// et LOD2, m) et <c>shadowLod</c> (dernier niveau qui projette une ombre, 0 à 2). Absente : réglages du préréglage.</summary>
    private void ReadHighTuning(string packageDirectory)
    {
        if (RenderQualitySettings.Current != RenderQuality.Haut) return;
        // Lecture conservée (classe R de l'inventaire du plan 74) : niveaux de détail et ombres propres à Godot, sans équivalent Unreal.
        string path = packageDirectory.PathJoin("materials_look.json");
        if (!global::Godot.FileAccess.FileExists(path)) return;
        try
        {
            using global::Godot.FileAccess file = global::Godot.FileAccess.Open(path, global::Godot.FileAccess.ModeFlags.Read);
            using JsonDocument document = JsonDocument.Parse(file.GetAsText());
            if (!document.RootElement.TryGetProperty("vegetation", out JsonElement vegetation) || !vegetation.TryGetProperty("haut", out JsonElement tuning)) return;
            if (tuning.TryGetProperty("lodMeters", out JsonElement meters))
                _distances = [meters[0].GetSingle(), meters[1].GetSingle(), meters[2].GetSingle(), float.PositiveInfinity];
            if (tuning.TryGetProperty("shadowLod", out JsonElement shadow)) _shadowLod = Math.Clamp(shadow.GetInt32(), 0, 2);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        {
            GD.PushWarning($"{path}: vegetation.haut is unreadable: {ex.Message}");
        }
    }
}
