using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

internal static class StageCatalog
{
    internal readonly record struct Entry(string Id, string DisplayName, bool HasRubberMap);

    public static Entry[] Discover() =>
        HostSettings.Stages(GodotContentStore.Instance,
                path => ResourceLoader.Exists(GodotContentStore.ResPath(path), nameof(PackedScene)), GD.PushWarning)
            .Select(entry => new Entry(entry.Id, entry.DisplayName, entry.HasRubberMap)).ToArray();

    /// <summary>Scène visuelle seule : les données de la spéciale viennent de l'hôte.</summary>
    public static Node3D LoadVisual(string id, StageSceneInfo? description = null)
    {
        StageVisualLocation location = HostSettings.StageVisual(GodotContentStore.Instance, id);
        string visualPath = GodotContentStore.ResPath(location.ScenePath);
        if (ResourceLoader.Load<PackedScene>(visualPath) is not { } scene || !scene.CanInstantiate())
            throw new InvalidDataException($"Cannot instantiate stage scene '{visualPath}'.");
        Node? instance = scene.Instantiate();
        if (instance is Node3D visual)
        {
            if (!location.Shared)
            {
                StageMaterials.Apply(visual, GodotContentStore.ResPath(location.PackageDirectory));
                StageMaterials.ApplyOpaque(visual, GodotContentStore.ResPath(location.PackageDirectory));
                StageMaterials.ApplyHiddenNodes(visual, GodotContentStore.ResPath(location.PackageDirectory));
                StageMaterials.LowerTyreMarkLayer(visual);
                StageMaterials.ApplySoil(visual, description?.SoilMaterials ?? []);
                if (description is not null) StageMaterials.ApplyGrass(visual, GodotContentStore.ResPath(location.PackageDirectory), description.Grass, description.GrassMaterials);
                if (StageMaterials.ApplyRoad(visual, GodotContentStore.ResPath(location.PackageDirectory)) > 0)
                    visual.SetMeta(StageMaterials.RoadStateMeta, true);
                StageMaterials.ApplySlabLook(visual, GodotContentStore.ResPath(location.PackageDirectory));
                if (description is not null) StageMaterials.ApplyFamilies(visual, GodotContentStore.ResPath(location.PackageDirectory), description.SurfaceFamilies);
                StageMaterials.ApplyAlphaHash(visual);
                StageMaterials.ApplyFoliage(visual, GodotContentStore.ResPath(location.PackageDirectory), description?.FoliageMaterials ?? []);
                StageMaterials.ApplyFlags(visual, GodotContentStore.ResPath(location.PackageDirectory));
                StageMaterials.ApplyWater(visual, GodotContentStore.ResPath(location.PackageDirectory));
                StageMaterials.ApplyFullDetail(visual, GodotContentStore.ResPath(location.PackageDirectory));
                if (description is not null)
                {
                    VegetationField.TryAttach(visual, GodotContentStore.ResPath(location.PackageDirectory), description);
                    TracksideField.TryAttach(visual, GodotContentStore.ResPath(location.PackageDirectory), description.Trackside);
                    RoadRibbons.TryAttach(visual, GodotContentStore.ResPath(location.PackageDirectory), description.Ribbons);
                }
            }
            StageLook.Load(description, location.Shared);
            StageMaterials.ApplyAnisotropicFiltering(visual);
            FarHeightField.Current = !location.Shared && RenderQualitySettings.Has(RenderFeature.FarShadows)
                ? FarHeightField.Load(GodotContentStore.ResPath(location.PackageDirectory)) : null;
            StageMaterials.MarkGround(visual);
            WorldEnvironmentBuilder.AddUnderpasses(visual, location.Shared ? null : GodotContentStore.ResPath(location.PackageDirectory),
                description?.Underpasses ?? []);
            if (!location.Shared) StageMaterials.AttachFountain(visual, GodotContentStore.ResPath(location.PackageDirectory));
            return visual;
        }
        instance?.Free();
        throw new InvalidDataException($"Stage scene '{visualPath}' requires a Node3D root.");
    }
}
