using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Familles hors route (béton, métal, pneus) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    private const string TrackSurfaceShaderPath = "res://Track/TrackSurface.gdshader";
    private const string TrackSurfaceTwoSidedShaderPath = "res://Track/TrackSurfaceTwoSided.gdshader";
    private static readonly Dictionary<SurfaceFamily, (Texture2D? Diffuse, Texture2D? Normal, Texture2D? Roughness)> familyTextures = [];

    private static (Texture2D? Diffuse, Texture2D? Normal, Texture2D? Roughness) FamilyTextures(SurfaceFamilies.Definition family)
    {
        if (familyTextures.TryGetValue(family.Family, out var loaded)) return loaded;
        (Texture2D?, Texture2D?, Texture2D?) textures = family.TextureDirectory is null ? (null, null, null) :
        (
            GD.Load<Texture2D>($"{family.TextureDirectory}{family.TextureId}_diff_2k.jpg"),
            GD.Load<Texture2D>($"{family.TextureDirectory}{family.TextureId}_nor_gl_2k.jpg"),
            GD.Load<Texture2D>($"{family.TextureDirectory}{family.TextureId}_rough_2k.jpg")
        );
        return familyTextures[family.Family] = textures;
    }

    /// <summary>
    /// Nœuds du rôle <c>HiddenNodes</c> de la description : masqués (visibilité coupée).
    /// Rôle vide : rien ne change. Retourne le nombre de nœuds masqués.
    /// </summary>
    internal static int ApplyHiddenNodes(Node3D visual, string packageDirectory, IReadOnlyList<string> nodes)
    {
        if (nodes.Count == 0) return 0;
        HashSet<string> match = SurfaceFamilies.NodeNames(nodes);
        int hidden = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (!match.Contains(instance.Name.ToString()) || !instance.Visible) continue;
            instance.Visible = false;
            hidden++;
        }
        GD.Print($"MASQUES {packageDirectory.TrimEnd('/').GetFile()} noeuds={hidden}");
        return hidden;
    }

    /// <summary>
    /// Drapeaux du GLB (nœuds du rôle <c>FlagNodes</c> de la description), statiques à l'import :
    /// animés par le shader de <see cref="TracksideFlag"/> (<see cref="TracksideFlag.Animate"/>). Rôle vide : rien ne change.
    /// Retourne le nombre de nœuds animés.
    /// </summary>
    internal static int ApplyFlags(Node3D visual, string packageDirectory, IReadOnlyList<string> nodes)
    {
        if (nodes.Count == 0) return 0;
        HashSet<string> match = SurfaceFamilies.NodeNames(nodes);
        int animated = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (!match.Contains(instance.Name.ToString())) continue;
            Transform3D parentToVisual = Transform3D.Identity;
            for (Node? parent = instance.GetParent(); parent is not null && parent != visual; parent = parent.GetParent())
                if (parent is Node3D node) parentToVisual = node.Transform * parentToVisual;
            if (TracksideFlag.Animate(instance, parentToVisual)) animated++;
        }
        GD.Print($"DRAPEAUX {packageDirectory.TrimEnd('/').GetFile()} noeuds={animated}");
        return animated;
    }

    /// <summary>
    /// Matériaux à transparence mélangée (<c>Alpha</c>, <c>AlphaDepthPrePass</c>) du rôle <c>Opaque</c> de la description :
    /// passés opaques, en place. Rôle vide : rien ne change. À appeler avant les autres passes,
    /// qui ne traitent que les matériaux opaques. Retourne le nombre de matériaux rendus opaques.
    /// </summary>
    internal static int ApplyOpaque(Node3D visual, string packageDirectory, IReadOnlyList<string> opaque)
    {
        if (opaque.Count == 0) return 0;
        HashSet<string> match = [.. opaque];
        HashSet<BaseMaterial3D> converted = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Alpha or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass } material
                    || !match.Contains(material.ResourceName) || !converted.Add(material)) continue;
                material.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
                material.AlbedoColor = material.AlbedoColor with { A = 1f };
            }
        }
        string stage = packageDirectory.TrimEnd('/').GetFile();
        GD.Print($"OPAQUES {stage} materiaux={converted.Count}");
        return converted.Count;
    }

    /// <summary>
    /// Familles hors route (description du circuit) : les matériaux opaques du GLB reconnus à leur nom (béton, métal,
    /// pneus) passent à TrackSurface.gdshader (détail biplanaire, pluie). Sans <see cref="RenderFeature.SurfaceFamilies"/> ou
    /// sans fichier, rien ne change. À appeler après <see cref="ApplyRoad"/>. Journal : <c>FAMILLES id beton=n metal=n pneus=n</c>.
    /// </summary>
    internal static int ApplyFamilies(Node3D visual, string packageDirectory, IReadOnlyDictionary<string, int> families, StageRolesInfo roles, StageValuesInfo values)
    {
        // Valeur familiesMinQuality du circuit : toutes les familles dès ce préréglage (défaut : Ultra seul).
        bool all = RenderQualitySettings.Has(RenderFeature.SurfaceFamilies)
            || (values.FamiliesMinQuality == "Haut" && RenderQualitySettings.Current >= RenderQuality.Haut);
        // Grillages : actifs dès Haut (alpha net à toute distance), les autres familles seulement en Ultra.
        bool grillage = RenderQualitySettings.Current >= RenderQuality.Haut;
        if (!all && !grillage) return 0;
        Dictionary<string, SurfaceFamily> rules = families.ToDictionary(pair => pair.Key, pair => (SurfaceFamily)pair.Value);
        // Clé walls : les murs béton reconnus sont traités dès Haut, même sans les autres familles.
        WallLook? walls = grillage ? ReadWalls(packageDirectory, roles, values) : null;
        if (!all) foreach (string name in rules.Where(r => r.Value != SurfaceFamily.Grillage && !(walls is not null && r.Value == SurfaceFamily.Beton)).Select(r => r.Key).ToList())
            rules.Remove(name);
        if (rules.Count == 0) return 0;
        Shader fence = GD.Load<Shader>(GrillageShaderPath);
        Dictionary<Material, ShaderMaterial> fences = [];
        Shader oneSided = GD.Load<Shader>(TrackSurfaceShaderPath), twoSided = GD.Load<Shader>(TrackSurfaceTwoSidedShaderPath);
        Dictionary<(Material, SurfaceFamily), ShaderMaterial> converted = [];
        HashSet<string> streakNames = [.. roles.Streaks];
        float? streakStrength = streakNames.Count > 0 ? values.StreakStrength : null;
        int[] counts = new int[SurfaceFamilies.All.Length];
        HashSet<BaseMaterial3D> glass = [], paint = [];
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is BaseMaterial3D fenceSource && SurfaceFamilies.Classify(rules, fenceSource.ResourceName) == SurfaceFamily.Grillage)
                {
                    if (!fences.TryGetValue(fenceSource, out ShaderMaterial? fenceMaterial))
                        fences[fenceSource] = fenceMaterial = GrillageSurface(fence, fenceSource);
                    instance.SetSurfaceOverrideMaterial(surface, fenceMaterial);
                    counts[(int)SurfaceFamily.Grillage]++;
                    continue;
                }
                if (source is BaseMaterial3D glassSource && SurfaceFamilies.Classify(rules, glassSource.ResourceName) == SurfaceFamily.Vitrage)
                {
                    if (glass.Add(glassSource)) GlassSurface(glassSource);
                    counts[(int)SurfaceFamily.Vitrage]++;
                    continue;
                }
                if (source is BaseMaterial3D paintSource
                    && SurfaceFamilies.Classify(rules, paintSource.ResourceName) is { } painted and (SurfaceFamily.Vehicule or SurfaceFamily.Coque))
                {
                    if (paint.Add(paintSource)) PaintSurface(paintSource, SurfaceFamilies.Of(painted));
                    counts[(int)painted]++;
                    continue;
                }
                if (source is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } original
                    || SurfaceFamilies.Classify(rules, original.ResourceName) is not { } family) continue;
                bool wall = family == SurfaceFamily.Beton && walls?.Match.Contains(original.ResourceName) == true;
                if (!all && !wall) continue;
                if (!converted.TryGetValue((original, family), out ShaderMaterial? replacement))
                {
                    converted[(original, family)] = replacement = FamilySurface(
                        original.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? twoSided : oneSided, original, SurfaceFamilies.Of(family),
                        streakStrength is { } strength && streakNames.Contains(original.ResourceName) ? strength : 0f);
                    if (wall) ApplyWallLook(replacement, walls!);
                }
                instance.SetSurfaceOverrideMaterial(surface, replacement);
                counts[(int)family]++;
            }
        }
        if (walls is not null) SharpenPosters(visual, walls);
        string stage = packageDirectory.TrimEnd('/').GetFile();
        GD.Print($"FAMILLES {stage} beton={counts[(int)SurfaceFamily.Beton]} metal={counts[(int)SurfaceFamily.Metal]} pneus={counts[(int)SurfaceFamily.Pneus]} grillage={counts[(int)SurfaceFamily.Grillage]} tole={counts[(int)SurfaceFamily.Tole]} toile={counts[(int)SurfaceFamily.Toile]} crepi={counts[(int)SurfaceFamily.Crepi]} vitrage={counts[(int)SurfaceFamily.Vitrage]} vehicule={counts[(int)SurfaceFamily.Vehicule]} coque={counts[(int)SurfaceFamily.Coque]} materiaux={string.Join(',', fences.Keys.Select(m => m.ResourceName))}");
        return counts.Sum();
    }

    /// <summary>Vitrage : le matériau du GLB (opaque ou mélangé) devient lisse et spéculaire, il reflète les sondes et le ciel. Alpha conservé.</summary>
    private static void GlassSurface(BaseMaterial3D material)
    {
        material.Roughness = SurfaceFamilies.Of(SurfaceFamily.Vitrage).RoughnessCurve.X;
        material.MetallicSpecular = 1f;
        material.Metallic = 0f;
        material.RoughnessTexture = null;
    }

    /// <summary>Véhicules du paddock et coques : l'albédo du GLB (cuit avec l'ombre ambiante pour les véhicules, moyenne 20-50/255) est relevé de la force de la famille, la peinture devient brillante et reflète les sondes.</summary>
    private static void PaintSurface(BaseMaterial3D material, SurfaceFamilies.Definition family)
    {
        material.AlbedoColor = new Color(material.AlbedoColor.R * family.Strength, material.AlbedoColor.G * family.Strength, material.AlbedoColor.B * family.Strength, material.AlbedoColor.A);
        material.Roughness = family.RoughnessCurve.X;
        material.MetallicSpecular = 0.8f;
        material.Metallic = 0f;
        material.RoughnessTexture = null;
    }

    private const string GrillageShaderPath = "res://Track/Grillage.gdshader";

    private static ShaderMaterial GrillageSurface(Shader shader, BaseMaterial3D original)
    {
        ShaderMaterial material = new() { Shader = shader, ResourceName = original.ResourceName };
        if (original.AlbedoTexture is { } albedo) material.SetShaderParameter("albedo_tex", albedo);
        material.SetShaderParameter("albedo_color", original.AlbedoColor);
        material.SetShaderParameter("uv1_scale", original.Uv1Scale);
        material.SetShaderParameter("uv1_offset", original.Uv1Offset);
        material.SetShaderParameter("use_vertex_color", original.VertexColorUseAsAlbedo);
        material.SetShaderParameter("use_alpha", original.Transparency != BaseMaterial3D.TransparencyEnum.Disabled);
        material.SetShaderParameter("roughness_value", original.Roughness);
        material.SetShaderParameter("metallic_value", original.Metallic);
        material.SetShaderParameter("specular_value", original.MetallicSpecular);
        return material;
    }

    private static ShaderMaterial FamilySurface(Shader shader, BaseMaterial3D original, SurfaceFamilies.Definition family, float streak)
    {
        ShaderMaterial material = new() { Shader = shader, ResourceName = original.ResourceName };
        if (original.AlbedoTexture is { } albedo) material.SetShaderParameter("albedo_tex", albedo);
        material.SetShaderParameter("albedo_color", original.AlbedoColor);
        material.SetShaderParameter("uv1_scale", original.Uv1Scale);
        material.SetShaderParameter("uv1_offset", original.Uv1Offset);
        bool normal = original.NormalEnabled && original.NormalTexture is not null;
        material.SetShaderParameter("use_normal", normal);
        if (normal)
        {
            material.SetShaderParameter("normal_tex", original.NormalTexture!);
            material.SetShaderParameter("normal_scale", original.NormalScale);
        }
        material.SetShaderParameter("metallic_value", original.Metallic);
        material.SetShaderParameter("specular_value", original.MetallicSpecular);
        material.SetShaderParameter("family", (int)family.Family);
        material.SetShaderParameter("family_tile", family.TileMeters);
        material.SetShaderParameter("family_strength", family.Strength);
        material.SetShaderParameter("family_porosity", family.Porosity);
        material.SetShaderParameter("family_streak", streak);
        material.SetShaderParameter("family_rough_curve", family.RoughnessCurve);
        (Texture2D? diffuse, Texture2D? normalMap, Texture2D? roughness) = FamilyTextures(family);
        if (diffuse is not null) material.SetShaderParameter("family_diff", diffuse);
        if (normalMap is not null) material.SetShaderParameter("family_nor", normalMap);
        if (roughness is not null) material.SetShaderParameter("family_rough", roughness);
        return material;
    }
}
