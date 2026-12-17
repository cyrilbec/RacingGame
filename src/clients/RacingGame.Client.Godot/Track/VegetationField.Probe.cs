using Godot;

namespace RacingGame.Client.Godot.Track;

// Lectures du contrôle : comptes, uniformes de vent, couronnes et surfaces remplacées encore visibles.
internal sealed partial class VegetationField
{
    /// <summary>Pour le contrôle : comptes par niveau (<c>lod0</c>, <c>lod1</c>, <c>lod2</c>, <c>imp</c>, <c>caches</c>), <c>arbres</c> et <c>noeuds</c>.</summary>
    public global::Godot.Collections.Dictionary Stats()
    {
        global::Godot.Collections.Dictionary stats = new() { ["arbres"] = TreeCount, ["noeuds"] = MultiMeshCount };
        // Comptés à la demande (le jeu ne s'en sert pas) : rien par image.
        int[] counts = new int[LevelNames.Length + 1];
        foreach (Group group in _groups)
            foreach (int level in group.Level)
                counts[level < 0 ? LevelNames.Length : level]++;
        for (int level = 0; level < LevelNames.Length; level++) stats[LevelNames[level].ToLowerInvariant()] = counts[level];
        stats["caches"] = counts[LevelNames.Length];
        return stats;
    }

    /// <summary>
    /// Pour le contrôle : uniformes de vent posés. <c>arbres</c> et <c>imposteurs</c> comptent les matériaux, <c>arbres_vent</c> et
    /// <c>imposteurs_vent</c> ceux dont <c>wind</c> est vrai (suit WindTrees et WindImpostors), <c>hauteur_ok</c> ceux dont <c>height_m</c> est positif.
    /// </summary>
    public global::Godot.Collections.Dictionary WindUniforms()
    {
        int trees = 0, treesOn = 0, imps = 0, impsOn = 0, heights = 0;
        foreach (ShaderMaterial material in MaterialCache.Values)
        {
            trees++;
            if (material.GetShaderParameter("wind").AsBool()) treesOn++;
            if (material.GetShaderParameter("height_m").AsSingle() > 0f) heights++;
        }
        HashSet<Material> seen = [];
        foreach (Group group in _groups)
        {
            if (group.Nodes[Impostor].Multimesh.Mesh is not QuadMesh { Material: ShaderMaterial quad } || !seen.Add(quad)) continue;
            imps++;
            if (quad.GetShaderParameter("wind").AsBool()) impsOn++;
            if (quad.GetShaderParameter("height_m").AsSingle() > 0f) heights++;
        }
        return new() { ["arbres"] = trees, ["arbres_vent"] = treesOn, ["imposteurs"] = imps, ["imposteurs_vent"] = impsOn, ["hauteur_ok"] = heights };
    }

    /// <summary>Pour le contrôle : un <c>Vector3(x, rayon, z)</c> par arbre posé (rayon de couronne mis à l'échelle).</summary>
    public global::Godot.Collections.Array<Vector3> Crowns()
    {
        global::Godot.Collections.Array<Vector3> crowns = [];
        foreach (Group group in _groups)
            foreach (TreeData tree in group.Trees) crowns.Add(new Vector3(tree.Foot.X, tree.CrownRadius, tree.Foot.Z));
        return crowns;
    }

    /// <summary>Pour le contrôle : nombre de surfaces des matériaux remplacés encore visibles dans le décor.</summary>
    public int VisibleReplacedSurfaces(string[] replaced)
    {
        HashSet<string> names = [.. replaced];
        int visible = 0;
        foreach (MeshInstance3D instance in Descendants(GetParent()).OfType<MeshInstance3D>())
        {
            if (instance.Mesh is not { } mesh || !instance.IsVisibleInTree()) continue;
            for (int s = 0; s < mesh.GetSurfaceCount(); s++)
                if (names.Contains(MaterialName(instance, mesh, s))) visible++;
        }
        return visible;
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            yield return child;
            foreach (Node nested in Descendants(child)) yield return nested;
        }
    }
}
