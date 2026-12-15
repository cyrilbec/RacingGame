using System.Globalization;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Drapeau animé par le vent (<see cref="TracksideBehaviorKind.FlagWave"/>) : matériau <c>&lt;objet&gt;_flag</c> de la bibliothèque d'ambiance et drapeaux du GLB d'un circuit
/// (<see cref="Animate"/>). L'ondulation se fait au shader (aucun coût CPU) ; son amplitude suit la coordonnée u du maillage (0 au
/// mât, 1 au bord libre), ou x / <c>flag_length</c> pour les drapeaux du circuit. Deux ondes remontent du mât vers le bord libre,
/// valeurs données pour un drapeau de 1,5 m et proportionnelles à <c>flag_length</c> : battement (0,25 m, longueur d'onde 3 m,
/// 1,1 Hz), visible même sur les niveaux grossiers, et plis (0,08 m, 0,8 m, 2,5 Hz) déformés par le battement ; le bord libre se
/// relève et retombe, deux variations lentes modulent force et rythme. Le vent publié (<c>rg_wind</c>) règle l'amplitude et le
/// tombé du bord libre. Phase propre à chaque mât (position). Normale du côté de celle du maillage (tissu à deux faces).
/// </summary>
internal static class TracksideFlag
{
    /// <summary>Nom du matériau du tissu dans le modèle <paramref name="asset"/>.</summary>
    internal static string MaterialName(string asset) => asset + "_flag";

    private const string StageMaterialName = "flag";

    private static string F(double value) => value.ToString("0.0###", CultureInfo.InvariantCulture);

    /// <summary>Écart maximal du tissu à sa position de repos (battement + plis + relèvement, ou tombé sans vent), marge comprise, pour 1,5 m de long.</summary>
    private const float MaxSwayMeters = 0.65f;

    /// <summary>Longueur du drapeau de l'habillage, à laquelle se rapportent les ondes du shader.</summary>
    private const float ReferenceLength = (float)PresentationConstants.FlagWaveReferenceLengthMeters;

    /// <summary>Arête la plus longue tolérée sur un drapeau du circuit : au-delà, subdivision (plis de 0,8 m sans crénelage).</summary>
    private const float StageEdgeMeters = 0.25f;

    private static readonly string Code = $$"""
        shader_type spatial;
        render_mode cull_disabled;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform float flap = {{F(PresentationConstants.FlagWaveFlapMeters)}};
        uniform float flap_speed = {{F(PresentationConstants.FlagWaveFlapSpeed)}};
        uniform float flap_wavelength = {{F(PresentationConstants.FlagWaveFlapWavelengthMeters)}};
        uniform float ripple = {{F(PresentationConstants.FlagWaveRippleMeters)}};
        uniform float ripple_speed = {{F(PresentationConstants.FlagWaveRippleSpeed)}};
        uniform float ripple_wavelength = {{F(PresentationConstants.FlagWaveRippleWavelengthMeters)}};
        uniform float flag_length = {{F(PresentationConstants.FlagWaveReferenceLengthMeters)}};
        uniform bool weight_from_x = false;
        global uniform vec4 rg_wind; // z : vitesse avec rafales (m/s)
        void vertex() {
            float size = flag_length / {{F(PresentationConstants.FlagWaveReferenceLengthMeters)}};
            float k = clamp(weight_from_x ? VERTEX.x / flag_length : UV.x, 0.0, 1.0);
            float side = NORMAL.z < 0.0 ? -1.0 : 1.0;
            vec3 origin = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
            float seed = origin.x * 0.73 + origin.z * 1.37 + float(INSTANCE_ID) * 1.7;
            float blow = clamp(rg_wind.z / {{F(PresentationConstants.FlagWaveFullWindMps)}}, 0.0, 1.0);
            // Deux variations lentes sans période commune : force et rythme ne se répètent pas.
            float g1 = sin(TIME * 0.7 + seed);
            float g2 = sin(TIME * {{F(PresentationConstants.FlagWaveGustSpeed)}} + seed * 3.1);
            float gust = (0.75 + 0.15 * g1 + 0.1 * g2) * mix({{F(PresentationConstants.FlagWaveCalmShare)}}, 1.0, blow);
            float w1 = 6.2832 / (flap_wavelength * size);
            float w2 = 6.2832 / (ripple_wavelength * size);
            float p1 = VERTEX.x * w1 - TIME * flap_speed + seed + 1.6 * g2;
            float s1 = sin(p1);
            float c1 = cos(p1);
            // Les plis sont déformés par le battement : ils se resserrent et s'étirent au lieu de défiler à intervalle fixe.
            float p2 = VERTEX.x * w2 - TIME * ripple_speed + VERTEX.y / size * 1.3 + seed * 2.3 + 1.7 * s1 + 2.0 * g1;
            float s2 = sin(p2);
            float c2 = cos(p2);
            float a1 = flap * size * gust;
            float a2 = ripple * size * gust;
            float whip = 0.4 + 0.9 * k; // plis plus marqués vers le bord libre
            float z = a1 * s1 + a2 * whip * s2;
            float dzdx = (z + a2 * 0.9 * k * s2) / flag_length + k * (a1 * w1 * c1 + a2 * whip * (w2 + 1.7 * w1 * c1) * c2);
            float dzdy = k * a2 * whip * 1.3 / size * c2;
            // Tombé du bord libre par vent faible, raccourci d'autant ; nul au-delà de 6 m (guirlandes, grandes banderoles).
            float droop = {{F(PresentationConstants.FlagWaveCalmDroop)}} * (1.0 - blow) * clamp(2.0 - flag_length / 3.0, 0.0, 1.0);
            VERTEX.z += z * k;
            VERTEX.y += (0.25 * a1 * (cos({{F(PresentationConstants.FlagWaveLiftPhaseRad)}}) * s1 + sin({{F(PresentationConstants.FlagWaveLiftPhaseRad)}}) * c1) - 0.04 * size * k - droop * flag_length * k) * k;
            VERTEX.x -= 0.67 * droop * droop * flag_length * k * k * k;
            NORMAL = normalize(vec3(-dzdx, -dzdy, 1.0)) * side;
        }
        void fragment() {
            ALBEDO = texture(albedo_tex, UV).rgb * COLOR.rgb;
            ROUGHNESS = 0.8;
        }
        """;

    private static Shader? _shader;

    internal static ShaderMaterial Create(string library, string asset)
    {
        _shader ??= new Shader { Code = Code };
        ShaderMaterial material = new() { Shader = _shader, ResourceName = MaterialName(asset) };
        string texture = $"{library}/{asset}/{MaterialName(asset)}_albedo.png";
        if (ResourceLoader.Exists(texture)) material.SetShaderParameter("albedo_tex", ResourceLoader.Load<Texture2D>(texture));
        return material;
    }

    /// <summary>
    /// Copie du maillage importé sans ses LOD automatiques (<c>meshes/generate_lods</c>) : le drapeau est plan, l'erreur de simplification
    /// est quasi nulle (0,0001), le GPU dessine donc presque toujours le LOD réduit, qui perd les sommets intérieurs et donc l'ondulation.
    /// Boîte englobante élargie de <see cref="MaxSwayMeters"/> : le tissu déplacé au shader n'est pas coupé au bord de l'écran ni des ombres.
    /// </summary>
    internal static ArrayMesh AnimatedCopy(ArrayMesh source)
    {
        ArrayMesh mesh = new();
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            mesh.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s), source.SurfaceGetArrays(s));
            mesh.SurfaceSetName(s, source.SurfaceGetName(s));
            mesh.SurfaceSetMaterial(s, source.SurfaceGetMaterial(s));
        }
        mesh.CustomAabb = mesh.GetAabb().Grow(MaxSwayMeters);
        return mesh;
    }

    /// <summary>
    /// Drapeau du GLB d'un circuit (nœud retenu par <see cref="StageMaterials.ApplyNodeBehaviors"/>), maillage statique en coordonnées de la
    /// scène : ramené dans le repère du drapeau (x horizontal le long du tissu, de la hampe, côté u = 0, au bord libre ; y vertical ;
    /// z normal au tissu ; origine au pied de la hampe), subdivisé jusqu'à des arêtes de <see cref="StageEdgeMeters"/> au plus, nœud
    /// replacé sur ce repère. Matériau : ce shader, texture d'albédo d'origine, ondes à l'échelle de la longueur. Rend false (rien ne
    /// change) sans triangles ou pour un tissu de moins de 5 cm. <paramref name="parentToVisual"/> : repère du parent dans la scène.
    /// </summary>
    internal static bool Animate(MeshInstance3D node, Transform3D parentToVisual, float? amplitude = null, float? frequency = null)
    {
        if (node.Mesh is not ArrayMesh source || source.GetSurfaceCount() == 0) return false;
        Transform3D toVisual = parentToVisual * node.Transform;
        List<global::Godot.Collections.Array> surfaces = [];
        List<Vector3> points = [];
        List<float> us = [];
        for (int s = 0; s < source.GetSurfaceCount(); s++)
        {
            if (source.SurfaceGetPrimitiveType(s) != Mesh.PrimitiveType.Triangles) return false;
            global::Godot.Collections.Array arrays = source.SurfaceGetArrays(s);
            Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Vector2[] uvs = Vector2s(arrays, Mesh.ArrayType.TexUV);
            for (int i = 0; i < vertices.Length; i++)
            {
                points.Add(toVisual * vertices[i]);
                us.Add(i < uvs.Length ? uvs[i].X : 0f);
            }
            surfaces.Add(arrays);
        }
        if (points.Count < 3) return false;
        Transform3D frame = Frame(points, us, out float length);
        if (length < 0.05f) return false;
        Transform3D toFrame = frame.AffineInverse() * toVisual;
        ArrayMesh mesh = new();
        for (int s = 0; s < surfaces.Count; s++)
        {
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Subdivided(surfaces[s], toFrame));
            mesh.SurfaceSetName(s, source.SurfaceGetName(s));
            Material? original = node.GetSurfaceOverrideMaterial(s) ?? source.SurfaceGetMaterial(s);
            _shader ??= new Shader { Code = Code };
            ShaderMaterial material = new() { Shader = _shader, ResourceName = original?.ResourceName ?? StageMaterialName };
            if (original is BaseMaterial3D { AlbedoTexture: { } texture }) material.SetShaderParameter("albedo_tex", texture);
            material.SetShaderParameter("flag_length", length);
            material.SetShaderParameter("weight_from_x", true);
            if (amplitude is { } flap) material.SetShaderParameter("flap", flap);
            if (frequency is { } speed) material.SetShaderParameter("flap_speed", speed);
            mesh.SurfaceSetMaterial(s, material);
        }
        mesh.CustomAabb = mesh.GetAabb().Grow(MaxSwayMeters * length / ReferenceLength);
        node.Mesh = mesh;
        for (int s = 0; s < mesh.GetSurfaceCount(); s++) node.SetSurfaceOverrideMaterial(s, null);
        node.Transform = parentToVisual.AffineInverse() * frame;
        return true;
    }

    /// <summary>
    /// Repère du drapeau : axe horizontal principal des sommets (moindres carrés en x, z), orienté vers les u croissants ; origine à
    /// l'extrémité u = 0, au bas du tissu, dans le plan moyen. <paramref name="length"/> : étendue du tissu le long de l'axe.
    /// </summary>
    private static Transform3D Frame(List<Vector3> points, List<float> us, out float length)
    {
        Vector3 mean = Vector3.Zero;
        float uMean = 0f;
        for (int i = 0; i < points.Count; i++)
        {
            mean += points[i];
            uMean += us[i];
        }
        mean /= points.Count;
        uMean /= points.Count;
        float sxx = 0f, sxz = 0f, szz = 0f;
        foreach (Vector3 p in points)
        {
            Vector3 d = p - mean;
            sxx += d.X * d.X;
            sxz += d.X * d.Z;
            szz += d.Z * d.Z;
        }
        float angle = 0.5f * MathF.Atan2(2f * sxz, sxx - szz);
        Vector3 axis = new(MathF.Cos(angle), 0f, MathF.Sin(angle));
        float covariance = 0f;
        for (int i = 0; i < points.Count; i++) covariance += (us[i] - uMean) * (points[i] - mean).Dot(axis);
        if (covariance < 0f) axis = -axis;
        float min = float.MaxValue, max = float.MinValue, bottom = float.MaxValue;
        foreach (Vector3 p in points)
        {
            float along = (p - mean).Dot(axis);
            min = MathF.Min(min, along);
            max = MathF.Max(max, along);
            bottom = MathF.Min(bottom, p.Y);
        }
        length = max - min;
        Vector3 origin = mean + axis * min;
        origin.Y = bottom;
        return new Transform3D(new Basis(axis, Vector3.Up, axis.Cross(Vector3.Up)), origin);
    }

    /// <summary>
    /// Surface ramenée par <paramref name="toFrame"/> (sommets, normales, UV ; les autres attributs sont abandonnés), chaque triangle
    /// coupé en quatre par le milieu de ses arêtes, jusqu'à ce que l'arête la plus longue fasse au plus <see cref="StageEdgeMeters"/>
    /// (quatre passes au plus).
    /// </summary>
    private static global::Godot.Collections.Array Subdivided(global::Godot.Collections.Array arrays, Transform3D toFrame)
    {
        List<Vector3> vertices = [.. arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(v => toFrame * v)];
        List<Vector3> normals = [.. Vector3s(arrays, Mesh.ArrayType.Normal).Select(n => (toFrame.Basis * n).Normalized())];
        List<Vector2> uvs = [.. Vector2s(arrays, Mesh.ArrayType.TexUV)];
        int[] indices = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil
            ? [.. Enumerable.Range(0, vertices.Count)] : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        for (int pass = 0; pass < 4 && LongestEdge(vertices, indices) > StageEdgeMeters; pass++)
        {
            Dictionary<(int, int), int> middles = [];
            int Middle(int a, int b)
            {
                (int, int) key = a < b ? (a, b) : (b, a);
                if (middles.TryGetValue(key, out int m)) return m;
                middles[key] = m = vertices.Count;
                vertices.Add((vertices[a] + vertices[b]) * 0.5f);
                if (normals.Count > 0) normals.Add((normals[a] + normals[b]).Normalized());
                if (uvs.Count > 0) uvs.Add((uvs[a] + uvs[b]) * 0.5f);
                return m;
            }
            List<int> next = new(indices.Length * 4);
            for (int t = 0; t + 2 < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t + 1], c = indices[t + 2];
                int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                next.AddRange([a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca]);
            }
            indices = [.. next];
        }
        global::Godot.Collections.Array result = new();
        result.Resize((int)Mesh.ArrayType.Max);
        result[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        if (normals.Count == vertices.Count) result[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        if (uvs.Count == vertices.Count) result[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        result[(int)Mesh.ArrayType.Index] = indices;
        return result;
    }

    private static float LongestEdge(List<Vector3> vertices, int[] indices)
    {
        float longest = 0f;
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            Vector3 a = vertices[indices[t]], b = vertices[indices[t + 1]], c = vertices[indices[t + 2]];
            longest = MathF.Max(longest, MathF.Max(a.DistanceTo(b), MathF.Max(b.DistanceTo(c), c.DistanceTo(a))));
        }
        return longest;
    }

    private static Vector3[] Vector3s(global::Godot.Collections.Array arrays, Mesh.ArrayType type) =>
        arrays[(int)type].VariantType == Variant.Type.Nil ? [] : arrays[(int)type].AsVector3Array();

    private static Vector2[] Vector2s(global::Godot.Collections.Array arrays, Mesh.ArrayType type) =>
        arrays[(int)type].VariantType == Variant.Type.Nil ? [] : arrays[(int)type].AsVector2Array();
}
