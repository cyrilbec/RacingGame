using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Vocabulaire générique de la description (<c>StageSceneInfo.Look</c>) : réglages glTF des matériaux et tri des calques de <see cref="StageMaterials"/>.</summary>
internal static partial class StageMaterials
{
    /// <summary>Calques de surface actifs au préréglage courant, par type puis par nom de matériau.</summary>
    internal sealed record SurfaceLayers
    {
        public Dictionary<string, SurfaceLayer> Streaks { get; } = [];
        public Dictionary<string, SurfaceLayer> SlabTint { get; } = [];
        public Dictionary<string, SurfaceLayer> WallBlocks { get; } = [];
        public Dictionary<string, SurfaceLayer> SoilDetail { get; } = [];
        public Dictionary<string, SurfaceLayer> RoadTone { get; } = [];
        /// <summary>Un calque issu des familles (coulures, murs) demande moins qu'Ultra : toutes les familles dès Haut.</summary>
        public bool FamiliesFromHigh { get; set; }
    }

    /// <summary>Matrice de couleur du contrat (lignes M00..M22) en uniforme <c>mat3</c> ; absente : identité. Aucune formule : les neuf nombres viennent de l'hôte.</summary>
    internal static Basis ToneBasis(ColorMatrix? matrix) => matrix is not { } m ? Basis.Identity
        : new Basis { Row0 = new Vector3(m.M00, m.M01, m.M02), Row1 = new Vector3(m.M10, m.M11, m.M12), Row2 = new Vector3(m.M20, m.M21, m.M22) };

    internal static SurfaceLayers ReadLayers(IReadOnlyList<SurfaceLayer> layers)
    {
        SurfaceLayers result = new();
        foreach (SurfaceLayer layer in layers)
        {
            Dictionary<string, SurfaceLayer>? target = null;
            switch (layer.Kind)
            {
                case SurfaceLayerKind.Streaks:
                    target = result.Streaks;
                    result.FamiliesFromHigh |= layer.MinQuality != HostRenderQuality.Ultra;
                    break;
                case SurfaceLayerKind.WallBlocks:
                    target = result.WallBlocks;
                    result.FamiliesFromHigh |= layer.MinQuality != HostRenderQuality.Ultra;
                    break;
                case SurfaceLayerKind.SlabTint:
                    target = result.SlabTint;
                    break;
                case SurfaceLayerKind.SoilDetail:
                    target = result.SoilDetail;
                    break;
                case SurfaceLayerKind.RoadTone:
                    target = result.RoadTone;
                    break;
            }
            if (target is null || (int)RenderQualitySettings.Current < (int)layer.MinQuality) continue;
            foreach (string name in layer.Match) target[name] = layer;
        }
        return result;
    }

    /// <summary>
    /// Réglages glTF de la description, posés en place sur les matériaux standard nommés. À appeler avant les autres passes, qui ne
    /// traitent que les matériaux opaques ; les ombres (<see cref="MaterialOverride.Shadows"/>) sont posées après elles par
    /// <see cref="WorldEnvironmentBuilder.AddUnderpasses"/>. Le mode opaque ne vise que les matériaux mélangés. Aucune entrée : rien ne
    /// change. Journal : <c>OPAQUES id materiaux=n</c>. Retourne le nombre de matériaux rendus opaques.
    /// </summary>
    internal static int ApplyOverrides(Node3D visual, string packageDirectory, IReadOnlyList<MaterialOverride> overrides)
    {
        if (overrides.Count == 0) return 0;
        Dictionary<string, List<MaterialOverride>> byName = [];
        foreach (MaterialOverride entry in overrides)
            foreach (string name in entry.Match)
            {
                if (!byName.TryGetValue(name, out List<MaterialOverride>? list)) byName[name] = list = [];
                list.Add(entry);
            }
        HashSet<BaseMaterial3D> seen = [];
        int opaque = 0;
        foreach (MeshInstance3D instance in Descendants(visual).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if ((instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface)) is not BaseMaterial3D material
                    || !byName.TryGetValue(material.ResourceName, out List<MaterialOverride>? entries) || !seen.Add(material)) continue;
                foreach (MaterialOverride entry in entries) opaque += Override(material, entry);
            }
        }
        if (overrides.Any(o => o.AlphaMode == GltfAlphaMode.Opaque))
            GD.Print($"OPAQUES {packageDirectory.TrimEnd('/').GetFile()} materiaux={opaque}");
        return opaque;
    }

    private static readonly StringName BaseRoughnessMeta = "rg_base_roughness", BaseSpecularMeta = "rg_base_specular", BaseMetallicMeta = "rg_base_metallic";

    /// <summary>Garde les valeurs du GLB avant le premier réglage : <see cref="Relook"/> en repart.</summary>
    private static void RememberBase(BaseMaterial3D material)
    {
        if (material.HasMeta(BaseRoughnessMeta)) return;
        material.SetMeta(BaseRoughnessMeta, material.Roughness);
        material.SetMeta(BaseSpecularMeta, material.MetallicSpecular);
        material.SetMeta(BaseMetallicMeta, material.Metallic);
    }

    private static int Override(BaseMaterial3D material, MaterialOverride entry)
    {
        RememberBase(material);
        int opaque = 0;
        if (entry.AlphaMode is { } mode)
            switch (mode)
            {
                case GltfAlphaMode.Opaque:
                    if (material.Transparency is not (BaseMaterial3D.TransparencyEnum.Alpha or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass)) break;
                    material.Transparency = BaseMaterial3D.TransparencyEnum.Disabled;
                    material.AlbedoColor = material.AlbedoColor with { A = 1f };
                    opaque = 1;
                    break;
                case GltfAlphaMode.Mask:
                    material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                    break;
                case GltfAlphaMode.Blend:
                    material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    break;
            }
        if (entry.AlphaCutoff is { } cutoff) material.AlphaScissorThreshold = cutoff;
        if (entry.RoughnessFactor is { } roughness) material.Roughness = roughness;
        if (entry.SpecularFactor is { } specular)
        {
            // glTF : facteur 1 = réflexion ordinaire (0,5 dans Godot). Sans spéculaire, pas de reflet métallique non plus.
            material.MetallicSpecular = 0.5f * specular;
            if (specular == 0f) material.Metallic = 0f;
        }
        // Avant les conversions en shaders du projet : elles recopient la couleur de base.
        if (entry.ColorFactor is { } factor) material.AlbedoColor = Tinted(material.AlbedoColor, factor.X, factor.Y, factor.Z);
        if (entry.DoubleSided is { } doubleSided)
            material.CullMode = doubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back;
        // Nette en vue rasante (affiches).
        if (entry.Anisotropic == true) material.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
        return opaque;
    }
}
