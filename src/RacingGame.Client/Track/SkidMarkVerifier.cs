using Godot;
using RacingGame.Host;
using RacingGame.Physics.Track;
using RacingGame.Session;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;

namespace RacingGame.Client.Track;

/// <summary>Scene fixture for the skid mark rendering check.</summary>
public partial class SkidMarkVerifier : Node3D
{
    private SkidMarkRenderer _renderer = null!;

    public override void _Ready()
    {
        var stage = HostSettings.LoadStageSetup(Assembly.GodotContentStore.Instance, "imola_2024");
        AddChild(StageCatalog.LoadVisual("imola_2024"));
        AddChild(new DirectionalLight3D { RotationDegrees = new(-50, 30, 0) });
        RoadFrame frame = stage.Course.Road.At(stage.Course.Road.Length * .25f);
        NVector3 forward = new(frame.Forward.X, frame.Forward.Y, 0);
        NVector3 side = new(-forward.Y, forward.X, 0);
        Vector3 center = CoordinateConverter.ToGodotPosition(frame.Center);
        Vector3 godotForward = CoordinateConverter.ToGodotPosition(forward);
        Camera3D camera = new() { Current = true, Far = 1500, Position = center - godotForward * 10 + Vector3.Up * 10 };
        AddChild(camera);
        camera.LookAt(center + godotForward * 4, Vector3.Up);
        _renderer = new SkidMarkRenderer();
        AddChild(_renderer);
        SkidMarkQueue queue = new();
        for (int i = 0; i < 41; i++)
            for (int wheel = 0; wheel < 2; wheel++)
            {
                bool start = i == 0 || (wheel == 1 && i % 8 == 0);
                NVector3 position = frame.Center + forward * (i * .25f) + side * (wheel * 1.5f);
                queue.TryEnqueue(new SkidMarkSample(1, wheel, position, NVector3.UnitZ,
                    new NVector2(forward.X, forward.Y), .3f, .9f, false, start));
            }
        _renderer.Drain(queue);
    }

    public int QuadCount() => _renderer.QuadCount;
}
