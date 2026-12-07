using Godot;
using GodotDictionary = global::Godot.Collections.Dictionary;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Wildlife;

/// <summary>
/// Oiseaux d'une spéciale : un <see cref="MultiMeshInstance3D"/> par (espèce, maillage, niveau de détail), alimenté à chaque image par
/// <see cref="IHostBuffers.Birds"/>. Créé seulement si la description de scène nomme des espèces. Les déformations (ailes, tête) sont dans
/// Bird.gdshader ; le choix du niveau et la portée viennent de l'hôte, rien n'est calculé ici.
/// </summary>
internal sealed partial class BirdField : Node3D
{
    internal const string ShaderPath = "res://Wildlife/Bird.gdshader";
    private const int Meshes = 2, Levels = 2;
    private static readonly string[] MeshNames = ["ground", "fly"];

    private sealed class Group
    {
        public required MultiMesh Multimesh;
        public required MultiMeshInstance3D Node;
        public int Count;
    }

    private readonly Group?[] _groups;
    private readonly int _speciesCount;

    private BirdField(int speciesCount)
    {
        Name = "BirdField";
        _speciesCount = speciesCount;
        _groups = new Group?[speciesCount * Meshes * Levels];
    }

    /// <summary>Nombre de groupes (nœuds MultiMesh) créés.</summary>
    internal int GroupCount => _groups.Count(g => g is not null);

    /// <summary>Liste vide : null, rien n'est chargé. Modèle absent : un avertissement, espèce ignorée.</summary>
    internal static BirdField? TryCreate(BirdSceneInfo birds) => TryCreate(birds, LoadMeshes);

    /// <summary>Même chose avec un fournisseur de maillages <c>[mesh, niveau]</c> (essais).</summary>
    internal static BirdField? TryCreate(BirdSceneInfo birds, Func<BirdSpeciesInfo, Mesh?[,]?> meshes)
    {
        if (birds.Species.Count == 0) return null;
        BirdField field = new(birds.Species.Count);
        for (int species = 0; species < birds.Species.Count; species++)
        {
            BirdSpeciesInfo info = birds.Species[species];
            if (meshes(info) is not { } set) continue;
            for (int mesh = 0; mesh < Meshes; mesh++)
            {
                ShaderMaterial? material = null;
                for (int lod = 0; lod < Levels; lod++)
                {
                    if (set[mesh, lod] is not { } source) continue;
                    material ??= CreateMaterial(info, mesh, source);
                    field.AddGroup(species, mesh, lod, info.Id, source, material);
                }
            }
        }
        return field;
    }

    private void AddGroup(int species, int mesh, int lod, string id, Mesh source, ShaderMaterial material)
    {
        MultiMesh multimesh = new()
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = source, InstanceCount = HostBufferLimits.BirdCapacity, VisibleInstanceCount = 0
        };
        MultiMeshInstance3D node = new()
        {
            Name = $"{id}_{MeshNames[mesh]}_lod{lod}", Multimesh = multimesh, MaterialOverride = material,
            CastShadow = mesh == PresentationConstants.BirdShadowMesh && lod == PresentationConstants.BirdShadowLod
                ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-4000f, -200f, -4000f), new Vector3(8000f, 1600f, 8000f))
        };
        AddChild(node);
        _groups[GroupIndex(species, mesh, lod)] = new Group { Multimesh = multimesh, Node = node };
    }

    private static int GroupIndex(int species, int mesh, int lod) => (species * Meshes + mesh) * Levels + lod;

    private static ShaderMaterial CreateMaterial(BirdSpeciesInfo info, int mesh, Mesh source)
    {
        ShaderMaterial material = new() { Shader = GD.Load<Shader>(ShaderPath), ResourceName = $"{info.Id}_{MeshNames[mesh]}" };
        if (source.GetSurfaceCount() > 0 && source.SurfaceGetMaterial(0) is BaseMaterial3D standard)
        {
            if (standard.AlbedoTexture is { } texture) material.SetShaderParameter("albedo_tex", texture);
            material.SetShaderParameter("albedo_color", standard.AlbedoColor);
        }
        material.SetShaderParameter("mode", mesh);
        material.SetShaderParameter("shoulder_half_width_m", info.ShoulderHalfWidthMeters);
        material.SetShaderParameter("half_span_m", info.HalfSpanMeters);
        material.SetShaderParameter("neck_forward_m", info.NeckForwardMeters);
        material.SetShaderParameter("neck_height_m", info.NeckHeightMeters);
        material.SetShaderParameter("head_pitch_down_deg", info.HeadPitchDownDeg);
        material.SetShaderParameter("wing_flap_deg", (float)PresentationConstants.BirdWingFlapDeg);
        material.SetShaderParameter("wing_tip_flap_deg", (float)PresentationConstants.BirdWingTipFlapDeg);
        material.SetShaderParameter("wing_tip_lag_rad", (float)PresentationConstants.BirdWingTipLagRad);
        material.SetShaderParameter("neck_blend_m", (float)PresentationConstants.BirdNeckBlendMeters);
        material.SetShaderParameter("neck_margin_m", (float)PresentationConstants.BirdNeckMarginMeters);
        return material;
    }

    /// <summary>Maillages <c>ground_lod0</c>, <c>ground_lod1</c>, <c>fly_lod0</c>, <c>fly_lod1</c> du modèle de l'espèce.</summary>
    private static Mesh?[,]? LoadMeshes(BirdSpeciesInfo info)
    {
        string path = GodotContentStore.ResPath(info.Model);
        if (ResourceLoader.Load<PackedScene>(path) is not { } scene)
        {
            GD.PushWarning($"OISEAUX modele absent : {path}");
            return null;
        }
        Node root = scene.Instantiate();
        try
        {
            Mesh?[,] set = new Mesh?[Meshes, Levels];
            bool any = false;
            for (int mesh = 0; mesh < Meshes; mesh++)
                for (int lod = 0; lod < Levels; lod++)
                    if (root.FindChild($"{MeshNames[mesh]}_lod{lod}", true, false) is MeshInstance3D { Mesh: { } source })
                    {
                        set[mesh, lod] = (Mesh)source.Duplicate();
                        any = true;
                    }
            if (!any) GD.PushWarning($"OISEAUX aucun maillage ground_lod*/fly_lod* : {path}");
            return any ? set : null;
        }
        finally
        {
            root.Free();
        }
    }

    /// <summary>Applique les oiseaux de l'image : instances réparties par (espèce, maillage, niveau), sans création de nœud.</summary>
    internal void Present(ReadOnlySpan<BirdInstanceView> birds)
    {
        foreach (Group? group in _groups)
            if (group is not null) group.Count = 0;
        foreach (ref readonly BirdInstanceView bird in birds)
        {
            if (bird.Species >= _speciesCount || bird.Mesh >= Meshes || bird.Lod >= Levels) continue;
            if (_groups[GroupIndex(bird.Species, bird.Mesh, bird.Lod)] is not { } group || group.Count >= HostBufferLimits.BirdCapacity) continue;
            Quaternion rotation = new(bird.Orientation.X, bird.Orientation.Y, bird.Orientation.Z, bird.Orientation.W);
            Basis basis = new Basis(rotation).Scaled(new Vector3(bird.Scale, bird.Scale, bird.Scale));
            group.Multimesh.SetInstanceTransform(group.Count, new Transform3D(basis, new Vector3(bird.Position.X, bird.Position.Y, bird.Position.Z)));
            group.Multimesh.SetInstanceCustomData(group.Count, new Color(bird.FlapPhase01, bird.FlapAmplitude01, bird.Head01, 0f));
            group.Count++;
        }
        foreach (Group? group in _groups)
            if (group is not null && group.Multimesh.VisibleInstanceCount != group.Count) group.Multimesh.VisibleInstanceCount = group.Count;
    }

    /// <summary>Instances visibles par groupe (vérification) : nom du nœud vers nombre.</summary>
    internal GodotDictionary Stats()
    {
        GodotDictionary result = [];
        foreach (Group? group in _groups)
            if (group is not null)
                result[group.Node.Name.ToString()] = new GodotDictionary
                    { ["visibles"] = group.Count, ["ombre"] = group.Node.CastShadow == GeometryInstance3D.ShadowCastingSetting.On };
        return result;
    }
}
