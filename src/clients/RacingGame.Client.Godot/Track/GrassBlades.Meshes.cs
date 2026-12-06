using Godot;

namespace RacingGame.Client.Godot.Track;

/// <summary>Maillages des touffes (voir <see cref="GrassBlades"/>).</summary>
internal sealed partial class GrassBlades
{
    /// <summary>Une touffe : <see cref="BladesPerTuft"/> brins courbes de 4,5 à 9 cm, trois triangles chacun.</summary>
    private static ArrayMesh CreateTuft()
    {
        Random random = new(31);
        float Between(float min, float max) => min + (float)random.NextDouble() * (max - min);
        List<Vector3> vertices = [], normals = [];
        List<Vector2> uvs = [], widths = [];
        List<int> indices = [];
        for (int blade = 0; blade < BladesPerTuft; blade++)
        {
            float around = Between(0f, Mathf.Tau), spread = 0.095f * MathF.Sqrt(Between(0f, 1f));
            Vector3 root = new(MathF.Cos(around) * spread, -0.005f, MathF.Sin(around) * spread);
            float yaw = Between(0f, Mathf.Tau), height = Between(0.045f, 0.09f), halfWidth = Between(0.004f, 0.0062f);
            Vector3 side = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), bend = new(-side.Z, 0f, side.X);
            float lean = height * Between(0.25f, 0.95f), tone = Between(0f, 1f);
            int first = vertices.Count;
            void Add(Vector3 centre, float width, float along)
            {
                vertices.Add(centre + side * width);
                normals.Add(bend);
                uvs.Add(new Vector2(tone, along));
                widths.Add(new Vector2(side.X, side.Z) * width);
            }
            Vector3 middle = root + bend * (lean * 0.35f) + Vector3.Up * (height * 0.65f);
            Add(root, -halfWidth, 0f);
            Add(root, halfWidth, 0f);
            Add(middle, -halfWidth * 0.75f, 0.6f);
            Add(middle, halfWidth * 0.75f, 0.6f);
            Add(root + bend * lean + Vector3.Up * height, 0f, 1f);
            indices.AddRange([first, first + 1, first + 2, first + 1, first + 3, first + 2, first + 2, first + 3, first + 4]);
        }
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = widths.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>
    /// Style 2 : touffe de 5 brins courbés (pied, milieu, haut, pointe : 5 triangles chacun), largeur effilée, couleur de sommet
    /// COLOR.r = position en travers (0 à 1) pour la nervure du brin.
    /// </summary>
    private static ArrayMesh CreateCurvedTuft()
    {
        const int blades = 5;
        Random random = new(47);
        float Between(float min, float max) => min + (float)random.NextDouble() * (max - min);
        List<Vector3> vertices = [], normals = [];
        List<Vector2> uvs = [], widths = [];
        List<Color> across = [];
        List<int> indices = [];
        float[] steps = [0f, 0.48f, 0.82f];
        for (int blade = 0; blade < blades; blade++)
        {
            float around = Between(0f, Mathf.Tau), spread = 0.11f * MathF.Sqrt(Between(0f, 1f));
            Vector3 root = new(MathF.Cos(around) * spread, -0.005f, MathF.Sin(around) * spread);
            float yaw = Between(0f, Mathf.Tau), height = Between(0.06f, 0.15f), halfWidth = Between(0.0045f, 0.0075f);
            Vector3 side = new(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), bend = new(-side.Z, 0f, side.X);
            float lean = height * Between(0.3f, 1.1f), tone = Between(0f, 1f);
            int first = vertices.Count;
            void Add(float t, float sign)
            {
                float width = halfWidth * (1f - 0.6f * MathF.Pow(t, 1.5f)) * sign;
                Vector3 centre = root + bend * (lean * t * t) + Vector3.Up * (height * (1f - 0.25f * t * t) * t);
                vertices.Add(centre + side * width);
                normals.Add(bend);
                uvs.Add(new Vector2(tone, t));
                widths.Add(new Vector2(side.X, side.Z) * width);
                across.Add(new Color(sign < 0f ? 0f : 1f, 0f, 0f));
            }
            foreach (float t in steps)
            {
                Add(t, -1f);
                Add(t, 1f);
            }
            vertices.Add(root + bend * lean + Vector3.Up * (height * 0.75f));
            normals.Add(bend);
            uvs.Add(new Vector2(tone, 1f));
            widths.Add(Vector2.Zero);
            across.Add(new Color(0.5f, 0f, 0f));
            for (int row = 0; row < 2; row++)
            {
                int a = first + row * 2;
                indices.AddRange([a, a + 1, a + 2, a + 1, a + 3, a + 2]);
            }
            indices.AddRange([first + 4, first + 5, first + 6]);
        }
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = across.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = widths.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
