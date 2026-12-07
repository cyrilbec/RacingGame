using Godot;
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

    /// <summary>Réglages <c>vegetation.haut</c> publiés par l'hôte, en préréglage Haut seul : fin des niveaux LOD0, LOD1 et LOD2 (m) et dernier niveau qui projette
    /// une ombre (0 à 2). Absents : réglages du préréglage.</summary>
    private void UseHighTuning(VegetationHighInfo? tuning)
    {
        if (RenderQualitySettings.Current != RenderQuality.Haut || tuning is null) return;
        if (tuning.LodMeters is { Count: 3 } meters) _distances = [meters[0], meters[1], meters[2], float.PositiveInfinity];
        if (tuning.ShadowLod is { } shadow) _shadowLod = shadow;
    }
}
