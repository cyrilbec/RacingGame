using Godot;
using RacingGame.Client.Godot.Gameplay;
using RacingGame.Client.Godot.Track;
using RacingGame.Client.Godot.Vehicle;
using RacingGame.Host;

namespace RacingGame.Client.Godot;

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
        string transmission = _view.Transmission switch
        {
            1 => "Séquentielle",
            2 => "Boîte en H",
            _ => "Automatique"
        };
        _hud.Present(in _view, transmission, _host!.Buffers.GearDiagnostic);
        PresentWeatherHud(in _view.Weather);
        for (int wheel = 0; wheel < 4; wheel++)
            _hud.PresentTireShape(wheel, in _view.Tyres.Shapes[wheel]);
        float appliedSteering = _view.Inputs.SteeringWheelRadians;
        float roadWheel = 0.5f * (_view.Wheels[0].SteerRadians + _view.Wheels[1].SteerRadians);
        _hud.PresentPause(_view.PauseState, _view.ResumeCountdown);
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
    private void PresentRain(in WeatherView weather, float windscreenSprayKgPerM2PerS, VehicleView car, double delta)
    {
        float intensity = weather.Rain01;
        car.SetRainRate(weather.RainRateMmPerHour);
        car.SetWindscreenSpray(windscreenSprayKgPerM2PerS);
        if (_rain is null) return;
        Vector3 position = _camera.GlobalPosition;
        Vector3 velocity = _hasCameraPosition && delta > 1e-4 ? (position - _lastCameraPosition) / (float)delta : Vector3.Zero;
        if (velocity.LengthSquared() > 150f * 150f) velocity = Vector3.Zero;
        _lastCameraPosition = position;
        _hasCameraPosition = true;
        var (carFromWorld, center, half) = car.RainRejectBox();
        _rain.Present(position, velocity, intensity, carFromWorld, center, half);
    }

    /// <summary>Verification API for tools/godot/verify_rain_render.gd: imposes the rain intensity (0 to 1), or null to follow the weather.</summary>
    public void SetRainForVerification(float intensity01) => _host?.SetRainOverride(intensity01);

    private float _heatHazeOverride = -1f;

    /// <summary>
    /// Heat haze (plan 37, prompt 14, contrat-post.md): hot, sunny and dry weather, 0 to 1.
    /// (AirTemperatureC - 18) / 17 x SunEnergy / 1.4 x (1 - OffRoadWetness) x (1 - Rain01), each factor clamped.
    /// </summary>
    private float HeatHaze01(in WeatherView weather)
    {
        if (_heatHazeOverride >= 0f) return _heatHazeOverride;
        return Mathf.Clamp((weather.AirTemperatureC - 18f) / 17f, 0f, 1f)
            * Mathf.Clamp(weather.Look.SunEnergy / 1.4f, 0f, 1f)
            * (1f - Mathf.Clamp(weather.Look.OffRoadWetness, 0f, 1f))
            * (1f - Mathf.Clamp(weather.Rain01, 0f, 1f));
    }

    /// <summary>Verification API for tools/godot/capture_track_render.gd: imposes the heat haze (0 to 1) in place of the computed one; a negative value follows the weather again.</summary>
    public void SetHeatHazeForVerification(float heat) => _heatHazeOverride = heat;

    /// <summary>Verification API for tools/godot/capture_track_render.gd: the compositor of the game camera, to share it with the capture camera (null without effects).</summary>
    public Compositor? PostCompositorForVerification() => _postChain?.Compositor;

    /// <summary>Verification API for tools/godot/capture_track_render.gd: imposes a quality preset (Bas, Moyen, Haut, Ultra) and applies it.</summary>
    public void SetQualityForVerification(string name)
    {
        if (!RenderQualitySettings.TryParse(name, out RenderQuality quality) || _weatherLook is null) return;
        RenderQualitySettings.Current = quality;
        RenderQualitySettings.Apply(GetViewport(), _weatherLook);
        _postChain?.Install();
    }

    /// <summary>
    /// Verification API for tools/godot/capture_track_render.gd: diagnostic of the road state, "coordonnees" (stripes of the road coordinates, plus the
    /// numeric check of UV2) or "classement" (road green, kerbs blue), anything else switches it off.
    /// </summary>
    public void SetRenderDebugForVerification(string mode)
    {
        if (_host is not { } host) return;
        int value = mode switch { "coordonnees" => 1, "classement" => 2, _ => 0 };
        _roadState ??= new RoadStateTextures(host.Info.Stage);
        _roadState.SetDebugMode(value);
        // "lointain" : ombres lointaines (occlusion x fondu) en niveaux de gris.
        _postChain?.SetFarDebug(mode == "lointain");
        // "grains" : gomme, billes et débris peints par bandes de décalage (billes hors trace, débris près des bords) pour juger RoadScatter.
        if (mode == "grains")
            host.PaintRubberFixture(offset => (MathF.Abs(offset) < 2f ? 1f : .3f, MathF.Abs(offset) is > 2f and < 6f ? 1f : .1f, MathF.Abs(offset) > 5f ? .8f : 0f));
        if (value == 1) CheckRoadCoordinates(host.Info.Stage);
    }

    private const float RoadUvToleranceMeters = 0.15f;
    // Contract: 0.5 m. Beyond ~0.1 m the nearest overlay vertex is another vertex (the overlay keeps fewer), and the gap measures the distance between them, not the UV2.
    private const float RoadUvMatchMeters = 0.1f;

    /// <summary>
    /// Compares the baked UV2 station of 500 road vertices with the station of the nearest vertex of the overlay mesh (within <see cref="RoadUvMatchMeters"/>), modulo the road length;
    /// prints "ROADUV ecart p95=..." and reports an error above <see cref="RoadUvToleranceMeters"/>.
    /// </summary>
    private void CheckRoadCoordinates(StageInfo stage)
    {
        List<(Vector3 World, float Station)> vertices = [];
        Stack<Node> nodes = new([_stageVisual!]);
        while (nodes.Count > 0)
        {
            Node node = nodes.Pop();
            foreach (Node child in node.GetChildren()) nodes.Push(child);
            if (node is not MeshInstance3D { Mesh: { } mesh } instance) continue;
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                Material? material = instance.GetSurfaceOverrideMaterial(surface) ?? mesh.SurfaceGetMaterial(surface);
                if (material is not ShaderMaterial shader
                    || !(shader.Shader?.ResourcePath.EndsWith("RoadSurface.gdshader") == true || shader.GetShaderParameter("road_state").AsBool())) continue;
                global::Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
                if (arrays[(int)global::Godot.Mesh.ArrayType.Vertex].AsVector3Array() is not { Length: > 0 } positions
                    || arrays[(int)global::Godot.Mesh.ArrayType.TexUV2].AsVector2Array() is not { } uv2 || uv2.Length != positions.Length) continue;
                Transform3D toWorld = instance.GlobalTransform;
                for (int i = 0; i < positions.Length; i++)
                    if (uv2[i].Y < 500f && (uv2[i].X != 0f || uv2[i].Y != 0f)) vertices.Add((toWorld * positions[i], uv2[i].X));
            }
        }
        OverlayMeshInfo overlay = stage.OverlayMesh.GetAwaiter().GetResult();
        float length = stage.RoadLengthMeters;
        Random random = new(37);
        List<float> gaps = [];
        for (int sample = 0; sample < 500 && vertices.Count > 0; sample++)
        {
            (Vector3 world, float station) = vertices[random.Next(vertices.Count)];
            float best = RoadUvMatchMeters * RoadUvMatchMeters;
            int nearest = -1;
            for (int i = 0; i < overlay.Positions.Length; i++)
            {
                float dx = overlay.Positions[i].X - world.X, dy = overlay.Positions[i].Y - world.Y, dz = overlay.Positions[i].Z - world.Z;
                float squared = dx * dx + dy * dy + dz * dz;
                if (squared < best) { best = squared; nearest = i; }
            }
            if (nearest < 0) continue;
            float gap = MathF.Abs(station - overlay.Uvs[nearest].X) % length;
            gaps.Add(MathF.Min(gap, length - gap));
        }
        gaps.Sort();
        float p95 = gaps.Count == 0 ? float.PositiveInfinity : gaps[Math.Min(gaps.Count - 1, (int)MathF.Ceiling(.95f * gaps.Count) - 1)];
        GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"ROADUV ecart p95={p95:F3} m n={gaps.Count}"));
        if (!(p95 <= RoadUvToleranceMeters))
            GD.PushError($"ROADUV: p95 above {RoadUvToleranceMeters} m (UV2 compression or glbToIso).");
    }

    /// <summary>Verification API for tools/godot/capture_track_render.gd: road length (x) and start station (y) of the stage, in metres.</summary>
    public Vector2 StageRangeForVerification() => _host is { } host ? new Vector2(host.Info.Stage.RoadLengthMeters, host.Info.Stage.StartStation) : Vector2.Zero;

    /// <summary>
    /// Verification API for tools/godot/capture_track_render.gd: camera pose over the road. Station in metres (a fraction of the road length if below 1),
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

    /// <summary>
    /// Verification API for tools/godot/bake_far_height.gd (plan 37, prompt 20): bakes far_height.bin of the loaded stage into <paramref name="packageDirectory"/>
    /// (absolute), re-reads it and checks the height at the start station against the road. Returns "ok" or "echec", the FARHEIGHT journal line
    /// and the check detail.
    /// </summary>
    public global::Godot.Collections.Dictionary BakeFarHeightForVerification(string packageDirectory, string previewPath)
    {
        global::Godot.Collections.Dictionary result = new() { ["ok"] = false, ["line"] = "", ["detail"] = "" };
        if (_host is not { } host) { result["detail"] = "hôte absent"; return result; }
        try
        {
            StageInfo stage = host.Info.Stage;
            string path = System.IO.Path.Combine(packageDirectory, FarHeightBaker.FileName);
            FarHeightResult baked = FarHeightBaker.Bake(this, path, previewPath, node => node is VehicleView or OpponentVehicleView);
            result["line"] = baked.Line(stage.Id);
            RoadFrameInfo start = stage.RoadFrameAt(stage.StartStation);
            string? failure = FarHeightBaker.Verify(path, start.Center.X, start.Center.Z, start.Center.Y, out string detail);
            result["ok"] = failure is null;
            result["detail"] = failure ?? detail;
        }
        catch (Exception exception)
        {
            result["detail"] = exception.GetBaseException().Message;
        }
        return result;
    }

    /// <summary>Verification API: state of the rain particles (visible, count, streak direction).</summary>
    public global::Godot.Collections.Dictionary RainState() => new()
    {
        ["raining"] = _rain?.Raining ?? false, ["particles"] = _rain?.ActiveParticles ?? 0, ["max"] = _rain?.MaxParticles ?? 0,
        ["intensity"] = _rain?.Intensity01 ?? 0f, ["direction"] = _rain?.StreakDirection ?? Vector3.Zero
    };

    /// <summary>Verification API for tools/godot/verify_tire_emissions.gd: mist instances drawn and bow/jet particles emitted by the spray view.</summary>
    public global::Godot.Collections.Dictionary SprayState() => new()
    {
        ["exists"] = _spray is not null, ["visible_puffs"] = _spray?.VisiblePuffs ?? 0, ["emitted"] = _spray?.EmittedCount ?? 0
    };
}
