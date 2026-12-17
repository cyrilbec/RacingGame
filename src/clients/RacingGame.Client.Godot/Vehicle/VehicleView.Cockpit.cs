using Godot;
using RacingGame.Client.Godot.Assembly;
using RacingGame.Host;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;
using NVector4 = System.Numerics.Vector4;

namespace RacingGame.Client.Godot.Vehicle;

/// <summary>Cockpit of the view: mirrors, wiper, plush, window net, driver motion and cabin probe.</summary>
public partial class VehicleView
{
    internal void ConfigureMirrorEnvironment(WeatherLook look) => _mirrors?.ConfigureEnvironment(look);

    /// <summary>Renders the model's mirrors for the viewer's eye (world space); off, they keep the model's own material.</summary>
    /// <param name="restingEye">Driver's eye in the vehicle frame (seat included, no head motion): the door mirrors are aimed from it.</param>
    internal void PresentMirrors(Vector3 eye, bool active, Vector3? restingEye = null)
    {
        // The interior screen shows a camera at the rear of the body, looking backwards.
        Transform3D rear = GlobalTransform * new Transform3D(
            new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, Mathf.DegToRad(-6f)), RearCameraPosition);
        _mirrors?.Present(eye, active, rear, restingEye is { } local ? GlobalTransform * local : null);
    }

    /// <summary>
    /// Turn of each mirror from its default aim, in degrees (positive yaw shows the right, positive pitch higher). A mirror in
    /// default mode (<c>Custom</c> false) ignores its values; the central one only matters for a reflection.
    /// </summary>
    internal void SetMirrorAdjustments((bool Custom, float Yaw, float Pitch) left, (bool Custom, float Yaw, float Pitch) right,
        (bool Custom, float Yaw, float Pitch) center)
    {
        _mirrorLeft = left.Custom ? (left.Yaw, left.Pitch) : (0f, 0f);
        _mirrorRight = right.Custom ? (right.Yaw, right.Pitch) : (0f, 0f);
        _mirrorCenter = center.Custom ? (center.Yaw, center.Pitch) : (0f, 0f);
        ApplyMirrorAdjustments();
    }

    private RacingGame.Host.MirrorSettings4 _lastMirrorSettings;
    private bool _mirrorSettingsApplied;

    /// <summary>Applies the mirror aim published in <c>FrameView.View.Mirrors</c> (left, right, center) when it changes.</summary>
    private void PresentMirrorSettings(in RacingGame.Host.MirrorSettings4 mirrors)
    {
        if (_mirrorSettingsApplied)
        {
            bool same = true;
            for (int i = 0; i < 3 && same; i++)
                same = _lastMirrorSettings[i].Custom == mirrors[i].Custom && _lastMirrorSettings[i].YawDegrees == mirrors[i].YawDegrees
                    && _lastMirrorSettings[i].PitchDegrees == mirrors[i].PitchDegrees;
            if (same) return;
        }
        _lastMirrorSettings = mirrors;
        _mirrorSettingsApplied = true;
        SetMirrorAdjustments(Aim(in mirrors[0]), Aim(in mirrors[1]), Aim(in mirrors[2]));
    }

    private static (bool Custom, float Yaw, float Pitch) Aim(in RacingGame.Host.MirrorSettingView mirror) =>
        (mirror.Custom != 0, mirror.YawDegrees, mirror.PitchDegrees);

    private void ApplyMirrorAdjustments()
    {
        if (_mirrors is null) return;
        _mirrors.LeftAdjustment = _mirrorLeft;
        _mirrors.RightAdjustment = _mirrorRight;
        // Default aim + the vehicle's fixed offset + the user's turn.
        _mirrors.CenterAdjustment = (Math.Clamp(_centerMirrorAim.Yaw + _mirrorCenter.Yaw, -MaxMirrorTotalDegrees, MaxMirrorTotalDegrees),
            Math.Clamp(_centerMirrorAim.Pitch + _mirrorCenter.Pitch, -MaxMirrorTotalDegrees, MaxMirrorTotalDegrees));
    }

    private const float MaxMirrorTotalDegrees = 45f;
    private (float Yaw, float Pitch) _mirrorLeft, _mirrorRight, _mirrorCenter;

    /// <summary>Centres of the left and right door mirrors in the vehicle frame, or null when the model has none.</summary>
    internal (Vector3 Left, Vector3 Right)? SideMirrorCenters => _mirrors?.SideMirrorCenters(GlobalTransform.AffineInverse());
    /// <summary>Driver's eye in the vehicle frame, or null when the model has no `DriverEye` marker.</summary>
    internal Vector3? InteriorCameraPosition { get; private set; }

    /// <summary>Verification API for tests/godot/verify_wiper.gd: false when the model has no wiper.</summary>
    public bool HasWiper() => _wiper is not null;

    /// <summary>
    /// Box of the car body in which no raindrop is drawn (the cabin and the bodywork): world-to-car transform, centre and half extents in the car frame.
    /// </summary>
    internal (Transform3D CarFromWorld, Vector3 Center, Vector3 Half) RainRejectBox()
    {
        float axleMidpoint = (_specs.FrontAxleOffsetMeters + _specs.RearAxleOffsetMeters) * 0.5f;
        float width = MathF.Max(_specs.FrontTrackMeters, _specs.RearTrackMeters);
        return (GlobalTransform.AffineInverse(),
            new Vector3(_specs.CenterOfMassLateralOffsetMeters, 0.65f - _specs.CenterOfMassHeightMeters, -axleMidpoint),
            new Vector3(width * 0.5f + 0.3f, 0.7f, _specs.WheelbaseMeters * 0.5f + 0.9f));
    }

    /// <summary>
    /// Verification API for tests/godot/verify_rain_render.gd: the host rehearses the wipers in <paramref name="mode"/> (0 Off, 1 Intermittent, 2 Low, 3 High) under
    /// <paramref name="rainMmPerH"/> for <paramref name="seconds"/> at 120 Hz, the glass fed as in play; returns the coverage it published, the number of drops
    /// and of height-map instances, the film volume and whether the overlay is on. Empty without windscreen.
    /// </summary>
    public global::Godot.Collections.Dictionary DriveWindscreen(int mode, float rainMmPerH, double seconds)
    {
        if (_windscreen is not { } screen || _session is not { } session) return [];
        WiperRehearsalCommand command = new()
        {
            Active = 1, Restart = 1, Mode = mode, SpecificForce = new NVector3(0f, 0f, 9.80665f), StepSeconds = 1f / 120f,
            Steps = (int)(seconds * 120d), RainRateMmPerH = rainMmPerH
        };
        WiperRehearsalView rehearsed = session.RehearseWipers(in command);
        _wiper?.Apply(rehearsed.View);
        command = default;
        session.RehearseWipers(in command);
        if (session.Buffers.Windscreen is not { } water) return [];
        screen.Show(water);
        return new global::Godot.Collections.Dictionary
        {
            ["model_swept"] = water.SweptCoverage, ["model_unswept"] = water.UnsweptCoverage,
            ["drops"] = water.Drops.Length, ["instances"] = screen.RenderedDrops, ["film_volume"] = water.FilmVolumeM3, ["overlay"] = screen.OverlayActive
        };
    }

    /// <summary>Verification API for tests/godot/verify_rain_render.gd: removes (false) or restores (true) the glass overlay to measure its GPU cost.</summary>
    public void SetWindscreenOverlay(bool enabled) => _windscreen?.SetOverlayForVerification(enabled);

    /// <summary>Verification API for tests/godot/verify_rain_render.gd: viewport of the drops height map (its GPU time counts in the overlay cost).</summary>
    public Rid WindscreenViewportRid() => _windscreen?.HeightMapViewport ?? default;

    /// <summary>Verification API for tests/godot/verify_wiper.gd: false when the model has no harness.</summary>
    public bool HasHarness() => _driverMotion.Harness is not null;

    /// <summary>Verification API for tests/godot/verify_wiper.gd: false when the model has no plush or the option is off.</summary>
    public bool HasKeychain() => _keychain is not null;

    /// <summary>Verification API for tests/godot/verify_center_mirror.gd: "mirror", "camera", or "none" without a central mirror.</summary>
    public string CenterMirrorKind() => _mirrors?.CenterKind ?? "none";

    /// <summary>Verification API: number of mirror meshes (central + door) and whether the rig is rendering.</summary>
    public global::Godot.Collections.Dictionary MirrorState() => new()
    {
        ["count"] = _mirrors?.Count ?? 0,
        ["active"] = _mirrors?.IsActive ?? false,
        ["frames"] = _mirrors?.PresentedFrames ?? 0,
        ["redraws"] = _mirrors?.RedrawRequests ?? 0,
        ["doors"] = SideMirrorCenters is not null
    };

    /// <summary>Verification API: rebuilds the plush as if <c>visual.keychain.enabled</c> had this value (off frees its nodes).</summary>
    public void RebuildKeychain(bool enabled)
    {
        if (_keychain is not null)
        {
            _extensions.Remove(_keychain);
            _keychain.Free();
            _keychain = null;
        }
        _keychainEnabled = enabled;
        BuildKeychain();
    }

    /// <summary>Contact volumes of the plush measured on the model, sent to the host with the anchors; null without a plush.</summary>
    internal RacingGame.Host.KeychainContactsCommand? KeychainContacts => _keychain?.Contacts;

    private void BuildKeychain() =>
        _keychain = Register(_keychainEnabled
            ? VehicleKeychain.Create(_model, _keychainModelPath, _visualNodes?.CenterMirror, _visualNodes?.Windshield)
            : null);

    /// <summary>Adds an effect to the list driven by <see cref="Present"/>; null (the model lacks what it needs) is ignored.</summary>
    private T? Register<T>(T? extension) where T : class, IVehicleVisualExtension
    {
        if (extension is not null) _extensions.Add(extension);
        return extension;
    }

    /// <summary>Verification API: false when the model has no window net.</summary>
    public bool HasWindowNet() => _windowNet is not null;

    /// <summary>Verification API: the host settles the driver under a constant specific force (model axes: X right, Y up, Z back); shows it on the harness and returns the head offset, scaled by the user intensity.</summary>
    public Vector3 ForceDriver(Vector3 specificForce, double seconds)
    {
        if (_settleSoftParts is { } settle) _driverMotion.Show(settle(ToNumerics(specificForce), (float)seconds).Driver);
        return HeadOffset;
    }

    public void SetViewMotionScale(float scale) => ViewMotionScale = scale;

    /// <summary>Settles the wiper under constant glass-frame air velocity and specific force; returns yaw, lift (rad) and tip displacement (m).</summary>
    public global::Godot.Collections.Dictionary ForceWiper(Vector3 air, Vector3 specificForce, double seconds)
    {
        if (_wiper is null) return [];
        if (_session is not { } session) return [];
        var (yaw, lift, tip) = _wiper.Force(session, air, specificForce, (float)seconds);
        return new global::Godot.Collections.Dictionary { ["yaw"] = yaw, ["lift"] = lift, ["tip"] = tip };
    }

    /// <summary>Verification API for tests/godot/verify_wiper.gd: number of blades of the model.</summary>
    public int WiperBladeCount() => _wiper?.BladeCount ?? 0;

    /// <summary>
    /// Verification API for tests/godot/verify_wiper.gd: runs the wiper system of the model in <paramref name="mode"/> (0 Off, 1 Intermittent,
    /// 2 Low, 3 High) for <paramref name="seconds"/> then in Off for <paramref name="settleSeconds"/>; per blade: max_angle (range swept), final_angle (from park), max_tip (from park), limit; and parked.
    /// </summary>
    public global::Godot.Collections.Dictionary SimulateWipers(int mode, double seconds, bool sweepFirst, double settleSeconds) =>
        _wiper is { } wiper && _session is { } session ? wiper.Simulate(session, mode, seconds, sweepFirst, settleSeconds) : [];

    /// <summary>
    /// Verification API for tests/godot/verify_wiper.gd: per blade, drift (m: largest change of the gap between the blade and the glass over the sweep,
    /// -1 when the blade is not over the glass), reach (m: from the spindle to the tip) and zone_error (rad: between the zero direction of the
    /// zone wiped on the glass and the tip of the modelled blade). Empty without wiper or windscreen.
    /// </summary>
    public global::Godot.Collections.Dictionary WiperGlassFit()
    {
        if (_wiper is null || _windscreen is null || _visualNodes?.Windshield is not { } path || _model.GetNodeOrNull<Node3D>(path) is not { } glass) return [];
        global::Godot.Collections.Array<double> drift = [], reach = [], zoneError = [];
        (float Drift, float Reach, Vector3 Tip)[] fit = _wiper.GlassFit(glass);
        for (int i = 0; i < fit.Length; i++)
        {
            drift.Add(fit[i].Drift);
            reach.Add(fit[i].Reach);
            zoneError.Add(_windscreen.ZoneErrorRad(i, fit[i].Tip));
        }
        return new global::Godot.Collections.Dictionary { ["drift"] = drift, ["reach"] = reach, ["zone_error"] = zoneError };
    }

    /// <summary>The glass frames, pivots and motor of the wipers resolved on the model (glass frames, pivots, motor); null when the vehicle declares none or the model lacks them.</summary>
    internal WiperGeometry? ResolveWiperGeometry() => _wiper?.ResolveGeometry(_modelAxleMidpoint);

    /// <summary>
    /// Blend distance of the cabin probe (m). Godot's default (1 m) exceeds the half-size of the box: the probe would only have its full
    /// weight at the very centre, and the sky reflections of the larger probes (body, road) would fill the rest of the cabin.
    /// </summary>
    private const float CabinProbeBlendDistance = 0.1f;

    /// <summary>
    /// Layer of the cabin pieces (<c>visual.nodes.cabin</c>), added to <see cref="PlayerRenderLayer"/>. It lies outside the 20 layers of
    /// the cull masks, so no camera or probe renders anything more or less: it only selects what the cabin probe lights.
    /// </summary>
    private const uint CabinPieceLayer = 1u << 20;

    /// <summary>
    /// Interior reflection probe (<c>visual.cabinLighting</c>): inside its box the ambient light is a dark flat colour and the reflections
    /// come from the cabin instead of the sky. Child of the view, so it follows the car; <c>Once</c> captures a single time (the cabin is
    /// fixed in the vehicle frame), so there is no per-frame cost. No probe without the section or without the <c>DriverEye</c> marker.
    /// With <c>visual.nodes.cabin</c> the probe only lights those pieces (the smaller probe wins over the body probe on them); without
    /// it, every piece of the car inside the box, outer body and glass included.
    /// </summary>
    private void CreateCabinProbe()
    {
        _cabinProbe?.QueueFree();
        _cabinProbe = null;
        if (_cabinLighting is not { } cabin || InteriorCameraPosition is not { } eye) return;
        IReadOnlyList<float> center = cabin.Center, size = cabin.Size;
        (float r, float g, float b) = (cabin.AmbientR, cabin.AmbientG, cabin.AmbientB);
        _cabinProbe = new ReflectionProbe
        {
            Name = "CabinProbe",
            // Not an interior probe: the capture keeps the sky, seen through the windows only, so the cabin reflects its openings.
            Interior = false,
            BoxProjection = true,
            Size = new Vector3(size[0], size[1], size[2]),
            BlendDistance = CabinProbeBlendDistance,
            // Captured at eye height (free air between the seats), wherever the box is centred vertically.
            OriginOffset = new Vector3(0f, Mathf.Clamp(-center[1], -size[1] * 0.45f, size[1] * 0.45f), 0f),
            AmbientMode = ReflectionProbe.AmbientModeEnum.Color,
            AmbientColor = new Color(r, g, b),
            AmbientColorEnergy = cabin.AmbientEnergy,
            Intensity = cabin.ReflectionIntensity,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once,
            Position = eye + new Vector3(center[0], center[1], center[2])
        };
        if (TagCabinPieces()) _cabinProbe.ReflectionMask = CabinPieceLayer;
        AddChild(_cabinProbe);
    }

    /// <summary>Adds <see cref="CabinPieceLayer"/> to the visuals under the nodes of <c>visual.nodes.cabin</c>; false when none is found.</summary>
    private bool TagCabinPieces()
    {
        if (_visualNodes?.Cabin is not { Count: > 0 } paths) return false;
        bool any = false;
        List<string> missing = [];
        foreach (string path in paths)
        {
            if (_model.GetNodeOrNull(path) is not { } holder)
            {
                missing.Add(path);
                continue;
            }
            foreach (Node node in holder.FindChildren("*", nameof(VisualInstance3D), owned: false).Prepend(holder))
            {
                // Mirror quads keep their own layer.
                if (node is not VisualInstance3D visual || (visual.Layers & PlayerRenderLayer) == 0) continue;
                visual.Layers |= CabinPieceLayer;
                any = true;
            }
        }
        if (missing.Count > 0) GD.PushWarning($"Cabin nodes not found in the model: {string.Join(", ", missing)}");
        return any;
    }

    /// <summary>The cabin reflection probe, or null when the vehicle has no <c>visual.cabinLighting</c>.</summary>
    public ReflectionProbe? CabinProbe() => _cabinProbe;

    /// <summary>Render layer of the player's car (reflection layer 11); opponents use <see cref="OpponentRenderLayer"/>.</summary>
    internal const uint PlayerRenderLayer = 1u << 10;
    internal const uint OpponentRenderLayer = 1u << 14;
    private const uint MirrorQuadLayer = 1u << 1;

    /// <summary>
    /// Puts every visual of the car on <see cref="PlayerRenderLayer"/> (mirror quads keep theirs) and adds the live reflection probe
    /// of the body: it renders everything but the car itself, so the paint reflects the track and its surroundings.
    /// </summary>
    private void CreateReflectionProbe()
    {
        _bodyProbe?.QueueFree();
        _bodyProbe = null;
        Transform3D worldToCar = GlobalTransform.AffineInverse();
        Aabb bounds = default;
        bool any = false;
        foreach (Node node in FindChildren("*", nameof(VisualInstance3D), owned: false))
        {
            if (node is not VisualInstance3D visual) continue;
            if (visual.Layers == MirrorQuadLayer) continue;
            visual.Layers = PlayerRenderLayer;
            if (visual is MeshInstance3D { Mesh: not null } mesh && mesh.IsVisibleInTree())
            {
                Aabb box = (worldToCar * mesh.GlobalTransform) * mesh.GetAabb();
                bounds = any ? bounds.Merge(box) : box;
                any = true;
            }
        }
        if (!any) return;
        _bodyProbe = new ReflectionProbe
        {
            Name = "BodyProbe",
            // Rendu du cube à cadence réduite (UpdateBodyProbe) : l'image 6 faces coûtait ~10 ms de GPU par image.
            // Technique T0 (plan 130, prompt 09) : Always sur l'image due, Once à la suivante (UpdateBodyProbe). Un déplacement seul
            // ne relance pas le rendu d'une sonde Once, constaté à la capture de la recette (reflet figé) : le mode Always le fait.
            UpdateMode = ReflectionProbe.UpdateModeEnum.Always,
            TopLevel = true,
            BoxProjection = false,
            Interior = false,
            AmbientMode = ReflectionProbe.AmbientModeEnum.Disabled,
            Size = bounds.Size + new Vector3(4f + BodyProbeLagMargin, 3f, 4f + BodyProbeLagMargin),
            OriginOffset = Vector3.Zero,
            MaxDistance = RenderQualitySettings.BodyProbeDistance,
            MeshLodThreshold = RenderQualitySettings.BodyProbeLodThreshold,
            CullMask = 0xFFFFFu & ~PlayerRenderLayer,
            // Only the car receives this probe: without the mask, the road inside the box (2 m around the car) reflected it
            // instead of the road probes and the sky, a visible rectangle on a wet track.
            ReflectionMask = PlayerRenderLayer
        };
        _bodyProbeCenter = bounds.GetCenter();
        _probeMode = ReflectionProbe.UpdateModeEnum.Always;
        _probeSettle = false;
        AddChild(_bodyProbe);
        _bodyProbe.GlobalPosition = GlobalTransform * _bodyProbeCenter;
        _probePending = true;
    }

    /// <summary>Marge (m) ajoutée au cube pour que la voiture y reste entre deux rendus (80 m/s sur quatre images à 60 i/s : 5 m).</summary>
    private const float BodyProbeLagMargin = 12f;
    private Vector3 _bodyProbeCenter;
    private int _probeRefreshes, _probeFrames, _probeIdleWrites;
    private bool _probePending, _probeSettle;
    private ReflectionProbe.UpdateModeEnum _probeMode;

    /// <summary>Verification API (tests/godot/verify_mirror_schedule.gd, verify_probe_refresh.gd) : compteurs de la sonde de carrosserie, sans autre effet.</summary>
    public global::Godot.Collections.Dictionary ProbeState() => new()
    {
        ["refreshes"] = _probeRefreshes,
        ["frames"] = _probeFrames,
        ["mode"] = (int)_probeMode,
        ["idle_writes"] = _probeIdleWrites
    };

    /// <summary>
    /// Quand l'hôte le décide (<see cref="RenderScheduleState.ProbeDue"/>) : la sonde (hors de la voiture) suit la voiture et se redessine
    /// (technique T0 : mode Always sur cette image, Once à la suivante, qui garde le dernier cube) ; les autres images, aucune écriture ni lecture.
    /// Le reflet est sans projection de boîte : le décalage de quelques mètres ne se voit pas.
    /// </summary>
    private void UpdateBodyProbe()
    {
        if (_bodyProbe is not { } probe) return;
        _probeFrames++;
        if (_probePending || RenderScheduleState.ProbeDue)
        {
            _probePending = false;
            probe.GlobalPosition = GlobalTransform * _bodyProbeCenter;
            WriteProbeMode(probe, ReflectionProbe.UpdateModeEnum.Always, authorized: true);
            _probeSettle = true;
            _probeRefreshes++;
        }
        else if (_probeSettle)
        {
            _probeSettle = false;
            WriteProbeMode(probe, ReflectionProbe.UpdateModeEnum.Once, authorized: true);
        }
    }

    /// <summary>Seul point d'écriture de <c>UpdateMode</c> ; <paramref name="authorized"/> faux (image ni due ni de calage) incrémente le compteur de la preuve.</summary>
    private void WriteProbeMode(ReflectionProbe probe, ReflectionProbe.UpdateModeEnum mode, bool authorized)
    {
        if (!authorized) _probeIdleWrites++;
        if (_probeMode == mode) return;
        _probeMode = mode;
        probe.UpdateMode = mode;
    }
}
