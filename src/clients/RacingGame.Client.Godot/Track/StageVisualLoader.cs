using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

internal static class StageVisualLoader
{
    /// <summary>
    /// Scène visuelle seule : les données de la spéciale viennent de l'hôte (<paramref name="visualModel"/> : <see cref="StageSceneInfo.VisualModel"/>).
    /// L'herbe en brins demande la partie (<paramref name="session"/>) : ses tirages et sa carte des bas-côtés en viennent.
    /// </summary>
    public static Node3D Load(string id, string visualModel, StageSceneInfo? description = null, IGameSession? session = null)
    {
        // Une scène hors du paquet de la spéciale est partagée (« assets/ ») : ni matériaux ni champs propres à la spéciale.
        string packageDirectory = $"stages/{id}";
        bool shared = !visualModel.StartsWith(packageDirectory + "/", StringComparison.Ordinal);
        string visualPath = GodotContentStore.ResPath(visualModel);
        if (ResourceLoader.Load<PackedScene>(visualPath) is not { } scene || !scene.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate stage scene '{visualPath}'.");
        Node? instance = scene.Instantiate();
        if (instance is Node3D visual)
        {
            // Aspect (vocabulaire générique), rôles et valeurs de la description de l'hôte ; sans description (vérificateurs), rien de publié.
            StageRolesInfo roles = description?.Roles ?? new();
            StageValuesInfo values = description?.Values ?? new();
            Host.StageLook look = description?.Look ?? new();
            if (!shared)
            {
                string package = GodotContentStore.ResPath(packageDirectory);
                // Avant tout remplacement de matériau : le décor se reconnaît aux noms d'origine, hors route, sol et herbe.
                HashSet<string> ground = [.. (description?.RoadMaterials ?? []).Select(m => m.Material), .. roles.Road,
                    .. description?.SoilMaterials ?? [], .. description?.GrassMaterials ?? [], .. (description?.MultilayerMaterials ?? []).Select(m => m.Material)];
                StageMaterials.ApplyScenery(visual, package, ground, RenderQualitySettings.SceneryLodBias, RenderQualitySettings.SceneryDistance);
                StageMaterials.MarkSmallScenery(visual, package, ground);
                StageMaterials.Apply(visual, package, values.Multilayer, description?.MultilayerMaterials ?? []);
                StageMaterials.ApplyOverrides(visual, package, look.Materials);
                StageMaterials.SurfaceLayers layers = StageMaterials.ReadLayers(look.Layers);
                StageMaterials.ApplyHiddenNodes(visual, package, roles.HiddenNodes);
                StageMaterials.LowerTyreMarkLayer(visual);
                StageMaterials.ApplySoil(visual, description?.SoilMaterials ?? []);
                if (description is not null && session is not null) StageMaterials.ApplyGrass(session, visual, package, description.Grass, description.GrassMaterials, description.RoadMaterials, roles.SoilLook, look.Ground, layers, look.Vegetation?.Grass);
                if (StageMaterials.ApplyRoad(visual, description?.RoadMaterials ?? [], roles.Road, layers.RoadTone) > 0)
                    visual.SetMeta(StageMaterials.RoadStateMeta, true);
                StageMaterials.ApplySlabLook(visual, layers.SlabTint);
                if (description is not null) StageMaterials.ApplyFamilies(visual, package, description.SurfaceFamilies, layers, description.WallGround);
                StageMaterials.ApplyAlphaHash(visual);
                StageMaterials.ApplyFoliage(visual, package, description?.FoliageMaterials ?? [], look.Vegetation?.Foliage);
                StageMaterials.ApplyNodeBehaviors(visual, package, look.Nodes);
                StageMaterials.ApplyWater(visual, package, look.Water);
                if (description is not null)
                {
                    VegetationField.TryAttach(visual, package, description);
                    TracksideField.TryAttach(visual, package, description.Trackside, description.TracksideModels,
                        session?.Info.TracksideObjects ?? []);
                    RoadRibbons.TryAttach(visual, package, description.Ribbons);
                }
            }
            StageLook.Load(description, shared);
            StageMaterials.ApplyAnisotropicFiltering(visual);
            FarHeightField.Current = !shared && RenderQualitySettings.Has(RenderFeature.FarShadows)
                ? FarHeightField.Load(GodotContentStore.ResPath(packageDirectory)) : null;
            StageMaterials.MarkGround(visual);
            WorldEnvironmentBuilder.AddUnderpasses(visual, shared ? null : GodotContentStore.ResPath(packageDirectory),
                description?.Underpasses ?? [], look.Materials, look.Lights);
            if (!shared) StageMaterials.AttachFountain(visual, GodotContentStore.ResPath(packageDirectory), look.Emitters);
            // En dernier : les matériaux et les surfaces masquées sont définitifs.
            if (RenderQualitySettings.OcclusionCulling) StageOccluders.Attach(visual);
            return visual;
        }
        instance?.Free();
        throw new InvalidDataException($"Stage scene '{visualPath}' requires a Node3D root.");
    }
}
