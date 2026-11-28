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
    private readonly TrackRubberState? _state;
    private readonly TrackWaterState? _water;
    private readonly float _roadLength;
    private readonly Task<Vertex[]> _build;
    private ShaderMaterial? _material;
    private ImageTexture? _texture, _waterTexture;
    private int _version = -1, _waterVersion = -1;
    private double _elapsed = .25, _waterElapsed = .25;
    private bool _rubberShown, _waterShown;

    public int TriangleCount { get; private set; }
    public float Wetness { get; set; }

    public RubberOverlay()
    {
        _state = null!;
        _build = null!;
    }

    /// <summary>Overlay of the road: rubber, marbles and debris (state) and water (water); either may be missing.</summary>
    public RubberOverlay(StageSetup stage, TrackRubberState? state, TrackWaterState? water = null)
    {
        _state = state;
        _water = water;
        _roadLength = stage.Course.Road.Length;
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
        _waterElapsed += delta;
        RubberSnapshot? snapshot = _state?.Latest;
        if (snapshot != null && _elapsed >= .25 && snapshot.Version != _version)
        {
            _elapsed = 0;
            Upload(snapshot);
        }
        WaterSnapshot? water = _water?.Latest;
        if (water != null)
        {
            _material.SetShaderParameter("rain_density", Mathf.Clamp(water.Intensity / 100f, 0, 1));
            if (_waterElapsed >= .25 && water.Version != _waterVersion)
            {
                _waterElapsed = 0;
                UploadWater(water);
            }
        }
        else if (_waterShown) { _material.SetShaderParameter("has_water", false); _waterShown = false; _waterVersion = -1; }
        if (snapshot == null && _rubberShown) { _material.SetShaderParameter("has_rubber", false); _rubberShown = false; _version = -1; }
        Visible = _rubberShown || _waterShown;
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
        _material.SetShaderParameter("road_length", _roadLength);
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
        _material.SetShaderParameter("has_rubber", true);
        _version = snapshot.Version;
        _rubberShown = true;
    }

    /// <summary>R8 water map, folded in blocks of at most 16 384 stations like the rubber map.</summary>
    private void UploadWater(WaterSnapshot snapshot)
    {
        RoadGridLayout layout = snapshot.Layout;
        int width = Math.Min(layout.StationCells, MaxTextureWidth);
        int blocks = (layout.StationCells + width - 1) / width;
        int height = checked(layout.LateralCells * blocks);
        byte[] pixels = new byte[checked(width * height)];
        for (int s = 0; s < layout.StationCells; s++)
            for (int l = 0; l < layout.LateralCells; l++)
                pixels[((s / width * layout.LateralCells + l) * width) + s % width] = snapshot.R8[s * layout.LateralCells + l];
        using Image image = Image.CreateFromData(width, height, false, Image.Format.R8, pixels);
        if (_waterTexture == null || _waterTexture.GetWidth() != width || _waterTexture.GetHeight() != height)
            _waterTexture = ImageTexture.CreateFromImage(image);
        else _waterTexture.Update(image);
        _material!.SetShaderParameter("water_map", _waterTexture);
        _material.SetShaderParameter("water_station_cells", layout.StationCells);
        _material.SetShaderParameter("water_lateral_cells", layout.LateralCells);
        _material.SetShaderParameter("water_texture_width", width);
        _material.SetShaderParameter("water_half_width", layout.HalfWidthMeters);
        _material.SetShaderParameter("wetness_reference", _water!.Settings.WetnessReferenceMeters);
        _material.SetShaderParameter("has_water", true);
        _waterVersion = snapshot.Version;
        _waterShown = true;
    }
}
