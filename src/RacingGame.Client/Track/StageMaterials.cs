using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace RacingGame.Client.Track;

/// <summary>
/// Remplace, après le chargement du GLB d'un circuit, les matériaux listés dans <c>materials.json</c>
/// (écrit par tools/assetto_corsa/ac_visual.py) par les shaders Godot qui reproduisent ceux d'Assetto Corsa.
/// Sans fichier, ou pour un matériau inconnu, le matériau PBR du GLB reste en place.
/// </summary>
internal static class StageMaterials
{
    public const string FileName = "materials.json";
    private const string MultilayerShaderPath = "res://Track/AcMultilayer.gdshader";

    /// <summary>Hauteur (m) dont la couche de traces de pneus d'Imola flotte au-dessus de l'asphalte (mesurée : 0,40 à 0,51 m, médiane 0,45).</summary>
    internal const float TyreMarkLayerLowerMeters = 0.43f;

    private const string TyreMarkMaterialPrefix = "tyres_add2";

    /// <summary>
    /// Le GLB d'Imola contient une couche transparente de traces de pneus (matériau <c>tyres_add2</c>) posée environ 45 cm
    /// au-dessus de la route : les traces flottent, et projettent leurs ombres sur la voiture. On abaisse cette couche
    /// de <see cref="TyreMarkLayerLowerMeters"/> (verticale du circuit) et on l'exclut des ombres. Sans effet sur un
    /// circuit sans ce matériau.
    /// </summary>
    internal static int LowerTyreMarkLayer(Node3D visual)
    {
        int lowered = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            bool tyreMarks = false;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                tyreMarks |= mesh.SurfaceGetMaterial(surface)?.ResourceName.StartsWith(TyreMarkMaterialPrefix, StringComparison.OrdinalIgnoreCase) == true;
            if (!tyreMarks) continue;
            Transform3D toRoot = Transform3D.Identity;
            for (Node? parent = instance.GetParent(); parent is Node3D parent3D && parent3D != visual; parent = parent.GetParent())
                toRoot = parent3D.Transform * toRoot;
            instance.Position += toRoot.Basis.Inverse() * new Vector3(0f, -TyreMarkLayerLowerMeters, 0f);
            instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            lowered++;
        }
        return lowered;
    }

    public static int Apply(Node3D visual, string packageDirectory)
    {
        string path = packageDirectory.PathJoin(FileName);
        if (!FileAccess.FileExists(path)) return 0;
        Dictionary<string, ShaderMaterial> materials = Read(path, packageDirectory);
        if (materials.Count == 0) return 0;
        int replaced = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.SurfaceGetMaterial(surface) is not { ResourceName: { Length: > 0 } name }
                    || !materials.TryGetValue(name, out ShaderMaterial? shader)) continue;
                instance.SetSurfaceOverrideMaterial(surface, shader);
                replaced++;
            }
        }
        return replaced;
    }

    internal static Dictionary<string, ShaderMaterial> Read(string path, string packageDirectory)
    {
        Dictionary<string, ShaderMaterial> result = [];
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        JsonElement root;
        try { root = JsonDocument.Parse(file.GetAsText()).RootElement; }
        catch (JsonException ex)
        {
            GD.PushWarning($"{path} is unreadable: {ex.Message}");
            return result;
        }
        if (!root.TryGetProperty("materials", out JsonElement entries)) return result;
        Shader shader = GD.Load<Shader>(MultilayerShaderPath);
        foreach (JsonProperty entry in entries.EnumerateObject())
        {
            if (entry.Value.TryGetProperty("shader", out JsonElement kind) && kind.GetString() == "multilayer"
                && Multilayer(shader, entry.Value, packageDirectory) is { } material)
            {
                material.ResourceName = entry.Name;
                result[entry.Name] = material;
            }
        }
        return result;
    }

    private static ShaderMaterial? Multilayer(Shader shader, JsonElement entry, string packageDirectory)
    {
        ShaderMaterial material = new() { Shader = shader };
        if (!SetTexture(material, "mask_tex", entry, "mask", packageDirectory)) return null;
        string[] layers = ["layer_r", "layer_g", "layer_b", "layer_a"];
        if (!entry.TryGetProperty("layers", out JsonElement files) || files.GetArrayLength() != 4) return null;
        for (int i = 0; i < 4; i++)
        {
            string? file = files[i].GetString();
            if (file is null || GD.Load<Texture2D>(packageDirectory.PathJoin(file)) is not { } texture) return null;
            material.SetShaderParameter(layers[i], texture);
        }
        material.SetShaderParameter("layer_enabled", Vector4Of(entry, "layerEnabled", Vector4.One));
        material.SetShaderParameter("layer_tile", Vector4Of(entry, "layerTile", Vector4.One));
        bool hasBase = SetTexture(material, "base_tex", entry, "base", packageDirectory);
        material.SetShaderParameter("use_base", hasBase);
        material.SetShaderParameter("replace_base", !hasBase || Bool(entry, "replaceBase", true));
        material.SetShaderParameter("use_normal", SetTexture(material, "detail_normal", entry, "normal", packageDirectory));
        material.SetShaderParameter("detail_mean", Number(entry, "detailMean", .5f));
        material.SetShaderParameter("detail_strength", Number(entry, "detailStrength", .8f));
        material.SetShaderParameter("roughness_base", Number(entry, "roughness", .9f));
        material.SetShaderParameter("fresnel_c", Number(entry, "fresnelC", 0f));
        material.SetShaderParameter("fresnel_exp", Number(entry, "fresnelExp", 6f));
        return material;
    }

    private static bool SetTexture(ShaderMaterial material, string parameter, JsonElement entry, string key, string directory)
    {
        if (!entry.TryGetProperty(key, out JsonElement value) || value.ValueKind != JsonValueKind.String) return false;
        if (GD.Load<Texture2D>(directory.PathJoin(value.GetString()!)) is not { } texture) return false;
        material.SetShaderParameter(parameter, texture);
        return true;
    }

    private static float Number(JsonElement entry, string key, float fallback) =>
        entry.TryGetProperty(key, out JsonElement value) && value.TryGetSingle(out float number) ? number : fallback;

    private static bool Bool(JsonElement entry, string key, bool fallback) =>
        entry.TryGetProperty(key, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean() : fallback;

    private static Vector4 Vector4Of(JsonElement entry, string key, Vector4 fallback) =>
        entry.TryGetProperty(key, out JsonElement value) && value.GetArrayLength() == 4
            ? new Vector4(value[0].GetSingle(), value[1].GetSingle(), value[2].GetSingle(), value[3].GetSingle())
            : fallback;

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node nested in Descendants(child)) yield return nested;
        }
    }
}
