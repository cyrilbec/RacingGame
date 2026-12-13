using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>Ombre des arbres en LOD0 : nœud <c>_SHADOW</c> par groupe, maillage du LOD1, ombre seule.</summary>
internal sealed partial class VegetationField
{
    /// <summary>Prépare le nœud d'ombre d'un groupe (vide, caché) ; sans ombre d'arbre (<c>_shadowLod</c> négatif), il reste caché.</summary>
    private void CreateShadow(Group group, string name, Aabb bounds)
    {
        MultiMeshInstance3D node = group.Shadow;
        node.Name = name;
        node.Multimesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true,
            Mesh = group.Model.Meshes[ShadowProxyLevel], InstanceCount = group.Trees.Count, VisibleInstanceCount = 0, Buffer = group.ShadowBuffer
        };
        node.Multimesh.VisibleInstanceCount = 0;
        node.Layers = GrassBlades.RenderLayer;
        node.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        node.CustomAabb = bounds;
        node.LodBias = 128f;
        node.Visible = false;
        AddChild(node);
    }

    /// <summary>Ombre des arbres en LOD0 : tampon compact, sans fondu (fondu plein, niveau non quitté).</summary>
    private void UploadShadow(Group group)
    {
        if (_shadowLod < 0) return;
        float[] buffer = group.ShadowBuffer;
        int n = 0;
        for (int i = 0; i < group.Trees.Count; i++)
        {
            if (group.Level[i] != 0) continue;
            TreeData tree = group.Trees[i];
            float c = MathF.Cos(tree.YawRad) * tree.Scale, s = MathF.Sin(tree.YawRad) * tree.Scale;
            int o = n++ * Stride;
            buffer[o] = c; buffer[o + 1] = 0f; buffer[o + 2] = s; buffer[o + 3] = tree.Foot.X;
            buffer[o + 4] = 0f; buffer[o + 5] = tree.Scale; buffer[o + 6] = 0f; buffer[o + 7] = tree.Foot.Y;
            buffer[o + 8] = -s; buffer[o + 9] = 0f; buffer[o + 10] = c; buffer[o + 11] = tree.Foot.Z;
            buffer[o + 12] = 1f; buffer[o + 13] = 0f; buffer[o + 14] = 0f; buffer[o + 15] = 0f;
        }
        MultiMesh multimesh = group.Shadow.Multimesh;
        multimesh.Buffer = buffer;
        multimesh.VisibleInstanceCount = n;
        group.Shadow.Visible = n > 0;
    }
}
