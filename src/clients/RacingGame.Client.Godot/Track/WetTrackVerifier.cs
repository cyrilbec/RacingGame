using Godot;
using RacingGame.Host;
using RacingGame.Client.Godot.Assembly;

namespace RacingGame.Client.Godot.Track;

/// <summary>Scene fixture used by tools/godot/verify_wet_track.gd: Imola in three imposed states (dry, I 30 at equilibrium, I 100 with full basins).</summary>
public partial class WetTrackVerifier : Node3D
{
    private IGameSession? _host;
    private StageInfo _stage = null!;
    private WeatherLook _look = null!;
    private RubberOverlay? _overlay;
    private Camera3D _camera = null!;
    private bool _hasWater;
    private float _puddleStation, _puddleOffset, _puddleDepth;

    /// <summary>Fixture helper: composes (without starting) a host on the default vehicle and the given stage, dry unless weather is given.</summary>
    internal static IGameSession OpenHost(string stageId, HostConditions? conditions = null, float rubberLevel = 0f)
    {
        HostLaunch launch = new(HostEngine.Godot, "", GodotContentStore.Instance.UserDataDirectory, 0, HostAudio.None, false, false, null, GodotContentStore.Instance);
        SessionStart start = new("2024_porsche_992_gt3_r", stageId, RubberLevel: rubberLevel, Conditions: conditions ?? HostConditions.Dry);
        return ClientHost.Reopen(in launch).CreateSession(in start, default);
    }

    public override void _Ready()
    {
        _host = OpenHost("imola_2024");
        _stage = _host.Info.Stage;
        Node3D visual = StageCatalog.LoadVisual(_stage.Id, _host.Info.StageScene!.VisualModel);
        _look = WorldEnvironmentBuilder.Add(this);
        AddChild(_look);
        AddChild(visual);
        _camera = new Camera3D { Current = true, Far = 3000, Fov = 70 };
        AddChild(_camera);
    }

    /// <summary>0 dry, 1 I 30 at equilibrium, 2 I 100 with full basins.</summary>
    public void SetState(int state)
    {
        _overlay?.QueueFree();
        _overlay = null; _hasWater = false;
        HostConditions conditions = state switch
        {
            0 => new HostConditions(HostWeatherPreset.Dry, 0f, 0, 1d, HostInitialWater.Dry, null),
            1 => new HostConditions(HostWeatherPreset.Constant, 30f, 0, 1d, HostInitialWater.FromWeather, null),
            _ => new HostConditions(HostWeatherPreset.Constant, 100f, 0, 1d, HostInitialWater.Soaked, null),
        };
        _host?.Dispose();
        _host = OpenHost(_stage.Id, conditions);
        _stage = _host.Info.Stage;
        WaterFixture? water = _host.PublishWaterFixture();
        _hasWater = water != null;
        if (water == null) { _look.Apply(0, 0, 0); return; }
        _look.Apply(Mathf.Clamp((water.CloudCover01 - .2f) / .8f, 0, 1), water.Intensity / 100f, Mathf.Clamp(water.OffRoadDepthMeters / .001f, 0, 1));
        float v = water.DeepestR8 / 255f;
        _puddleStation = water.DeepestStationMeters;
        _puddleOffset = water.DeepestOffsetMeters;
        _puddleDepth = .005f * v * v;
        _overlay = new RubberOverlay(_stage) { RainDensity01 = water.Intensity / 100f };
        _overlay.ShowWater(_stage.Water!.Value, water.Width, water.Height, water.Pixels, water.Version);
        AddChild(_overlay);
    }

    public override void _ExitTree() => _host?.Dispose();

    public bool OverlayReady() => !_hasWater || _overlay is { Visible: true };
    public bool HasWater() => _hasWater;
    public int OverlayTriangles() => _overlay?.TriangleCount ?? 0;
    public float DeepestMillimeters() => _puddleDepth * 1000f;
    public float DeepestStation() => _puddleStation;
    public float DeepestOffset() => _puddleOffset;

    /// <summary>0 corner, 1 straight, 2 deepest puddle of the map.</summary>
    public void SetView(int view)
    {
        float length = _stage.RoadLengthMeters;
        float station = view switch { 0 => length * .25f, 1 => length * .5f, _ => _puddleStation };
        float offset = view == 2 ? _puddleOffset : 0;
        RoadFrameInfo frame = _stage.RoadFrameAt(station);
        Vector3 center = new(frame.Center.X, frame.Center.Y, frame.Center.Z);
        Vector3 forward = new(frame.Forward.X, frame.Forward.Y, frame.Forward.Z);
        Vector3 side = new(-forward.Z, 0, forward.X);
        Vector3 target = center + side * offset;
        _camera.Position = target - forward * (view == 1 ? 25 : 9) + Vector3.Up * (view == 1 ? 2.2f : 3.2f);
        _camera.LookAt(target + forward * (view == 1 ? 40 : 0), Vector3.Up);
    }
}
