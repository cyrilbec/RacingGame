using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

internal static class StageCatalog
{
    internal readonly record struct Entry(string Id, string DisplayName, bool HasRubberMap);

    public static Entry[] Discover() =>
        ClientHost.Services.Catalog.Stages(GodotContentStore.Instance)
            .Select(entry => new Entry(entry.Id, entry.DisplayName, entry.HasRubberMap)).ToArray();

    /// <summary>Scène visuelle seule : les données de la spéciale viennent de l'hôte.</summary>
    public static Node3D LoadVisual(string id, StageSceneInfo? description = null)
    {
        StageVisualLocation location = ClientHost.Services.Catalog.StageVisual(GodotContentStore.Instance, id);
        string visualPath = GodotContentStore.ResPath(location.ScenePath);
        if (ResourceLoader.Load<PackedScene>(visualPath) is not { } scene || !scene.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate stage scene '{visualPath}'.");
        Node? instance = scene.Instantiate();
        if (instance is Node3D visual)
        {
            // Rôles et valeurs de la description de l'hôte ; sans description (vérificateurs), rien de publié.
            StageRolesInfo roles = description?.Roles ?? new();
            StageValuesInfo values = description?.Values ?? new();
            if (!location.Shared)
            {
                string package = GodotContentStore.ResPath(location.PackageDirectory);
                StageMaterials.Apply(visual, package, values.Multilayer, description?.MultilayerMaterials ?? []);
                StageMaterials.ApplyOpaque(visual, package, roles.Opaque);
                StageMaterials.ApplyHiddenNodes(visual, package, roles.HiddenNodes);
                StageMaterials.LowerTyreMarkLayer(visual);
                StageMaterials.ApplySoil(visual, description?.SoilMaterials ?? []);
                if (description is not null) StageMaterials.ApplyGrass(visual, package, description.Grass, description.GrassMaterials, description.RoadMaterials, roles, values);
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
            StageLook.Load(description, location.Shared);
            StageMaterials.ApplyAnisotropicFiltering(visual);
            FarHeightField.Current = !location.Shared && RenderQualitySettings.Has(RenderFeature.FarShadows)
                ? FarHeightField.Load(GodotContentStore.ResPath(location.PackageDirectory)) : null;
            StageMaterials.MarkGround(visual);
            WorldEnvironmentBuilder.AddUnderpasses(visual, location.Shared ? null : GodotContentStore.ResPath(location.PackageDirectory),
                description?.Underpasses ?? [], roles.UnderpassCasters, values.Lights);
            if (!location.Shared) StageMaterials.AttachFountain(visual, GodotContentStore.ResPath(location.PackageDirectory), values.FountainJets);
            return visual;
        }
        instance?.Free();
        throw new InvalidDataException($"Stage scene '{visualPath}' requires a Node3D root.");
    }
}
