using System.Text.Json;
using Godot;
using RacingGame.Host;
using FileAccess = global::Godot.FileAccess;

namespace RacingGame.Client.Godot.Track;

/// <summary>Route et vibreurs cuits (matériaux de route publiés par l'hôte) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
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

    /// <summary>Matériaux de route et de vibreur publiés par l'hôte (cuisson UV2) et leur espèce : vrai pour un vibreur.</summary>
    internal static Dictionary<string, bool> RoadKinds(IReadOnlyList<RoadMaterialInfo> baked) =>
        baked.Where(m => m.Kind is "road" or "kerb").ToDictionary(m => m.Material, m => m.Kind == "kerb");

    /// <summary>
    /// Route et vibreurs cuits (matériaux de route publiés par l'hôte) : les matériaux AcMultilayer reçoivent <c>road_state</c>, les matériaux opaques du GLB
    /// passent à RoadSurface.gdshader, les décalques (alpha à prépasse de profondeur : bords, dégagements, joints) à RoadDecal.gdshader
    /// (eau seulement) ; tous appliquent alors l'état de route. Le rôle <c>Road</c> de la description ajoute des
    /// matériaux en dur que la cuisson n'a pas classés. À appeler après <see cref="ApplyGrass"/>.
    /// Retourne le nombre de surfaces reconnues ; 0 (aucun matériau publié ou reconnu) laisse la surcouche <see cref="RubberOverlay"/>.
    /// </summary>
    internal static int ApplyRoad(Node3D visual, IReadOnlyList<RoadMaterialInfo> baked, IReadOnlyList<string> roadRole, IReadOnlyDictionary<string, SurfaceLayer> tones)
    {
        Dictionary<string, bool> kinds = RoadKinds(baked);
        if (kinds.Count == 0) return 0;
        HashSet<string> added = [.. roadRole];
        Shader shader = GD.Load<Shader>(RoadSurfaceShaderPath);
        // Calques RoadTone (déjà bornés par l'hôte) : matrice de couleur (identité par défaut) et rugosité minimale (0 par défaut).
        Dictionary<string, (Basis Tone, float Roughness)> roadLook = tones.ToDictionary(t => t.Key, t => (ToneBasis(t.Value.Color), t.Value.Roughness ?? 0f));
        Shader? decalShader = null;
        Dictionary<Material, ShaderMaterial> converted = [];
        int recognised = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                ApplyMultilayerTone(source, roadLook);
                if (source is null || !kinds.TryGetValue(source.ResourceName, out bool kerb) && !added.Contains(source.ResourceName)) continue;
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

    /// <summary>Calque RoadTone d'un matériau multicouche (<c>ac_ml_*</c>) : matrice de couleur du contrat, posée sur le shader sans autre traitement de la route.</summary>
    private static void ApplyMultilayerTone(Material? source, Dictionary<string, (Basis Tone, float Roughness)> roadLook)
    {
        if (source is ShaderMaterial multilayer && multilayer.Shader?.ResourcePath == MultilayerShaderPath && roadLook.TryGetValue(multilayer.ResourceName, out (Basis Tone, float Roughness) look))
            multilayer.SetShaderParameter("color_tone", look.Tone);
    }

    private static ShaderMaterial RoadSurface(Shader shader, BaseMaterial3D original, bool kerb, Dictionary<string, (Basis Tone, float Roughness)> roadLook)
    {
        ShaderMaterial road = new() { Shader = shader, ResourceName = original.ResourceName };
        if (original.AlbedoTexture is { } albedo) road.SetShaderParameter("albedo_tex", albedo);
        road.SetShaderParameter("albedo_color", original.AlbedoColor);
        float roughnessFloor = 0f;
        if (roadLook.TryGetValue(original.ResourceName, out (Basis Tone, float Roughness) look))
        {
            road.SetShaderParameter("color_tone", look.Tone);
            roughnessFloor = look.Roughness;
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
        road.SetMeta(BaseRoughnessMeta, original.Roughness);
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
