using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>Scene fixture used by tools/godot/verify_rubber_overlay.gd.</summary>
public partial class RubberOverlayVerifier : Node3D
{
    private RubberOverlay _overlay = null!;
    private bool _debrisPresent;
    private IGameSession? _host;
    private StageInfo _stage = null!;
    private Camera3D _camera = null!;
    private int _expected;

    public override void _Ready()
    {
        _host = WetTrackVerifier.OpenHost("imola_2024", rubberLevel: 1f);
        StageInfo stage = _stage = _host.Info.Stage;
        AddChild(StageVisualLoader.Load(stage.Id, _host.Info.StageScene!.VisualModel));
        RubberFixture fixture = _host.PaintRubberFixture(offset => new RubberSample(
            MathF.Abs(offset) < 2 ? .9f : 0,
            offset > 4 && offset < 7 ? .9f : 0,
            offset < -4 && offset > -7 ? .9f : 0)) ?? throw new InvalidOperationException("No rubber state.");
        _debrisPresent = fixture.HasDebris;
        _expected = stage.OverlayMesh.GetAwaiter().GetResult().Indices.Length / 3;
        _overlay = new(stage) { WithoutTick = true };
        _overlay.ShowRubber(fixture.StationCells, fixture.LateralCells, fixture.HalfWidthMeters, fixture.Width, fixture.Height, fixture.Pixels, fixture.Version);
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
    public bool DebrisChannelPresent() => _debrisPresent;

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
