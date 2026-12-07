using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Route-coordinate overlay. Godot resources are created only on the scene thread.</summary>
public partial class RubberOverlay : MeshInstance3D
{
    private readonly StageInfo _stage = null!;
    private readonly RoadStateTextures _state = null!;
    private ShaderMaterial? _material;
    private Action? _pending;

    public int TriangleCount { get; private set; }

    /// <summary>Banc de vérification : partie composée sans <c>Tick</c>, l'hôte n'écrit pas <see cref="StageInfo.OverlayReady"/>.</summary>
    internal bool WithoutTick { get; init; }
    public float Wetness { get => _state.Wetness; set => _state.Wetness = value; }
    /// <summary>Rain density 0 to 1 sent to the shader (weather intensity / 100, set by the scene).</summary>
    public float RainDensity01 { get => _state.RainDensity01; set => _state.RainDensity01 = value; }

    public RubberOverlay()
    {
    }

    /// <summary>
    /// Repli de la route : maillage, grilles de gomme et d'eau viennent de <see cref="SessionInfo.Stage"/>. Les cartes sont lues dans les
    /// uniformes globaux de <paramref name="state"/> (celui de la scène) ; sans lui, la surcouche publie les siens (fixtures).
    /// </summary>
    internal RubberOverlay(StageInfo stage, RoadStateTextures? state = null)
    {
        _stage = stage;
        _state = state ?? new RoadStateTextures(stage);
        OwnsState = state is null;
        Name = "RubberOverlay";
        Visible = false;
    }

    private bool OwnsState { get; }

    public override void _Process(double delta)
    {
        if (_stage == null) return;
        if (_material == null)
        {
            if (_stage.OverlayMesh.IsFaulted)
            {
                GD.PushError($"Rubber overlay construction failed: {_stage.OverlayMesh.Exception}");
                SetProcess(false);
                return;
            }
            if (!(WithoutTick ? _stage.OverlayMesh.IsCompletedSuccessfully : _stage.OverlayReady)) return;
            Install(_stage.OverlayMesh.Result);
        }
        _pending?.Invoke();
        _pending = null;
        Visible = _state.RubberShown || _state.WaterShown;
    }

    /// <summary>Si la surcouche possède son état : lit les cartes comme <see cref="RoadStateTextures.Present"/> (à appeler après <see cref="IGameSession.Tick"/>).</summary>
    internal void Present(in FrameView view, IHostBuffers buffers, double delta)
    {
        if (OwnsState) _state.Present(in view, buffers, delta);
    }

    /// <summary>Fixture API: shows a ready RGB8 rubber texture once the mesh is built.</summary>
    internal void ShowRubber(int stationCells, int lateralCells, float halfWidthMeters, int width, int height, byte[] rgb8, int version) =>
        _pending += () => _state.UploadRubber(stationCells, lateralCells, halfWidthMeters, width, height, rgb8, version);

    /// <summary>Fixture API: shows a ready R8 water texture once the mesh is built.</summary>
    internal void ShowWater(WaterGridInfo grid, int width, int height, byte[] r8, int version) => _pending += () => _state.UploadWater(grid, width, height, r8, version);

    private void Install(OverlayMeshInfo data)
    {
        TriangleCount = data.Indices.Length / 3;
        Vector3[] positions = new Vector3[data.Positions.Length], normals = new Vector3[data.Positions.Length];
        Vector2[] uvs = new Vector2[data.Positions.Length];
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = new(data.Positions[i].X, data.Positions[i].Y, data.Positions[i].Z);
            normals[i] = new(data.Normals[i].X, data.Normals[i].Y, data.Normals[i].Z);
            uvs[i] = new(data.Uvs[i].X, data.Uvs[i].Y);
        }
        global::Godot.Collections.Array arrays = [];
        arrays.Resize((int)global::Godot.Mesh.ArrayType.Max);
        arrays[(int)global::Godot.Mesh.ArrayType.Vertex] = positions;
        arrays[(int)global::Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)global::Godot.Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)global::Godot.Mesh.ArrayType.Index] = data.Indices;
        ArrayMesh mesh = new();
        if (data.Indices.Length > 0) mesh.AddSurfaceFromArrays(global::Godot.Mesh.PrimitiveType.Triangles, arrays);
        Mesh = mesh;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Track/RubberOverlay.gdshader") };
        MaterialOverride = _material;
        Visible = false;
    }
}
