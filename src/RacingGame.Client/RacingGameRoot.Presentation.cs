using Godot;
using RacingGame.Client.Gameplay;
using RacingGame.Client.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client;

// HUD, weather line, rain and verification API: what the scene shows of the frame, apart from the nodes driven by the host.
public partial class RacingGameRoot
{
    /// <summary>Driver commands on the input HUD, as the host published them (the recorded ones during a replay).</summary>
    private void PresentInputs()
    {
        ref readonly InputsView inputs = ref _view.Inputs;
        _hud.PresentInputs(inputs.Steering01, inputs.Throttle01, inputs.Brake01, inputs.Clutch01, inputs.Handbrake01, inputs.InputHudVisible != 0);
    }

    private void PresentHud(double delta)
    {
        string transmission = _controls!.ActiveProfile.Transmission switch
        {
            RacingGame.Controls.TransmissionMode.Sequential => "Séquentielle",
            RacingGame.Controls.TransmissionMode.HPattern => "Boîte en H",
            _ => "Automatique"
        };
        _hud.Present(in _view, transmission, _controls.GearDiagnostic);
        PresentWeatherHud(in _view.Weather);
        for (int wheel = 0; wheel < 4; wheel++)
            _hud.PresentTireShape(wheel, in _view.Tyres.Shapes[wheel]);
        float appliedSteering = _view.Inputs.SteeringWheelRadians;
        float roadWheel = 0.5f * (_view.Wheels[0].SteerRadians + _view.Wheels[1].SteerRadians);
        _hud.PresentSteering(appliedSteering, _steeringLockRad, roadWheel);
        _hud.PresentSuspensionHub(_view.Inputs.SuspensionHubVisible != 0, in _view, delta);
    }

    /// <summary>HUD weather line: intensity, trend over 2 min, state of the track under the car and mounted compound; hidden without weather.</summary>
    private void PresentWeatherHud(in WeatherView weather)
    {
        if (weather.HudVisible == 0) { _hud.PresentWeather(null); return; }
        string compound = weather.TireCompound.Text();
        _hud.PresentWeather(MinimalHud.WeatherText(weather.HudIntensityPercent, (HostRainTrend)weather.HudTrend,
            (HostWaterLevel)weather.HudWaterLevel, compound.Length == 0 ? null : compound));
    }

    /// <summary>Rain around the camera and water on the windscreen, from the smoothed intensity of the weather (nothing without weather).</summary>
    private void PresentRain(in WeatherView weather, VehicleView car, double delta)
    {
        float intensity = weather.Rain01;
        car.SetRainRate(weather.RainRateMmPerHour);
        if (_rain is null) return;
        Vector3 position = _camera.GlobalPosition;
        Vector3 velocity = _hasCameraPosition && delta > 1e-4 ? (position - _lastCameraPosition) / (float)delta : Vector3.Zero;
        if (velocity.LengthSquared() > 150f * 150f) velocity = Vector3.Zero;
        _lastCameraPosition = position;
        _hasCameraPosition = true;
        var (carFromWorld, center, half) = car.RainRejectBox();
        _rain.Present(position, velocity, intensity, carFromWorld, center, half);
    }

    /// <summary>Verification API for tools/verify_rain_render.gd: imposes the rain intensity (0 to 1), or null to follow the weather.</summary>
    public void SetRainForVerification(float intensity01) => _host?.SetRainOverride(intensity01);

    /// <summary>Verification API for tools/capture_track_render.gd: imposes a quality preset (Bas, Moyen, Haut, Ultra) and applies it.</summary>
    public void SetQualityForVerification(string name)
    {
        if (!RenderQualitySettings.TryParse(name, out RenderQuality quality) || _weatherLook is null) return;
        RenderQualitySettings.Current = quality;
        RenderQualitySettings.Apply(GetViewport(), _weatherLook);
    }

    /// <summary>Verification API for tools/capture_track_render.gd: road length (x) and start station (y) of the stage, in metres.</summary>
    public Vector2 StageRangeForVerification() => _host is { } host ? new Vector2(host.Info.Stage.RoadLengthMeters, host.Info.Stage.StartStation) : Vector2.Zero;

    /// <summary>
    /// Verification API for tools/capture_track_render.gd: camera pose over the road. Station in metres (a fraction of the road length if below 1),
    /// offset in metres (positive to the left), height above the road centre, look-ahead distance and added pitch (negative looks down).
    /// </summary>
    public Transform3D RoadViewForVerification(float station, float offset, float height, float lookAhead, float pitchDeg)
    {
        if (_host is not { } host) return Transform3D.Identity;
        StageInfo stage = host.Info.Stage;
        float s = station < 1f ? station * stage.RoadLengthMeters : station;
        RoadFrameInfo here = stage.RoadFrameAt(s);
        RoadFrameInfo ahead = stage.RoadFrameAt(s + lookAhead);
        Vector3 forward = new(here.Forward.X, here.Forward.Y, here.Forward.Z);
        Vector3 left = Vector3.Up.Cross(forward).Normalized();
        Vector3 eye = new Vector3(here.Center.X, here.Center.Y, here.Center.Z) + left * offset + Vector3.Up * height;
        Vector3 target = new Vector3(ahead.Center.X, ahead.Center.Y, ahead.Center.Z) + Vector3.Up * height;
        Basis basis = Basis.LookingAt(target - eye, Vector3.Up);
        basis *= new Basis(Vector3.Right, Mathf.DegToRad(pitchDeg));
        return new Transform3D(basis, eye);
    }

    /// <summary>Verification API: state of the rain particles (visible, count, streak direction).</summary>
    public Godot.Collections.Dictionary RainState() => new()
    {
        ["raining"] = _rain?.Raining ?? false, ["particles"] = _rain?.ActiveParticles ?? 0, ["max"] = _rain?.MaxParticles ?? 0,
        ["intensity"] = _rain?.Intensity01 ?? 0f, ["direction"] = _rain?.StreakDirection ?? Vector3.Zero
    };
}
