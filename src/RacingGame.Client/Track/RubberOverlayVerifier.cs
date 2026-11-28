using Godot;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Client.Track;

/// <summary>Scene fixture used by tools/verify_rubber_overlay.gd.</summary>
public partial class RubberOverlayVerifier : Node3D
{
    private RubberOverlay _overlay = null!;
    private TrackRubberState _state = null!;
    private StageSetup _stage = null!;
    private Camera3D _camera = null!;
    private int _expected;

    public override void _Ready()
    {
        var (stage, visual) = StageCatalog.Load("imola_2024");
        _stage = stage;
        AddChild(visual);
        RubberGrid grid = new(stage.Course.Road.Length, 12f);
        for (int s = 0; s < grid.StationCells; s++)
            for (int l = 0; l < grid.LateralCells; l++)
            {
                float offset = -grid.HalfWidthMeters + 2 * grid.HalfWidthMeters * l / (grid.LateralCells - 1);
                int i = s * grid.LateralCells + l;
                grid.Rubber[i] = MathF.Abs(offset) < 2 ? .9f : 0;
                grid.Marbles[i] = offset > 4 && offset < 7 ? .9f : 0;
                grid.Debris[i] = offset < -4 && offset > -7 ? .9f : 0;
            }
        TrackRubberState state = new(stage.Course.Road, grid, new());
        _state = state;
        state.PublishIfDue(0);
        _expected = stage.Terrain.Triangles.Count(t => t.MaterialId is SurfaceMaterialId.Asphalt or SurfaceMaterialId.Curb);
        _overlay = new(stage, state);
        AddChild(_overlay);
        AddChild(new DirectionalLight3D { RotationDegrees = new(-50, 30, 0) });
        _camera = new Camera3D { Current = true, Far = 1500 };
        AddChild(_camera);
        SetView(0);
    }

    public int ExpectedTriangles() => _expected;
    public int OverlayTriangles() => _overlay.TriangleCount;
    public bool OverlayVisible() => _overlay.Visible;
    public bool DebrisChannelPresent() => _state.Latest is { Debris8.Length: > 0 } snapshot && snapshot.Debris8.Any(value => value > 0);

    public void SetView(int view)
    {
        RoadFrame frame = _stage.Course.Road.At(_stage.Course.Road.Length * (view == 0 ? .25f : .5f));
        Vector3 center = CoordinateConverter.ToGodotPosition(frame.Center);
        Vector3 forward = CoordinateConverter.ToGodotPosition(new(frame.Forward.X, frame.Forward.Y, 0));
        Vector3 side = new(-forward.Z, 0, forward.X);
        Vector3 target = center + side * (view == 0 ? 0 : 5);
        _camera.Position = target - forward * 16 + Vector3.Up * 12;
        _camera.LookAt(target, Vector3.Up);
    }
}
