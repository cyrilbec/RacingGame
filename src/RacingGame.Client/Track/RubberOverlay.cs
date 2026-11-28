using Godot;
using RacingGame.Physics.Track;
using RacingGame.Session;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Track;

/// <summary>Route-coordinate overlay. Godot resources are created only on the scene thread.</summary>
public partial class RubberOverlay : MeshInstance3D
{
    private const int MaxTextureWidth = 16384;
    private readonly record struct Vertex(NVector3 Position, NVector3 Normal, float Station, float Offset);
    private readonly TrackRubberState _state;
    private readonly Task<Vertex[]> _build;
    private ShaderMaterial? _material;
    private ImageTexture? _texture;
    private int _version = -1;
    private double _elapsed = .25;

    public int TriangleCount { get; private set; }
    public float Wetness { get; set; }

    public RubberOverlay()
    {
        _state = null!;
        _build = null!;
    }

    public RubberOverlay(StageSetup stage, TrackRubberState state)
    {
        _state = state;
        Name = "RubberOverlay";
        Visible = false;
        _build = Task.Run(() => Build(stage.Terrain.Triangles, stage.Course.Road));
    }

    public override void _Process(double delta)
    {
        if (_build == null) return;
        if (_material == null)
        {
            if (!_build.IsCompleted) return;
            if (_build.IsFaulted)
            {
                GD.PushError($"Rubber overlay construction failed: {_build.Exception}");
                SetProcess(false);
                return;
            }
            Install(_build.Result);
        }
        _material!.SetShaderParameter("wetness", Mathf.Clamp(Wetness, 0, 1));
        _elapsed += delta;
        RubberSnapshot? snapshot = _state.Latest;
        if (snapshot == null) { Visible = false; return; }
        if (_elapsed < .25 || snapshot.Version == _version) return;
        _elapsed = 0;
        Upload(snapshot);
    }

    private static Vertex[] Build(IReadOnlyList<TrackTriangle> triangles, RoadAlignment road)
    {
        List<Vertex> vertices = [];
        Dictionary<NVector3, RoadProjection> projections = [];
        RoadProjection Project(NVector3 p)
        {
            if (!projections.TryGetValue(p, out RoadProjection projection))
                projections.Add(p, projection = road.Project(new(p.X, p.Y)));
            return projection;
        }
        foreach (TrackTriangle triangle in triangles)
        {
            if (triangle.MaterialId is not (SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb)) continue;
            NVector3 normal = NVector3.Normalize(NVector3.Cross(triangle.B - triangle.A, triangle.C - triangle.A));
            if (normal.Z < 0) normal = -normal;
            RoadProjection a = Project(triangle.A), b = Project(triangle.B), c = Project(triangle.C);
            float max = Math.Max(a.Station, Math.Max(b.Station, c.Station));
            float min = Math.Min(a.Station, Math.Min(b.Station, c.Station));
            bool seam = max - min > road.Length * .5f;
            void Add(NVector3 p, RoadProjection projection) => vertices.Add(new(p + normal * .01f, normal,
                seam && projection.Station < road.Length * .5f ? projection.Station + road.Length : projection.Station,
                projection.Offset));
            Add(triangle.A, a); Add(triangle.B, b); Add(triangle.C, c);
        }
        return vertices.ToArray();
    }

    private void Install(Vertex[] vertices)
    {
        TriangleCount = vertices.Length / 3;
        Vector3[] positions = new Vector3[vertices.Length], normals = new Vector3[vertices.Length];
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            positions[i] = CoordinateConverter.ToGodotPosition(vertices[i].Position);
            normals[i] = CoordinateConverter.ToGodotPosition(vertices[i].Normal);
            uvs[i] = new(vertices[i].Station, vertices[i].Offset);
        }
        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
        ArrayMesh mesh = new();
        if (vertices.Length > 0) mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        Mesh = mesh;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Track/RubberOverlay.gdshader") };
        _material.SetShaderParameter("road_length", _state.Road.Length);
        MaterialOverride = _material;
        Visible = false;
    }

    private void Upload(RubberSnapshot snapshot)
    {
        int width = Math.Min(snapshot.StationCells, MaxTextureWidth);
        int blocks = (snapshot.StationCells + width - 1) / width;
        int height = checked(snapshot.LateralCells * blocks);
        byte[] pixels = new byte[checked(width * height * 3)];
        for (int s = 0; s < snapshot.StationCells; s++)
            for (int l = 0; l < snapshot.LateralCells; l++)
            {
                int cell = s * snapshot.LateralCells + l;
                int source = cell * 2;
                int target = ((s / width * snapshot.LateralCells + l) * width + s % width) * 3;
                pixels[target] = snapshot.Rg8[source];
                pixels[target + 1] = snapshot.Rg8[source + 1];
                pixels[target + 2] = snapshot.Debris8.Length == snapshot.StationCells * snapshot.LateralCells ? snapshot.Debris8[cell] : (byte)0;
            }
        using Image image = Image.CreateFromData(width, height, false, Image.Format.Rgb8, pixels);
        if (_texture == null || _texture.GetWidth() != width || _texture.GetHeight() != height)
            _texture = ImageTexture.CreateFromImage(image);
        else _texture.Update(image);
        _material!.SetShaderParameter("rubber_map", _texture);
        _material.SetShaderParameter("station_cells", snapshot.StationCells);
        _material.SetShaderParameter("lateral_cells", snapshot.LateralCells);
        _material.SetShaderParameter("texture_width", width);
        _material.SetShaderParameter("half_width", snapshot.HalfWidthMeters);
        _version = snapshot.Version;
        Visible = true;
    }
}
