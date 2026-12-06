using System.Text.Json;
using Godot;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Route et vibreurs cuits (<c>road_materials.json</c>) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    public const string RoadMaterialsFileName = "road_materials.json";
    /// <summary>Métadonnée posée sur le décor quand <see cref="ApplyRoad"/> a reconnu des matériaux : la surcouche de repli devient inutile.</summary>
    public const string RoadStateMeta = "road_state_applied";
    private const string RoadSurfaceShaderPath = "res://Track/RoadSurface.gdshader";
    private const string RoadDecalShaderPath = "res://Track/RoadDecal.gdshader";
    private const string AsphaltDirectory = "res://assets/textures/asphalt/";
    private static Texture2D? asphaltDiffuse, asphaltNormal, asphaltRoughness;

    /// <summary>Textures du détail d'asphalte (Poly Haven asphalt_02, CC0), chargées une seule fois et posées en uniformes de matériau.</summary>
    private static void SetAsphaltTextures(ShaderMaterial material)
    {
        asphaltDiffuse ??= GD.Load<Texture2D>(AsphaltDirectory + "asphalt_02_diff_2k.jpg");
        asphaltNormal ??= GD.Load<Texture2D>(AsphaltDirectory + "asphalt_02_nor_gl_2k.jpg");
        asphaltRoughness ??= GD.Load<Texture2D>(AsphaltDirectory + "asphalt_02_rough_2k.jpg");
        material.SetShaderParameter("asphalt_diff", asphaltDiffuse);
        material.SetShaderParameter("asphalt_nor", asphaltNormal);
        material.SetShaderParameter("asphalt_rough", asphaltRoughness);
    }

    /// <summary>Noms des matériaux de route et de vibreur lus dans road_materials.json (cuisson UV2) et leur espèce.</summary>
    internal static Dictionary<string, bool> ReadRoadMaterials(string packageDirectory)
    {
        Dictionary<string, bool> kinds = [];
        string path = packageDirectory.PathJoin(RoadMaterialsFileName);
        if (!FileAccess.FileExists(path)) return kinds;
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        try
        {
            JsonElement root = JsonDocument.Parse(file.GetAsText()).RootElement;
            if (!root.TryGetProperty("materials", out JsonElement entries)) return kinds;
            foreach (JsonElement entry in entries.EnumerateArray())
            {
                string? name = entry.TryGetProperty("name", out JsonElement n) ? n.GetString() : null;
                string? kind = entry.TryGetProperty("kind", out JsonElement k) ? k.GetString() : null;
                if (name is not null && kind is "road" or "kerb") kinds[name] = kind == "kerb";
            }
        }
        catch (JsonException ex) { GD.PushWarning($"{path} is unreadable: {ex.Message}"); }
        return kinds;
    }

    /// <summary>
    /// Route et vibreurs cuits (<c>road_materials.json</c>) : les matériaux AcMultilayer reçoivent <c>road_state</c>, les matériaux opaques du GLB
    /// passent à RoadSurface.gdshader, les décalques (alpha à prépasse de profondeur : bords, dégagements, joints) à RoadDecal.gdshader
    /// (eau seulement) ; tous appliquent alors l'état de route. La clé <c>road</c> de <c>materials_look.json</c> ajoute des
    /// matériaux en dur que la cuisson n'a pas classés. À appeler après <see cref="ApplyGrass"/>.
    /// Retourne le nombre de surfaces reconnues ; 0 (fichier absent, aucun matériau reconnu) laisse la surcouche <see cref="RubberOverlay"/>.
    /// </summary>
    internal static int ApplyRoad(Node3D visual, string packageDirectory)
    {
        Dictionary<string, bool> kinds = ReadRoadMaterials(packageDirectory);
        if (kinds.Count == 0) return 0;
        System.Text.RegularExpressions.Regex? added = SurfaceFamilies.ReadRoad(packageDirectory);
        Shader shader = GD.Load<Shader>(RoadSurfaceShaderPath);
        Dictionary<string, JsonElement> roadLook = ReadRoadLook(packageDirectory);
        Shader? decalShader = null;
        Dictionary<Material, ShaderMaterial> converted = [];
        int recognised = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is null || !kinds.TryGetValue(source.ResourceName, out bool kerb) && added?.IsMatch(source.ResourceName) != true) continue;
                if (source is ShaderMaterial multilayer && multilayer.Shader?.ResourcePath == MultilayerShaderPath)
                {
                    // Sol teinté (herbe, terre : mode replace) : jamais route, même proche de l'axe (ac_ml_26 de Sebring,
                    // herbe des bas-côtés classée route par la cuisson) ; il garde l'humidité hors piste, sans flaques.
                    if (multilayer.GetShaderParameter("replace_base").AsBool()) continue;
                    multilayer.SetShaderParameter("road_state", true);
                    multilayer.SetShaderParameter("road_kind", kerb ? 1f : 0f);
                    SetAsphaltTextures(multilayer);
                    recognised++;
                }
                else if (source is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original)
                {
                    if (!converted.TryGetValue(original, out ShaderMaterial? road))
                        converted[original] = road = RoadSurface(shader, original, kerb, roadLook);
                    instance.SetSurfaceOverrideMaterial(surface, road);
                    recognised++;
                }
                else if (source is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass } decal)
                {
                    if (!converted.TryGetValue(decal, out ShaderMaterial? road))
                        converted[decal] = road = RoadDecal(decalShader ??= GD.Load<Shader>(RoadDecalShaderPath), decal, kerb);
                    instance.SetSurfaceOverrideMaterial(surface, road);
                    recognised++;
                }
            }
        }
        return recognised;
    }

    /// <summary>Clé facultative <c>roadLook</c> de <c>materials_look.json</c> : par nom de matériau opaque de route, <c>albedo</c> (facteur
    /// sur la teinte, 0,3 à 1,5) et <c>roughness</c> (rugosité minimale, 0 à 1 : surface non vernie à contre-jour). Absente : rien ne change.</summary>
    private static Dictionary<string, JsonElement> ReadRoadLook(string packageDirectory)
    {
        string path = packageDirectory.PathJoin(SurfaceFamilies.FileName);
        if (!FileAccess.FileExists(path)) return [];
        try
        {
            using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            using JsonDocument document = JsonDocument.Parse(file.GetAsText());
            return document.RootElement.TryGetProperty("roadLook", out JsonElement entries)
                ? entries.EnumerateObject().ToDictionary(e => e.Name, e => e.Value.Clone()) : [];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            GD.PushWarning($"{path}: roadLook is unreadable: {ex.Message}");
            return [];
        }
    }

    private static ShaderMaterial RoadSurface(Shader shader, BaseMaterial3D original, bool kerb, Dictionary<string, JsonElement> roadLook)
    {
        ShaderMaterial road = new() { Shader = shader, ResourceName = original.ResourceName };
        if (original.AlbedoTexture is { } albedo) road.SetShaderParameter("albedo_tex", albedo);
        road.SetShaderParameter("albedo_color", original.AlbedoColor);
        float roughnessFloor = 0f;
        if (roadLook.TryGetValue(original.ResourceName, out JsonElement look))
        {
            float factor = Math.Clamp(Number(look, "albedo", 1f), .3f, 1.5f);
            Color tint = original.AlbedoColor;
            road.SetShaderParameter("albedo_color", new Color(tint.R * factor, tint.G * factor, tint.B * factor, tint.A));
            roughnessFloor = Math.Clamp(Number(look, "roughness", 0f), 0f, 1f);
        }
        road.SetShaderParameter("uv1_scale", original.Uv1Scale);
        road.SetShaderParameter("uv1_offset", original.Uv1Offset);
        bool normal = original.NormalEnabled && original.NormalTexture is not null;
        road.SetShaderParameter("use_normal", normal);
        if (normal)
        {
            road.SetShaderParameter("normal_tex", original.NormalTexture!);
            road.SetShaderParameter("normal_scale", original.NormalScale);
        }
        bool roughnessTexture = original.RoughnessTexture is not null;
        road.SetShaderParameter("use_roughness_tex", roughnessTexture);
        if (roughnessTexture) road.SetShaderParameter("roughness_tex", original.RoughnessTexture!);
        road.SetShaderParameter("roughness_value", Math.Max(original.Roughness, roughnessFloor));
        road.SetShaderParameter("metallic_value", original.Metallic);
        road.SetShaderParameter("road_kind", kerb ? 1f : 0f);
        SetAsphaltTextures(road);
        return road;
    }

    /// <summary>Décalque de route (alpha à prépasse de profondeur) : RoadDecal.gdshader, pour qu'il reçoive l'eau de la route qu'il recouvre.</summary>
    private static ShaderMaterial RoadDecal(Shader shader, BaseMaterial3D original, bool kerb)
    {
        ShaderMaterial decal = new() { Shader = shader, ResourceName = original.ResourceName, RenderPriority = original.RenderPriority };
        if (original.AlbedoTexture is { } albedo) decal.SetShaderParameter("albedo_tex", albedo);
        decal.SetShaderParameter("albedo_color", original.AlbedoColor);
        decal.SetShaderParameter("uv1_scale", original.Uv1Scale);
        decal.SetShaderParameter("uv1_offset", original.Uv1Offset);
        decal.SetShaderParameter("roughness_value", original.Roughness);
        decal.SetShaderParameter("metallic_value", original.Metallic);
        decal.SetShaderParameter("road_kind", kerb ? 1f : 0f);
        return decal;
    }
}
