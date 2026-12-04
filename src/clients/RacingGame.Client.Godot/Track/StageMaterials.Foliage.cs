using Godot;
using System.Text.RegularExpressions;

namespace RacingGame.Client.Godot.Track;

/// <summary>Feuillage animé (plan 37, prompt 19) de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    private const string FoliageShaderPath = "res://Track/Foliage.gdshader";
    private const string FoliageTwoSidedShaderPath = "res://Track/FoliageTwoSided.gdshader";

    private static readonly Regex FoliageName = new("tree|leaf|leaves|foliage|bush|hedge|arbre|pine|palm|oak|veg", RegexOptions.IgnoreCase);
    // Grillages et clôtures reconnus par erreur par FoliageName : à compléter au besoin (aucun à ce jour).
    private static readonly Regex FoliageExcluded = new("fence|wire|grill|mesh|barrier", RegexOptions.IgnoreCase);

    /// <summary>
    /// Ancrage du balancement : l'examen des textures de feuillage (atlas Imola trees_new2 / it_pines, Sebring TREES_SEBRING_1 /
    /// TREEWALLS_56) montre que le bas de la texture n'est pas le pied de l'arbre (plusieurs arbres par atlas, bandes de forêt).
    /// Choix : pas d'ancrage par UV, frémissement seul (<c>anchor_mode</c> 0). Passer à 1 pour pondérer par 1 - UV.y.
    /// </summary>
    private const int FoliageAnchorMode = 0;

    private static readonly BaseMaterial3D.TransparencyEnum[] FoliageTransparencies =
    [
        BaseMaterial3D.TransparencyEnum.AlphaHash, BaseMaterial3D.TransparencyEnum.AlphaScissor,
        // Les plans d'arbres en BLEND dans le GLB (Imola) sont importés en pré-passe de profondeur.
        BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass, BaseMaterial3D.TransparencyEnum.Alpha
    ];

    /// <summary>
    /// Arbres en plans d'AC : les <c>BaseMaterial3D</c> à alpha (haché, scissor, mélangé) dont le nom est celui d'un feuillage
    /// passent à Foliage.gdshader (alpha haché, lumière traversante, vent des nuages). À appeler après
    /// <see cref="ApplyAlphaHash"/>. Sans <see cref="RenderFeature.FoliageWind"/>, rien ne change.
    /// Journal : <c>FEUILLAGE id surfaces=n materiaux=noms</c>. Retourne le nombre de surfaces converties.
    /// </summary>
    internal static int ApplyFoliage(Node3D visual, string packageDirectory)
    {
        if (!RenderQualitySettings.Has(RenderFeature.FoliageWind)) return 0;
        Shader oneSided = GD.Load<Shader>(FoliageShaderPath), twoSided = GD.Load<Shader>(FoliageTwoSidedShaderPath);
        Dictionary<BaseMaterial3D, ShaderMaterial> converted = [];
        int surfaces = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D material || Array.IndexOf(FoliageTransparencies, material.Transparency) < 0
                    || material.AlbedoTexture is null
                    || !FoliageName.IsMatch(material.ResourceName) || FoliageExcluded.IsMatch(material.ResourceName)) continue;
                if (!converted.TryGetValue(material, out ShaderMaterial? foliage))
                    converted[material] = foliage = FoliageSurface(material.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? twoSided : oneSided, material);
                instance.SetSurfaceOverrideMaterial(surface, foliage);
                surfaces++;
            }
        }
        string stage = packageDirectory.TrimEnd('/').GetFile();
        GD.Print($"FEUILLAGE {stage} surfaces={surfaces} materiaux={string.Join(',', converted.Keys.Select(m => m.ResourceName))}");
        return surfaces;
    }

    private static ShaderMaterial FoliageSurface(Shader shader, BaseMaterial3D original)
    {
        ShaderMaterial material = new() { Shader = shader, ResourceName = original.ResourceName };
        material.SetShaderParameter("albedo_tex", original.AlbedoTexture);
        material.SetShaderParameter("albedo_color", original.AlbedoColor);
        material.SetShaderParameter("uv1_scale", original.Uv1Scale);
        material.SetShaderParameter("uv1_offset", original.Uv1Offset);
        bool normal = original.NormalEnabled && original.NormalTexture is not null;
        material.SetShaderParameter("use_normal", normal);
        if (normal)
        {
            material.SetShaderParameter("normal_tex", original.NormalTexture);
            material.SetShaderParameter("normal_scale", original.NormalScale);
        }
        material.SetShaderParameter("use_vertex_color", original.VertexColorUseAsAlbedo);
        material.SetShaderParameter("roughness_value", original.Roughness);
        material.SetShaderParameter("metallic_value", original.Metallic);
        material.SetShaderParameter("specular_value", original.MetallicSpecular);
        material.SetShaderParameter("wind_dir", CloudField.WindDirection);
        material.SetShaderParameter("anchor_mode", FoliageAnchorMode);
        return material;
    }
}
