using Godot;
using RacingGame.Frontend.Track;
using RacingGame.Host;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Client.Track;

/// <summary>Route-coordinate overlay. Godot resources are created only on the scene thread.</summary>
public partial class RubberOverlay : MeshInstance3D
{
    private readonly TrackRubberState? _state;
    private readonly TrackWaterState? _water;
    private readonly float _roadLength;
    private readonly Task<RubberOverlayMesh> _build;
    private ShaderMaterial? _material;
    private ImageTexture? _texture, _waterTexture;
    private int _version = -1, _waterVersion = -1;
    private double _elapsed = .25, _waterElapsed = .25;
    private bool _rubberShown, _waterShown;

    public int TriangleCount { get; private set; }
    public float Wetness { get; set; }

    /// <summary>Vrai quand les cartes viennent de <see cref="HostBuffers"/> (<see cref="Present"/>) et non des états du solveur.</summary>
    internal bool HostDriven { get; init; }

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
        _build = Task.Run(() => RubberOverlayGeometry.Build(stage.Terrain.Triangles, stage.Course.Road));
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
        if (HostDriven)
        {
            if (_water?.Latest is { } current) _material.SetShaderParameter("rain_density", Mathf.Clamp(current.Intensity / 100f, 0, 1));
            Visible = _rubberShown || _waterShown;
            return;
        }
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

    /// <summary>
    /// Cartes de gomme et d'eau lues dans <paramref name="buffers"/> quand leur révision change (au plus tous les 0,25 s, comme avant) ;
    /// à appeler à chaque image après <see cref="GameHost.Tick"/>. Sans effet avant la fin de la construction du maillage.
    /// </summary>
    internal void Present(in FrameView view, HostBuffers buffers, double delta)
    {
        _elapsed += delta;
        _waterElapsed += delta;
        if (_material == null) return;
        if (_state is { Grid: var grid } && view.Ground.RubberRevision != 0)
        {
            if (_elapsed >= .25 && (int)view.Ground.RubberRevision != _version)
            {
                _elapsed = 0;
                int cells = grid.StationCells * grid.LateralCells;
                ReadOnlySpan<byte> bytes = buffers.RubberBytes;
                if (bytes.Length >= cells * 2)
                    UploadRubber(grid.StationCells, grid.LateralCells, grid.HalfWidthMeters, bytes[..(cells * 2)], bytes[(cells * 2)..],
                        (int)view.Ground.RubberRevision);
            }
        }
        else if (_rubberShown) { _material.SetShaderParameter("has_rubber", false); _rubberShown = false; _version = -1; }
        if (_water is { Layout: var layout })
        {
            if (view.Ground.WaterRevision != 0 && _waterElapsed >= .25 && (int)view.Ground.WaterRevision != _waterVersion)
            {
                _waterElapsed = 0;
                ReadOnlySpan<byte> bytes = buffers.WaterBytes;
                if (bytes.Length >= layout.StationCells * layout.LateralCells) UploadWater(layout, bytes, (int)view.Ground.WaterRevision);
            }
        }
        else if (_waterShown) { _material.SetShaderParameter("has_water", false); _waterShown = false; _waterVersion = -1; }
    }

    private void Install(RubberOverlayMesh data)
    {
        TriangleCount = data.Indices.Length / 3;
        Vector3[] positions = new Vector3[data.Positions.Length], normals = new Vector3[data.Positions.Length];
        Vector2[] uvs = new Vector2[data.Positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = CoordinateConverter.ToGodotPosition(data.Positions[i]);
            normals[i] = CoordinateConverter.ToGodotPosition(data.Normals[i]);
            uvs[i] = new(data.Uvs[i].X, data.Uvs[i].Y);
        }
        Godot.Collections.Array arrays = [];
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = positions;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Godot.Mesh.ArrayType.Index] = data.Indices;
        ArrayMesh mesh = new();
        if (data.Indices.Length > 0) mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        Mesh = mesh;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Track/RubberOverlay.gdshader") };
        _material.SetShaderParameter("road_length", _roadLength);
        MaterialOverride = _material;
        Visible = false;
    }

    private void Upload(RubberSnapshot snapshot) =>
        UploadRubber(snapshot.StationCells, snapshot.LateralCells, snapshot.HalfWidthMeters, snapshot.Rg8, snapshot.Debris8, snapshot.Version);

    private void UploadRubber(int stationCells, int lateralCells, float halfWidthMeters, ReadOnlySpan<byte> rg8, ReadOnlySpan<byte> debris8,
        int version)
    {
        byte[] pixels = RubberOverlayGeometry.FoldRubber(stationCells, lateralCells, rg8, debris8, out int width, out int height);
        using Image image = Image.CreateFromData(width, height, false, Image.Format.Rgb8, pixels);
        if (_texture == null || _texture.GetWidth() != width || _texture.GetHeight() != height)
            _texture = ImageTexture.CreateFromImage(image);
        else _texture.Update(image);
        _material!.SetShaderParameter("rubber_map", _texture);
        _material.SetShaderParameter("station_cells", stationCells);
        _material.SetShaderParameter("lateral_cells", lateralCells);
        _material.SetShaderParameter("texture_width", width);
        _material.SetShaderParameter("half_width", halfWidthMeters);
        _material.SetShaderParameter("has_rubber", true);
        _version = version;
        _rubberShown = true;
    }

    /// <summary>R8 water map, folded in blocks of at most 16 384 stations like the rubber map.</summary>
    private void UploadWater(WaterSnapshot snapshot) => UploadWater(snapshot.Layout, snapshot.R8, snapshot.Version);

    private void UploadWater(RoadGridLayout layout, ReadOnlySpan<byte> r8, int version)
    {
        byte[] pixels = RubberOverlayGeometry.FoldWater(layout.StationCells, layout.LateralCells, r8, out int width, out int height);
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
        _waterVersion = version;
        _waterShown = true;
    }
}
