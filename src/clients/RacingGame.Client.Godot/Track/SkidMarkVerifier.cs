using Godot;
using RacingGame.Host;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Godot.Track;

/// <summary>Scene fixture for the skid mark rendering check.</summary>
public partial class SkidMarkVerifier : Node3D
{
    private SkidMarkRenderer _renderer = null!;
    private IGameSession? _host;

    public override void _Ready()
    {
        _host = WetTrackVerifier.OpenHost("imola_2024");
        StageInfo stage = _host.Info.Stage;
        AddChild(StageCatalog.LoadVisual(stage.Id, _host.Info.StageScene!.VisualModel));
        AddChild(new DirectionalLight3D { RotationDegrees = new(-50, 30, 0) });
        RoadFrameInfo frame = stage.RoadFrameAt(stage.RoadLengthMeters * .25f);
        NVector3 center = new(frame.Center.X, frame.Center.Y, frame.Center.Z);
        NVector3 forward = new(frame.Forward.X, frame.Forward.Y, frame.Forward.Z);
        NVector3 side = new(-forward.Z, 0, forward.X);
        Vector3 godotCenter = new(center.X, center.Y, center.Z);
        Vector3 godotForward = new(forward.X, forward.Y, forward.Z);
        Camera3D camera = new() { Current = true, Far = 1500, Position = godotCenter - godotForward * 10 + Vector3.Up * 10 };
        AddChild(camera);
        camera.LookAt(godotCenter + godotForward * 4, Vector3.Up);
        _renderer = new SkidMarkRenderer();
        AddChild(_renderer);
        List<SkidPointView> points = [];
        for (int i = 0; i < 41; i++)
            for (int wheel = 0; wheel < 2; wheel++)
            {
                // A ribbon is a run of points with the same id; the wheel is the id modulo 4. Wheel 1 starts a new ribbon every 8 points.
                uint ribbon = (uint)(wheel == 1 ? 1 + 4 * (i / 8) : 0);
                points.Add(new SkidPointView
                {
                    Position = center + forward * (i * .25f) + side * (wheel * 1.5f), Normal = NVector3.UnitY,
                    Width = .3f, Intensity01 = .9f, RibbonId = ribbon
                });
            }
        _renderer.Drain(points.ToArray());
    }

    public override void _ExitTree() => _host?.Dispose();

    public int QuadCount() => _renderer.QuadCount;
}
