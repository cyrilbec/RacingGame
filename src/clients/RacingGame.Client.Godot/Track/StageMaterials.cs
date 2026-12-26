using System.Text.Json;
using Godot;
using RacingGame.Host;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Remplace, après le chargement du GLB d'un circuit, les matériaux multicouches publiés par l'hôte (<see cref="MultilayerMaterialInfo"/>)
/// par les shaders Godot qui reproduisent ceux d'Assetto Corsa. Sans entrée, ou pour un matériau inconnu, le matériau PBR du GLB reste en place.
/// </summary>
internal static partial class StageMaterials
{
    private const string MultilayerShaderPath = "res://Track/AcMultilayer.gdshader";

    /// <summary>Hauteur (m) dont la couche de traces de pneus d'un GLB flotte au-dessus de l'asphalte (mesurée : 0,40 à 0,51 m, médiane 0,45).</summary>
    internal const float TyreMarkLayerLowerMeters = 0.43f;

    private const string TyreMarkMaterialPrefix = "tyres_add2";

    /// <summary>
    /// Un GLB peut contenir une couche transparente de traces de pneus (matériau <c>tyres_add2</c>) posée environ 45 cm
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

    public static int Apply(Node3D visual, string packageDirectory, IReadOnlyList<MaterialTuningInfo> multilayer, IReadOnlyList<MultilayerMaterialInfo> entries)
    {
        if (entries.Count == 0) return 0;
        Dictionary<string, ShaderMaterial> materials = Read(entries, packageDirectory, multilayer);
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

    /// <summary>Calque de rendu de la piste : seul calque lu par le champ de hauteur où retombent les projections (pas la voiture).</summary>
    internal const uint GroundLayer = 1u << 12;

    private const string SoilShaderPath = "res://Track/SoilGround.gdshader";

    /// <summary>
    /// Passe en filtrage anisotrope les matériaux standard du décor filtrés avec mipmaps : l'import glTF n'en pose pas, si
    /// bien que le niveau du projet (rendering/textures/default_filters/anisotropic_filtering_level) ne s'y appliquait pas
    /// et que la route s'estompait en angle rasant. Les shaders du projet déclarent déjà leur filtre. Retourne le nombre de
    /// matériaux modifiés.
    /// </summary>
    internal static int ApplyAnisotropicFiltering(Node3D visual)
    {
        HashSet<BaseMaterial3D> seen = [];
        int changed = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                changed += Anisotropic(instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface), seen);
            changed += Anisotropic(instance.MaterialOverride, seen);
        }
        return changed;
    }

    private static int Anisotropic(Material? material, HashSet<BaseMaterial3D> seen)
    {
        int changed = 0;
        for (; material is BaseMaterial3D standard && seen.Add(standard); material = standard.NextPass)
        {
            BaseMaterial3D.TextureFilterEnum filter = standard.TextureFilter switch
            {
                BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps => BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                BaseMaterial3D.TextureFilterEnum.NearestWithMipmaps => BaseMaterial3D.TextureFilterEnum.NearestWithMipmapsAnisotropic,
                var unchanged => unchanged,
            };
            if (filter == standard.TextureFilter) continue;
            standard.TextureFilter = filter;
            changed++;
        }
        return changed;
    }

    /// <summary>Ajoute le calque <see cref="GroundLayer"/> à tous les maillages de la piste.</summary>
    internal static void MarkGround(Node3D visual)
    {
        foreach (VisualInstance3D instance in Descendants(visual).OfType<VisualInstance3D>()) instance.Layers |= GroundLayer;
    }

    /// <summary>
    /// Remplace les matériaux opaques de sable et de gravier (reconnus à leur nom) par SoilGround.gdshader : relief,
    /// grains et ornières, la texture d'origine gardant la teinte du circuit. Enregistre la teinte moyenne de chaque sol
    /// dans <see cref="SoilPalette"/> pour la couleur des projections. Retourne le nombre de surfaces remplacées.
    /// </summary>
    internal static int ApplySoil(Node3D visual, IReadOnlyList<string> soilMaterials)
    {
        SoilPalette.Clear();
        HashSet<string> soilNames = [.. soilMaterials];
        Shader shader = GD.Load<Shader>(SoilShaderPath);
        Dictionary<Material, ShaderMaterial> converted = [];
        int replaced = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original
                    || !soilNames.Contains(original.ResourceName)) continue;
                if (!converted.TryGetValue(original, out ShaderMaterial? soil))
                    converted[original] = soil = Soil(shader, original);
                instance.SetSurfaceOverrideMaterial(surface, soil);
                replaced++;
            }
        }
        return replaced;
    }

    private static ShaderMaterial Soil(Shader shader, BaseMaterial3D original, bool register = true)
    {
        bool sand = original.ResourceName.Contains("sand", StringComparison.OrdinalIgnoreCase)
            || original.ResourceName.Contains("sabbia", StringComparison.OrdinalIgnoreCase);
        ShaderMaterial soil = new() { Shader = shader, ResourceName = original.ResourceName };
        Texture2D? texture = original.AlbedoTexture;
        soil.SetShaderParameter("use_texture", texture is not null);
        if (texture is not null) soil.SetShaderParameter("albedo_tex", texture);
        Color tint = original.AlbedoColor;
        soil.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        soil.SetMeta(BaseTintMeta, new Vector3(tint.R, tint.G, tint.B));
        // Texture d'origine : grain de gravier (cailloux) ; sans texture : sable procédural (ondulations).
        soil.SetShaderParameter("ripple_amp", texture is null ? 0.005f : 0f);
        soil.SetShaderParameter("pebble_amp", texture is null ? 0f : DefaultPebbleMeters);
        if (register && texture is not null && MeanColor(texture) is { } mean)
            SoilPalette.Register(sand ? Host.HostSurfaceKind.Sand : Host.HostSurfaceKind.Gravel, mean * tint);
        return soil;
    }

    /// <summary>
    /// Grillages et feuillages (matériaux <c>AlphaScissor</c>) passent en <c>AlphaHash</c> : bords lissés par le
    /// TAA/FSR au lieu du crénelage du seuil. Sans effet si <see cref="RenderFeature.AlphaHash"/> est désactivé.
    /// À appeler après <see cref="ApplyGrass"/>. Retourne le nombre de matériaux convertis.
    /// </summary>
    internal static int ApplyAlphaHash(Node3D visual)
    {
        if (!RenderQualitySettings.Has(RenderFeature.AlphaHash)) return 0;
        HashSet<BaseMaterial3D> converted = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.AlphaScissor } material) continue;
                if (converted.Add(material))
                {
                    material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaHash;
                    material.AlphaHashScale = 1f;
                }
            }
        }
        return converted.Count;
    }

    internal static Dictionary<string, ShaderMaterial> Read(IReadOnlyList<MultilayerMaterialInfo> entries, string packageDirectory, IReadOnlyList<MaterialTuningInfo> multilayer)
    {
        Dictionary<string, ShaderMaterial> result = [];
        Shader shader = GD.Load<Shader>(MultilayerShaderPath);
        Dictionary<string, MaterialTuningInfo> overrides = multilayer.ToDictionary(t => t.Material);
        foreach (MultilayerMaterialInfo entry in entries)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(entry.EntryJson);
                if (Multilayer(shader, document.RootElement, packageDirectory) is not { } material) continue;
                material.ResourceName = entry.Material;
                if (overrides.TryGetValue(entry.Material, out MaterialTuningInfo? look)) Override(material, look);
                result[entry.Material] = material;
            }
            catch (JsonException ex)
            {
                GD.PushWarning($"Multilayer entry '{entry.Material}' is unreadable: {ex.Message}");
            }
        }
        return result;
    }

    /// <summary>Valeurs <c>Multilayer</c> de la description : par nom de matériau, <c>replaceBase</c>, <c>layerTile</c>,
    /// <c>detailStrength</c> ou <c>roughness</c> qui priment sur l'entrée multicouche. Absentes : rien ne change.</summary>
    private static void Override(ShaderMaterial material, MaterialTuningInfo look)
    {
        if (look.Values.TryGetValue("replaceBase", out float[]? replace)) material.SetShaderParameter("replace_base", replace[0] != 0f);
        if (look.Values.TryGetValue("layerTile", out float[]? tile)) material.SetShaderParameter("layer_tile", new Vector4(tile[0], tile[1], tile[2], tile[3]));
        if (look.Values.TryGetValue("detailStrength", out float[]? detail)) material.SetShaderParameter("detail_strength", detail[0]);
        if (look.Values.TryGetValue("roughness", out float[]? roughness)) material.SetShaderParameter("roughness_base", roughness[0]);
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
        bool hasBase = SetTexture(material, "base_tex", entry, "base", packageDirectory);
        material.SetShaderParameter("use_base", hasBase);
        material.SetShaderParameter("use_normal", SetTexture(material, "detail_normal", entry, "normal", packageDirectory));
        material.SetShaderParameter("detail_mean", Number(entry, "detailMean", .5f));
        material.SetShaderParameter("fresnel_c", Number(entry, "fresnelC", 0f));
        material.SetShaderParameter("fresnel_exp", Number(entry, "fresnelExp", 6f));
        MultilayerValues(material, entry, hasBase);
        return material;
    }

    /// <summary>Repose les valeurs d'origine d'un matériau déjà créé (<see cref="Relook"/>).</summary>
    private static void MultilayerValues(ShaderMaterial material, string entryJson)
    {
        using JsonDocument document = JsonDocument.Parse(entryJson);
        MultilayerValues(material, document.RootElement, material.GetShaderParameter("use_base").AsBool());
    }

    /// <summary>Valeurs d'origine d'un matériau multicouche que <see cref="Override"/> peut remplacer.</summary>
    private static void MultilayerValues(ShaderMaterial material, JsonElement entry, bool hasBase)
    {
        material.SetShaderParameter("layer_tile", Vector4Of(entry, "layerTile", Vector4.One));
        material.SetShaderParameter("replace_base", !hasBase || Bool(entry, "replaceBase", true));
        material.SetShaderParameter("detail_strength", Number(entry, "detailStrength", .8f));
        material.SetShaderParameter("roughness_base", Number(entry, "roughness", .9f));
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
