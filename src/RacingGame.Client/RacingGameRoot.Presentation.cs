using Godot;
using RacingGame.Client.Gameplay;
using RacingGame.Client.Vehicle;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Client;

// HUD, weather line, rain and verification API: what the scene shows of the frame, apart from the nodes driven by the host.
public partial class RacingGameRoot
{
    /// <summary>Driver commands on the input HUD: the recorded ones during a replay, otherwise those just published.</summary>
    private void PresentInputs()
    {
        bool visible = _controls!.Service.InputHudVisible;
        if (_replayController is { } replay) replay.Present(visible, _hud);
        else
        {
            InputHudState inputs = _controls.Service.InputHud;
            _hud.PresentInputs(inputs.Steering, inputs.Throttle, inputs.Brake, inputs.Clutch, inputs.Handbrake, visible);
        }
    }

    private void PresentHud(GameHost host, in VehicleState state, in StageStatus stage, in VehiclePresentation presentation, double delta)
    {
        string transmission = _controls!.ActiveProfile.Transmission switch
        {
            RacingGame.Controls.TransmissionMode.Sequential => "Séquentielle",
            RacingGame.Controls.TransmissionMode.HPattern => "Boîte en H",
            _ => "Automatique"
        };
        _hud.Present(in state, stage, host.IsRunning, transmission, _controls.GearDiagnostic,
            presentation.TireTemperatureC is { } tireTemps ? new Godot.Vector4(tireTemps.X, tireTemps.Y, tireTemps.Z, tireTemps.W) : null,
            presentation.TireWear01 is { } tireWear ? new Godot.Vector4(tireWear.X, tireWear.Y, tireWear.Z, tireWear.W) : null,
            presentation.HasTireSpatialCells ? presentation.TireCells : null,
            presentation.TireOptimalTemperatureC is { } window ? new Godot.Vector4(window.X, window.Y, window.Z, window.W) : null,
            presentation.ActiveAero,
            presentation.TireFlatSpotDepthMm is { } flatSpotMm ? new Godot.Vector4(flatSpotMm.X, flatSpotMm.Y, flatSpotMm.Z, flatSpotMm.W) : null);
        PresentWeatherHud(host, in state, host.Presented.Latest.SimulationTimeSeconds);
        for (int wheel = 0; wheel < 4; wheel++)
            _hud.PresentTireShape(wheel, _car!.TryGetTireShape(wheel, out var tireShape, out var tireGeometry) ? tireShape : null, tireGeometry);
        float appliedSteering = _view.Inputs.SteeringWheelRadians;
        float roadWheel = presentation.WheelSteeringAnglesRad is { } wheelAngles
            ? 0.5f * (wheelAngles.X + wheelAngles.Y) : appliedSteering / _steeringRatio;
        _hud.PresentSteering(appliedSteering, _steeringLockRad, roadWheel);
        _hud.PresentSuspensionHub(_controls.Service.SuspensionHubVisible, presentation, state.Orientation, delta);
    }

    /// <summary>HUD weather line: intensity, trend over 2 min, state of the track under the car and mounted compound; hidden without weather.</summary>
    private void PresentWeatherHud(GameHost host, in VehicleState state, double simulatedSeconds)
    {
        var timeline = host.Conditions.Weather;
        var water = host.Water;
        if (timeline is null || (timeline.IsDry && water is null)) { _hud.PresentWeather(null); return; }
        float intensity = timeline.Evaluate(simulatedSeconds).Intensity;
        var level = RacingGame.Physics.Weather.TrackWaterLevel.Dry;
        if (water is { Latest: { } snapshot })
        {
            var projection = water.Road.Project(new System.Numerics.Vector2(state.PositionMeters.X, state.PositionMeters.Y));
            if (snapshot.Layout.TryLocate(projection.Station, projection.Offset, out int s, out int l, out _, out _))
                level = RacingGame.Physics.Weather.RainHudStatus.Classify(
                    RacingGame.Physics.Weather.RainHudStatus.DepthFromR8(snapshot.R8[s * snapshot.Layout.LateralCells + l]),
                    water.Settings.WetnessReferenceMeters);
            else
                level = RacingGame.Physics.Weather.RainHudStatus.Classify(snapshot.OffRoadDepthMeters, water.Settings.WetnessReferenceMeters);
        }
        _hud.PresentWeather(MinimalHud.WeatherText(intensity, RacingGame.Physics.Weather.RainHudStatus.Trend(timeline, simulatedSeconds),
            level, host.Conditions.TireCompound));
    }

    /// <summary>Rain around the camera and water on the windscreen, from the smoothed intensity of the weather (nothing without weather).</summary>
    private void PresentRain(float weatherRain01, VehicleView car, double delta)
    {
        float intensity = _forcedRain01 ?? weatherRain01;
        car.SetRainRate(RacingGame.Physics.Weather.RainIntensity.ToMillimetersPerHour(intensity * 100f));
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
    public void SetRainForVerification(float intensity01) => _forcedRain01 = intensity01 < 0f ? null : intensity01;

    /// <summary>Verification API: state of the rain particles (visible, count, streak direction).</summary>
    public Godot.Collections.Dictionary RainState() => new()
    {
        ["raining"] = _rain?.Raining ?? false, ["particles"] = _rain?.ActiveParticles ?? 0, ["max"] = _rain?.MaxParticles ?? 0,
        ["intensity"] = _rain?.Intensity01 ?? 0f, ["direction"] = _rain?.StreakDirection ?? Vector3.Zero
    };
}
