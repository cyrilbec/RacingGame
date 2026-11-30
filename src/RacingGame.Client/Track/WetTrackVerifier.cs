using Godot;
using RacingGame.Host;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Client.Assembly;
using RacingGame.Session.Replay;

namespace RacingGame.Client.Track;

/// <summary>Scene fixture used by tools/verify_wet_track.gd: Imola in three imposed states (dry, I 30 at equilibrium, I 100 with full basins).</summary>
public partial class WetTrackVerifier : Node3D
{
    private GameHost? _host;
    private StageInfo _stage = null!;
    private WeatherLook _look = null!;
    private RubberOverlay? _overlay;
    private Camera3D _camera = null!;
    private TrackWaterState? _water;
    private float _puddleStation, _puddleOffset, _puddleDepth;

    /// <summary>Fixture helper: composes (without starting) a host on the default vehicle and the given stage, dry unless weather is given.</summary>
    internal static GameHost OpenHost(string stageId, WeatherTimeline? weather = null, InitialTrackWater initialWater = InitialTrackWater.FromWeather, float rubberLevel = 0f)
    {
        GameHost host = GameHost.Create(new HostOptions
        {
            Content = GodotContentStore.Instance,
            VehicleId = "2024_porsche_992_gt3_r",
            StageId = stageId,
            RubberLevel = rubberLevel,
            Conditions = weather is null ? ReplayConditions.Dry : new ReplayConditions(weather, initialWater, null),
        });
        try { host.Compose(); }
        catch { host.Dispose(); throw; }
        return host;
    }

    public override void _Ready()
    {
        _host = OpenHost("imola_2024");
        _stage = _host.Info.Stage;
        Node3D visual = StageCatalog.LoadVisual(_stage.Id);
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
        _overlay = null; _water = null;
        WeatherTimeline weather = state switch
        {
            0 => WeatherTimeline.Dry,
            1 => WeatherPresets.Create(WeatherPreset.Constant, 30f, 0, 1),
            _ => WeatherPresets.Create(WeatherPreset.Constant, 100f, 0, 1),
        };
        InitialTrackWater initial = state switch { 0 => InitialTrackWater.Dry, 1 => InitialTrackWater.FromWeather, _ => InitialTrackWater.Soaked };
        _host?.Dispose();
        _host = OpenHost(_stage.Id, weather, initial);
        _stage = _host.Info.Stage;
        _water = _host.Water;
        if (_water == null) { _look.Apply(0, 0, 0); return; }
        _water.PublishIfDue(0);
        WaterSnapshot snapshot = _water.Latest!;
        _look.Apply(Mathf.Clamp((snapshot.CloudCover01 - .2f) / .8f, 0, 1), snapshot.Intensity / 100f, Mathf.Clamp(snapshot.OffRoadDepthMeters / .001f, 0, 1));
        FindDeepest(snapshot);
        _overlay = new RubberOverlay(_stage) { RainDensity01 = snapshot.Intensity / 100f };
        byte[] pixels = HostTextureFolding.FoldWater(snapshot.Layout.StationCells, snapshot.Layout.LateralCells, snapshot.R8, out int w, out int h);
        _overlay.ShowWater(_stage.Water!.Value, w, h, pixels, snapshot.Version);
        AddChild(_overlay);
    }

    private void FindDeepest(WaterSnapshot snapshot)
    {
        RoadGridLayout layout = snapshot.Layout;
        int best = 0;
        for (int i = 1; i < snapshot.R8.Length; i++) if (snapshot.R8[i] > snapshot.R8[best]) best = i;
        int s = best / layout.LateralCells, l = best % layout.LateralCells;
        _puddleStation = s * layout.LengthMeters / layout.StationCells;
        _puddleOffset = -layout.HalfWidthMeters + 2 * layout.HalfWidthMeters * l / (layout.LateralCells - 1);
        float v = snapshot.R8[best] / 255f;
        _puddleDepth = .005f * v * v;
    }

    public override void _ExitTree() => _host?.Dispose();

    public bool OverlayReady() => _water == null || _overlay is { Visible: true };
    public bool HasWater() => _water != null;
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
