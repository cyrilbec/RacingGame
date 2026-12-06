using Godot;
using System.Text.RegularExpressions;

namespace RacingGame.Client.Godot.Track;

/// <summary>Feuillage animé de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    private const string FoliageShaderPath = "res://Track/Foliage.gdshader";
    private const string FoliageTwoSidedShaderPath = "res://Track/FoliageTwoSided.gdshader";

    private static readonly Regex FoliageName = new("tree|leaf|leaves|foliage|bush|hedge|arbre|pine|palm|oak|veg", RegexOptions.IgnoreCase);
    // Grillages et clôtures reconnus par erreur par FoliageName : à compléter au besoin (aucun à ce jour).
    private static readonly Regex FoliageExcluded = new("fence|wire|grill|mesh|barrier", RegexOptions.IgnoreCase);

    private static readonly BaseMaterial3D.TransparencyEnum[] FoliageTransparencies =
    [
        BaseMaterial3D.TransparencyEnum.AlphaHash, BaseMaterial3D.TransparencyEnum.AlphaScissor,
        // Les plans d'arbres en BLEND dans le GLB (Imola) sont importés en pré-passe de profondeur.
        BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass, BaseMaterial3D.TransparencyEnum.Alpha
    ];

    /// <summary>
    /// Arbres en plans d'AC : les <c>BaseMaterial3D</c> à alpha (haché, scissor, mélangé) dont le nom est celui d'un feuillage
    /// passent à Foliage.gdshader (alpha haché, lumière traversante, vent des nuages). À appeler après
    /// <see cref="ApplyAlphaHash"/>. Sans <see cref="RenderFeature.WindTrees"/>, rien ne change.
    /// Journal : <c>FEUILLAGE id surfaces=n materiaux=noms</c>. Retourne le nombre de surfaces converties.
    /// </summary>
    internal static int ApplyFoliage(Node3D visual, string packageDirectory)
    {
        if (!RenderQualitySettings.Has(RenderFeature.WindTrees)) return 0;
        Shader oneSided = GD.Load<Shader>(FoliageShaderPath), twoSided = GD.Load<Shader>(FoliageTwoSidedShaderPath);
        Dictionary<(BaseMaterial3D, int), ShaderMaterial> converted = [];
        Dictionary<string, ArrayMesh> anchored = [];
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        int surfaces = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            Dictionary<int, BaseMaterial3D> selected = [];
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? source = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (source is not BaseMaterial3D material || Array.IndexOf(FoliageTransparencies, material.Transparency) < 0
                    || material.AlbedoTexture is null
                    || !FoliageName.IsMatch(material.ResourceName) || FoliageExcluded.IsMatch(material.ResourceName)) continue;
                selected[surface] = material;
            }
            if (selected.Count == 0) continue;
            string key = $"{mesh.GetInstanceId()}:{string.Join(',', selected.Keys)}";
            if (!anchored.TryGetValue(key, out ArrayMesh? rebuilt))
                anchored[key] = rebuilt = AnchoredMesh(mesh, selected.Keys);
            instance.Mesh = rebuilt;
            foreach ((int surface, BaseMaterial3D material) in selected)
            {
                int slot = FoliageSlots[rebuilt][surface];
                if (!converted.TryGetValue((material, slot), out ShaderMaterial? foliage))
                    converted[(material, slot)] = foliage = FoliageSurface(material.CullMode == BaseMaterial3D.CullModeEnum.Disabled ? twoSided : oneSided, material, slot);
                instance.SetSurfaceOverrideMaterial(surface, foliage);
                surfaces++;
            }
        }
        FoliageSlots.Clear();
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        string stage = packageDirectory.TrimEnd('/').GetFile();
        GD.Print($"FEUILLAGE {stage} surfaces={surfaces} materiaux={string.Join(',', converted.Keys.Select(m => m.Item1.ResourceName).Distinct())} ancrage_ms={ms:F1}");
        return surfaces;
    }

    private static ShaderMaterial FoliageSurface(Shader shader, BaseMaterial3D original, int slot)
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
            material.SetShaderParameter("normal_tex", original.NormalTexture!);
            material.SetShaderParameter("normal_scale", original.NormalScale);
        }
        material.SetShaderParameter("use_vertex_color", original.VertexColorUseAsAlbedo);
        material.SetShaderParameter("roughness_value", original.Roughness);
        material.SetShaderParameter("metallic_value", original.Metallic);
        material.SetShaderParameter("specular_value", original.MetallicSpecular);
        material.SetShaderParameter("anchor_slot", slot);
        material.SetShaderParameter("wake_on", RenderQualitySettings.Has(RenderFeature.WindWake));
        return material;
    }
}
