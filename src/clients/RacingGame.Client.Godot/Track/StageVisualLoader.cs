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
            // Rôles et valeurs de la description de l'hôte ; sans description (vérificateurs), rien de publié.
            StageRolesInfo roles = description?.Roles ?? new();
            StageValuesInfo values = description?.Values ?? new();
            if (!shared)
            {
                string package = GodotContentStore.ResPath(packageDirectory);
                StageMaterials.Apply(visual, package, values.Multilayer, description?.MultilayerMaterials ?? []);
                StageMaterials.ApplyOpaque(visual, package, roles.Opaque);
                StageMaterials.ApplyHiddenNodes(visual, package, roles.HiddenNodes);
                StageMaterials.LowerTyreMarkLayer(visual);
                StageMaterials.ApplySoil(visual, description?.SoilMaterials ?? []);
                if (description is not null && session is not null) StageMaterials.ApplyGrass(session, visual, package, description.Grass, description.GrassMaterials, description.RoadMaterials, roles, values);
                if (StageMaterials.ApplyRoad(visual, description?.RoadMaterials ?? [], roles.Road, values.RoadLook) > 0)
                    visual.SetMeta(StageMaterials.RoadStateMeta, true);
                StageMaterials.ApplySlabLook(visual, values.Slabs);
                if (description is not null) StageMaterials.ApplyFamilies(visual, package, description.SurfaceFamilies, roles, values);
                StageMaterials.ApplyAlphaHash(visual);
                StageMaterials.ApplyFoliage(visual, package, description?.FoliageMaterials ?? []);
                StageMaterials.ApplyFlags(visual, package, roles.FlagNodes);
                StageMaterials.ApplyWater(visual, package, roles.Water);
                StageMaterials.ApplyFullDetail(visual, package, roles.FullDetail);
                if (description is not null)
                {
                    VegetationField.TryAttach(visual, package, description);
                    TracksideField.TryAttach(visual, package, description.Trackside, description.TracksideModels);
                    RoadRibbons.TryAttach(visual, package, description.Ribbons);
                }
            }
            StageLook.Load(description, shared);
            StageMaterials.ApplyAnisotropicFiltering(visual);
            FarHeightField.Current = !shared && RenderQualitySettings.Has(RenderFeature.FarShadows)
                ? FarHeightField.Load(GodotContentStore.ResPath(packageDirectory)) : null;
            StageMaterials.MarkGround(visual);
            WorldEnvironmentBuilder.AddUnderpasses(visual, shared ? null : GodotContentStore.ResPath(packageDirectory),
                description?.Underpasses ?? [], roles.UnderpassCasters, values.Lights);
            if (!shared) StageMaterials.AttachFountain(visual, GodotContentStore.ResPath(packageDirectory), values.FountainJets);
            return visual;
        }
        instance?.Free();
        throw new InvalidDataException($"Stage scene '{visualPath}' requires a Node3D root.");
    }
}
