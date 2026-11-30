using Godot;
using RacingGame.Host;
using RacingGame.Physics.Track;

namespace RacingGame.Client.Track;

/// <summary>Scene fixture used by tools/verify_rubber_overlay.gd.</summary>
public partial class RubberOverlayVerifier : Node3D
{
    private RubberOverlay _overlay = null!;
    private TrackRubberState _state = null!;
    private GameHost? _host;
    private StageInfo _stage = null!;
    private Camera3D _camera = null!;
    private int _expected;

    public override void _Ready()
    {
        _host = WetTrackVerifier.OpenHost("imola_2024", rubberLevel: 1f);
        StageInfo stage = _stage = _host.Info.Stage;
        AddChild(StageCatalog.LoadVisual(stage.Id));
        TrackRubberState state = _host.Rubber ?? throw new InvalidOperationException("No rubber state.");
        RubberGrid grid = state.Grid;
        for (int s = 0; s < grid.StationCells; s++)
            for (int l = 0; l < grid.LateralCells; l++)
            {
                float offset = -grid.HalfWidthMeters + 2 * grid.HalfWidthMeters * l / (grid.LateralCells - 1);
                int i = s * grid.LateralCells + l;
                grid.Rubber[i] = MathF.Abs(offset) < 2 ? .9f : 0;
                grid.Marbles[i] = offset > 4 && offset < 7 ? .9f : 0;
                grid.Debris[i] = offset < -4 && offset > -7 ? .9f : 0;
            }
        _state = state;
        state.PublishIfDue(0);
        _expected = stage.OverlayMesh.GetAwaiter().GetResult().Indices.Length / 3;
        _overlay = new(stage);
        if (state.Latest is { } snapshot)
        {
            byte[] pixels = HostTextureFolding.FoldRubber(snapshot.StationCells, snapshot.LateralCells, snapshot.Rg8, snapshot.Debris8, out int w, out int h);
            _overlay.ShowRubber(snapshot.StationCells, snapshot.LateralCells, snapshot.HalfWidthMeters, w, h, pixels, snapshot.Version);
        }
        AddChild(_overlay);
        AddChild(new DirectionalLight3D { RotationDegrees = new(-50, 30, 0) });
        _camera = new Camera3D { Current = true, Far = 1500 };
        AddChild(_camera);
        SetView(0);
    }

    public override void _ExitTree() => _host?.Dispose();

    public int ExpectedTriangles() => _expected;
    public int OverlayTriangles() => _overlay.TriangleCount;
    public bool OverlayVisible() => _overlay.Visible;
    public bool DebrisChannelPresent() => _state.Latest is { Debris8.Length: > 0 } snapshot && snapshot.Debris8.Any(value => value > 0);

    public void SetView(int view)
    {
        RoadFrameInfo frame = _stage.RoadFrameAt(_stage.RoadLengthMeters * (view == 0 ? .25f : .5f));
        Vector3 center = new(frame.Center.X, frame.Center.Y, frame.Center.Z);
        Vector3 forward = new(frame.Forward.X, frame.Forward.Y, frame.Forward.Z);
        Vector3 side = new(-forward.Z, 0, forward.X);
        Vector3 target = center + side * (view == 0 ? 0 : 5);
        _camera.Position = target - forward * 16 + Vector3.Up * 12;
        _camera.LookAt(target, Vector3.Up);
    }
}
