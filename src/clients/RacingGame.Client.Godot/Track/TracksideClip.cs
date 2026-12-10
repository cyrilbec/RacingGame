using Godot;
using System.Text.Json;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Subtract the configured oriented box from an imported static triangle surface.</summary>
internal static class TracksideClip
{
    private readonly record struct Vertex(Vector3 Local, int Index);

    public static void Apply(Node3D visual, TracksideObjectInfo info, JsonElement binding)
    {
        string? name = binding.GetProperty("nodeName").GetString();
        if (name is null || visual.FindChild(name, true, false) is not MeshInstance3D node || node.Mesh is not ArrayMesh source)
        { GD.PushWarning($"Trackside {info.Id}: mesh {name} absent"); return; }
        int target = binding.GetProperty("primitive").GetInt32();
        if (target >= source.GetSurfaceCount() || source.SurfaceGetPrimitiveType(target) != Mesh.PrimitiveType.Triangles) return;
        Transform3D toVisual = node.Transform;
        for (Node? p = node.GetParent(); p is not null && p != visual; p = p.GetParent())
            if (p is Node3D spatial) toVisual = spatial.Transform * toVisual;
        Vector3 forward = CoordinateConverter.ToGodotPosition(info.Forward), up = CoordinateConverter.ToGodotPosition(info.Up);
        Transform3D box = new(new Basis(forward, up.Cross(forward), up), CoordinateConverter.ToGodotPosition(info.ClipCenterMeters));
        Vector3 half = new(info.ClipHalfSizeMeters.X, info.ClipHalfSizeMeters.Y, info.ClipHalfSizeMeters.Z);
        var targetArrays = source.SurfaceGetArrays(target);
        int cut = Subtract(targetArrays, box.AffineInverse() * toVisual, half);
        if (cut == 0) { GD.PushWarning($"Trackside {info.Id}: aucune intersection avec {name}"); return; }
        ArrayMesh result = new();
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            var arrays = s == target ? targetArrays : source.SurfaceGetArrays(s);
            if (s == target && arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length == 0) continue;
            result.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s), arrays);
            result.SurfaceSetMaterial(result.GetSurfaceCount() - 1, node.GetActiveMaterial(s));
        }
        node.Mesh = result;
        node.SetMeta("trackside_cut_triangles", cut);
    }

    private static int Subtract(global::Godot.Collections.Array arrays, Transform3D toBox, Vector3 half)
    {
        List<Vector3> pos = [.. arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()];
        List<Vector3> normals = [.. arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()];
        List<Vector2> uv = [.. arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()];
        List<Vector2> uv2 = [.. arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array()];
        List<Color> colors = [.. arrays[(int)Mesh.ArrayType.Color].AsColorArray()];
        List<float> tangents = [.. arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array()];
        var index = arrays[(int)Mesh.ArrayType.Index];
        int[] original = index.VariantType == Variant.Type.Nil ? Enumerable.Range(0, pos.Count).ToArray() : index.AsInt32Array();
        Vector3[] boxPoints = pos.Select(v => toBox * v).ToArray();
        List<int> retained = new(original.Length);
        int cut = 0;
        for (int t = 0; t < original.Length; t += 3)
        {
            int a = original[t], b = original[t + 1], c = original[t + 2];
            Vector3 lo = boxPoints[a].Min(boxPoints[b]).Min(boxPoints[c]), hi = boxPoints[a].Max(boxPoints[b]).Max(boxPoints[c]);
            if (lo.X > half.X || lo.Y > half.Y || lo.Z > half.Z || hi.X < -half.X || hi.Y < -half.Y || hi.Z < -half.Z)
            { retained.Add(a); retained.Add(b); retained.Add(c); continue; }
            List<Vertex> polygon = [new(boxPoints[a], a), new(boxPoints[b], b), new(boxPoints[c], c)];
            for (int plane = 0; plane < 6 && polygon.Count >= 3; plane++)
            {
                int axis = plane / 2, sign = plane % 2 == 0 ? 1 : -1;
                List<Vertex> inside = [], outside = [];
                Vertex prior = polygon[^1];
                float d0 = sign * prior.Local[axis] - half[axis];
                foreach (Vertex next in polygon)
                {
                    float d1 = sign * next.Local[axis] - half[axis];
                    if ((d0 < 0 && d1 > 0) || (d0 > 0 && d1 < 0))
                    {
                        float f = d0 / (d0 - d1);
                        Vertex edge = new(prior.Local.Lerp(next.Local, f), Interpolate(prior.Index, next.Index, f));
                        inside.Add(edge); outside.Add(edge);
                    }
                    if (d1 <= 0) inside.Add(next);
                    if (d1 >= 0) outside.Add(next);
                    prior = next; d0 = d1;
                }
                if (outside.Count != inside.Count || outside.Count == 0 || !outside.SequenceEqual(inside))
                    for (int j = 1; j + 1 < outside.Count; j++)
                    { retained.Add(outside[0].Index); retained.Add(outside[j].Index); retained.Add(outside[j + 1].Index); }
                polygon = inside;
            }
            if (polygon.Count >= 3) cut++;
        }
        arrays[(int)Mesh.ArrayType.Vertex] = pos.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = retained.ToArray();
        if (normals.Count > 0) arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        if (uv.Count > 0) arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        if (uv2.Count > 0) arrays[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray();
        if (colors.Count > 0) arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        if (tangents.Count > 0) arrays[(int)Mesh.ArrayType.Tangent] = tangents.ToArray();
        return cut;

        int Interpolate(int a, int b, float f)
        {
            int result = pos.Count;
            pos.Add(pos[a].Lerp(pos[b], f));
            if (normals.Count > 0) normals.Add(normals[a].Lerp(normals[b], f).Normalized());
            if (uv.Count > 0) uv.Add(uv[a].Lerp(uv[b], f));
            if (uv2.Count > 0) uv2.Add(uv2[a].Lerp(uv2[b], f));
            if (colors.Count > 0) colors.Add(colors[a].Lerp(colors[b], f));
            if (tangents.Count > 0)
            {
                for (int k = 0; k < 3; k++) tangents.Add(Mathf.Lerp(tangents[4*a+k], tangents[4*b+k], f));
                tangents.Add(tangents[4*(f < .5f ? a : b)+3]);
            }
            return result;
        }
    }
}
