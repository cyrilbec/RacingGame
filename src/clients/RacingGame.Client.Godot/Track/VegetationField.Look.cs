using Godot;
using RacingGame.Client.Godot.Look;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

// Réglages d'aspect et de coût des arbres propres à un circuit : alphaFloor vient de la description (Values), vegetation.haut vient de la description aussi.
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

    // Matrice de couleur du feuillage (vegetation.foliage) : feuilles des matériaux d'essence et imposteurs ; identité sans matrice publiée.
    private void SetFoliageTone(ColorMatrix? matrix)
    {
        Basis tone = StageMaterials.ToneBasis(matrix);
        foreach (Group group in _groups)
        foreach (Mesh mesh in group.Model.Meshes)
        {
            if (mesh is QuadMesh quad) ((ShaderMaterial)quad.Material).SetShaderParameter("color_tone", tone);
            else
                for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                    (mesh.SurfaceGetMaterial(s) as ShaderMaterial)?.SetShaderParameter("color_tone", tone);
        }
    }

    private int _seasonVersion = -1;

    /// <summary>Couleur et plancher d'alpha du feuillage, réglés à chaud ; les variantes nues les recopient à la prochaine image.</summary>
    internal void Relook(VegetationLook? look)
    {
        SetAlphaFloor(look?.AlphaCutoffFloor ?? 0f);
        SetFoliageTone(look?.Foliage);
        _seasonVersion = -1;
    }

    /// <summary>
    /// Saisons (plan 91) : pose sur chaque matériau d'essence les facteurs de <see cref="SeasonLook"/> (mode 0 : neutres, rendu d'origine) et
    /// choisit la variante nue des essences dont le feuillage est sous 0,1. Variante nue absente : la variante feuillue reste, ses cartes tombent au shader.
    /// </summary>
    private void ApplySeason()
    {
        _seasonVersion = SeasonLook.Version;
        foreach (ShaderMaterial material in MaterialCache.Values)
        {
            string key = material.ResourceName;
            int slash = key.IndexOf('/');
            string name = slash < 0 ? "" : key[(slash + 1)..];
            SetSeasonUniforms(material, slash < 0 ? key : key[..slash], name != "Bark" && name != "Moss");
        }
        foreach (Group group in _groups)
        {
            string species = group.Model.Species;
            speciesRanks.TryGetValue(species, out int rank);
            bool wantBare = SeasonLook.On && speciesRanks.ContainsKey(species) && SeasonLook.Leaf(rank) < 0.1f;
            if (wantBare) LoadBare(group);
            bool showBare = wantBare && group.Bare.Model is not null;
            if (showBare != group.Bare.Shown)
            {
                Model shown = showBare ? group.Bare.Model! : group.Model;
                for (int level = 0; level < Levels; level++) group.Nodes[level].Multimesh.Mesh = shown.Meshes[level];
                group.Shadow.Multimesh.Mesh = shown.Meshes[ShadowProxyLevel];
                group.Bare.Shown = showBare;
            }
            foreach (Model? model in new Model?[] { group.Model, group.Bare.Model })
                if (model?.Meshes[Impostor] is QuadMesh { Material: ShaderMaterial quad }) SetSeasonUniforms(quad, species, true);
        }
    }

    /// <summary>Charge la variante nue d'un groupe, une seule fois par modèle (<see cref="BareState.Tried"/>) ; absente, la variante feuillue reste.</summary>
    private static void LoadBare(Group group)
    {
        if (group.Bare.Tried) return;
        group.Bare.Tried = true;
        group.Bare.Model = LoadModel(Library, group.Model.Species, group.Variant, bare: true);
        if (group.Bare.Model?.Meshes[Impostor] is QuadMesh { Material: ShaderMaterial bareQuad } && group.Model.Meshes[Impostor] is QuadMesh { Material: ShaderMaterial leafyQuad })
        {
            bareQuad.SetShaderParameter("alpha_floor", leafyQuad.GetShaderParameter("alpha_floor"));
            bareQuad.SetShaderParameter("color_tone", leafyQuad.GetShaderParameter("color_tone"));
        }
    }

    /// <summary>
    /// Charge au chargement du circuit les variantes nues des essences saisonnières (celles qui ont un rang dans species.json) : un changement de saison
    /// en course ne lit plus de modèle ni de texture. Une variante nue absente du disque reste sans effet.
    /// </summary>
    private void PreloadBare()
    {
        foreach (Group group in _groups)
            if (speciesRanks.ContainsKey(group.Model.Species)) LoadBare(group);
    }

    private static void SetSeasonUniforms(ShaderMaterial material, string species, bool seasonal)
    {
        bool known = speciesRanks.TryGetValue(species, out int rank);
        bool on = seasonal && known && SeasonLook.On;
        material.SetShaderParameter("season_on", on);
        if (!on) return;
        float autumn = SeasonLook.Autumn(rank);
        Texture2D? palette = autumn > 0f ? SeasonLook.Palette(species) : null;
        material.SetShaderParameter("season_leaf", SeasonLook.Leaf(rank));
        material.SetShaderParameter("season_autumn", autumn);
        material.SetShaderParameter("season_flush", SeasonLook.SpringFlush(rank));
        // Floraison : poids Bloom ; atlas fleuri (season_bloom_tex, posé à la création du matériau) ou, à défaut (imposteurs compris), teinte bloomColor.
        float bloom = SeasonLook.Bloom(rank);
        material.SetShaderParameter("season_bloom", bloom);
        if (bloom > 0f && foliageBySpecies.TryGetValue(species, out Foliage flower) && flower.BloomColor is { } bloomColor)
            material.SetShaderParameter("season_bloom_color", bloomColor);
        material.SetShaderParameter("season_palette_on", palette is not null);
        if (palette is not null) material.SetShaderParameter("season_palette", palette);
    }

    /// <summary>Réglages <c>vegetation.haut</c> publiés par l'hôte, en préréglage Haut seul : fin des niveaux LOD0, LOD1 et LOD2 (m) et dernier niveau qui projette
    /// une ombre (0 à 2). Absents : réglages du préréglage.</summary>
    private void UseHighTuning(VegetationHighInfo? tuning)
    {
        if (RenderQualitySettings.Current != RenderQuality.Haut || tuning is null) return;
        if (tuning.LodMeters is { Count: 3 } meters) _distances = [meters[0], meters[1], meters[2], float.PositiveInfinity];
        if (tuning.ShadowLod is { } shadow) _shadowLod = shadow;
    }
}
