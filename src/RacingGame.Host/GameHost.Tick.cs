using System.Numerics;
using RacingGame.Audio;
using RacingGame.Frontend;
using RacingGame.Frontend.Track;
using RacingGame.Frontend.Weather;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Host.Features;
using RacingGame.Host.Wildlife;
using RacingGame.Session;

namespace RacingGame.Host;

// Une image : lecture de la dernière publication, audio, rejeu, interpolation, caméra, météo, tampons, remplissage de FrameView.
public sealed partial class GameHost
{
    private int? _engagedGear;
    // Ressenti de la vue (volant virtuel, regard vers le virage, horizon, suivi de tête) et extrapolation : réglages de view-feel.json.
    private readonly Presentation.ViewFeelDriver _viewFeel = new();
    private Action<string>? _viewFeelWarn;
    private long _displayedAttempt = -1;
    private FreeCameraInput _freeInput;
    /// <summary>Oiseaux (plan 64) : null sans circuit à oiseaux ou densité <c>None</c>.</summary>
    internal BirdPublisher? Birds => Feature<BirdPublisher>();

    /// <summary>Vérification : observateur appelé autour de chaque module ; null en jeu.</summary>
    internal IFeatureProbe? FeatureProbe { get; set; }

    /// <summary>Durée du dernier <c>Publish</c> de chaque module, en ticks de <c>Stopwatch</c>, dans l'ordre de <see cref="Features"/> ; remplie seulement avec <c>HostOptions.MeasureFeatures</c>.</summary>
    internal long[] FeatureTicks => _featureTicks;
    private long[] _featureTicks = [];

    /// <summary>Modules composés, dans l'ordre d'exécution (vérification).</summary>
    internal IReadOnlyList<IHostFeature> Features => _features;
    /// <summary>Un runtime audio est composé (scénarios : absent avec <see cref="HostAudio.None"/> sans fabrique).</summary>
    internal bool HasAudioRuntime => _audio is not null;

    /// <summary>Premier module de ce type, ou null ; sans allocation.</summary>
    private T? Feature<T>() where T : class, IHostFeature
    {
        foreach (IHostFeature feature in _features)
            if (feature is T typed) return typed;
        return null;
    }

    private WindscreenBuffer? _windscreen => Feature<WindscreenFeature>()?.Buffer;
    /// <summary>La file de prélèvement des oiseaux existe (scénarios : absente sans oiseaux).</summary>
    internal bool HasWildlifeTraffic => _composed?.Session.WildlifeTraffic is not null;

    private WeatherSources WeatherSourcesOfFrame()
    {
        TrackWaterState? water = _composed?.Water;
        return new WeatherSources(_conditions.Weather, water is not null, water?.Latest, water?.Road,
            water?.Settings.WetnessReferenceMeters ?? 0f, _conditions.TireCompound, _conditions.Wind);
    }
    private int _emitterCapacityPercent = 100;
    private bool _particleLighting = true;
    private (Vector3 Hood, Vector3 Rear)? _bodyAnchors;
    private BodyAnchorsView _bodyAnchorsView;
    private bool _hasViewerPose;
    private ViewerPose _viewerPose;
    private Vector3 _lastListenerPosition;
    private bool _hasListenerPosition;
    private CameraPose _lastCameraPose;
    private bool _hasCameraPose;
    private readonly RoadMapFolder<RubberSnapshot> _rubberFolder = new(static s => s.Version,
        static (s, pixels) => RubberOverlayGeometry.FoldRubberInto(s.StationCells, s.LateralCells, s.Rg8, s.Debris8, pixels), "RacingGame.RubberFold");
    private readonly RoadMapFolder<WaterSnapshot> _waterFolder = new(static s => s.Version,
        static (s, pixels) => RubberOverlayGeometry.FoldWaterInto(s.Layout.StationCells, s.Layout.LateralCells, s.R8, pixels), "RacingGame.WaterFold");
    private readonly uint[] _ribbonCounters = new uint[4];
    private long _skidAttempt = -1;

    /// <summary>
    /// Dernière présentation interpolée (état, publication, changement d'essai) : pour ce que le moteur lit encore dans
    /// <c>VehiclePresentation</c> (extensions visuelles, tableau de bord, pneus). Valable après un <see cref="Tick"/> qui a rempli la vue.
    /// </summary>
    internal InterpolatedPresentation Presented { get; private set; }

    /// <summary>Météo lissée (nuages, pluie, humidité du sol) appliquée par le moteur au ciel, au soleil et au brouillard.</summary>
    internal WeatherInputs Weather => _weatherPublisher?.Smoothed ?? default;

    /// <summary>Vérification : intensité de pluie imposée de 0 à 1 ; négatif, la pluie suit la météo.</summary>
    public void SetRainOverride(float intensity01)
    {
        _rainOverride = intensity01 < 0f ? -1f : intensity01;
        _weatherPublisher?.SetRainOverride(intensity01);
    }

    /// <summary>Vérification : déformation imposée d'un coup à une roue (sans lissage) ; forme au repos si la roue n'est pas déformée.</summary>
    public TireShapeView ForceTireShape(int wheel, float radial, float lateral, float longitudinal, float inclinationRad) =>
        _tires?.Force(wheel, radial, lateral, longitudinal, inclinationRad) ?? default;

    /// <summary>Pose de la caméra affichée par le moteur ; sert d'écouteur audio à l'image suivante (sinon la pose de <see cref="Camera"/>).</summary>
    internal void SetViewerPose(in ViewerPose pose)
    {
        _viewerPose = pose;
        _hasViewerPose = true;
    }

    /// <summary>
    /// Remplit <paramref name="view"/> pour l'image courante. Appelé après <see cref="ControlsService.Update"/> ; sans nouvelle
    /// publication de l'essai demandé, <paramref name="view"/> reste inchangée. Ne fait aucune allocation.
    /// </summary>
    public void Tick(double realDeltaSeconds, ref FrameView view)
    {
        if (!_started || _disposed) return;
        RealtimePhysicsLoop loop = _loop!;
        _router.Tick();
        PumpLink();
        _workshop?.Tick(_workshopNotice ??= RaiseNotice);
        if (_clockRate is { } clockRate) loop.TimeScale = 1d + clockRate();
        if (_info?.Stage is { OverlayReady: false, OverlayMesh.IsCompletedSuccessfully: true } built) built.OverlayReady = true;
        double delta = double.IsFinite(realDeltaSeconds) && realDeltaSeconds > 0d ? realDeltaSeconds : 0d;
        if (_pause is { } pause && pause.IsRaised(PauseReason.Countdown))
        {
            _resumeRemaining -= (float)delta;
            if (_resumeRemaining <= 0f)
            {
                _resumeRemaining = 0f;
                pause.Set(PauseReason.Countdown, false);
            }
        }

        // Rejeu à pas fixe : la simulation avance ici, avant la lecture de ses publications, de la durée de l'image à la vitesse de lecture.
        if (_options.OfflineStep) loop.AdvanceOffline(delta * loop.TimeScale);

        int skidCount = DrainSkidMarks();
        ReportFailure();
        PublishedStep? newest = loop.TryReadLatest(out PublishedStep step) ? step : null;
        ServiceRecorder(newest);
        UpdateAudio(newest, loop, delta);
        if (newest is { } latest)
        {
            _engagedGear = latest.Vehicle.State.Gear;
            _displayedAttempt = latest.Attempt;
            LatestStep = latest;
        }
        ServiceReport(delta);
        _replayDirector?.Present(newest, loop.RequestedAttempt);
        // The presentation clock follows the simulation clock, so slow motion and fast forward stay smooth.
        double presentationDelta = delta * (_replayDirector?.TimeScale ?? 1d);
        _viewFeel.Sync(_controls, _viewFeelWarn ??= message => Report(HostLogLevel.Warning, message));
        _interpolator.ExtrapolationEnabled = _viewFeel.Settings.Extrapolation && _replayFile is null && _replayDirector is null;
        if (!_interpolator.TrySample(loop.RequestedAttempt, newest, presentationDelta, out InterpolatedPresentation presentation))
            return;
        Presented = presentation;
        if (presentation.AttemptChanged)
        {
            _camera.ResetPresentation();
            _bodyMotion.Reset();
            _cameraMotion.Reset();
            _viewFeel.ResetAttempt();
            foreach (IResettableFeature feature in _resettable) feature.Reset();
        }

        VehicleFrame frame = presentation.Vehicle;
        VehicleState state = frame.State;
        _bodyMotion.Update(in state, (float)Math.Clamp(delta, 0.0, 0.1));
        CameraPose pose = UpdateCamera(in state, in presentation, delta);
        UpdateWeather(delta);
        uint rubberRevision = CopyRubber(), waterRevision = CopyWater();

        PublishedStep published = presentation.Latest;
        InputHudState commands = ReadCommands(in published);
        float wheelLockRad = _specs.SteeringRatio * _specs.EffectiveMaximumRoadWheelAngleRadians;
        FrameInputs inputs = new FrameInputs(SteeringWheelRadians: _viewFeel.DisplayedWheel(_controls, published.SteeringWheelAngleRad, wheelLockRad,
                delta, _replayFile is not null || _replayDirector is not null),
            SkidPointCount: (uint)skidCount, RubberRevision: rubberRevision, WaterRevision: waterRevision, WheelRadiusMeters: _specs.WheelRadiusMeters, FrontWheelRadiusMeters: _specs.FrontWheelRadiusMeters,
            BodyMotion: _bodyMotion,
            InputHudVisible: _controls?.InputHudVisible ?? false, SuspensionHubVisible: _controls?.SuspensionHubVisible ?? false,
            TyresHudVisible: _controls?.TyresHudVisible ?? true,
            SimulationRunning: IsRunning, DamageMaxCrushMeters: DamageMaxCrush(frame.Presentation),
            Faulted: _faulted, FaultTick: _faultTick).WithCommands(in commands);
        StageStatus stageStatus = published.Stage;
        FrameViewBuilder.Fill(in frame, in stageStatus, published.Tick, (uint)published.Attempt, published.SimulationTimeSeconds,
            in pose, _coordinates, ref view, in inputs);
        _buffers.PublishTrackside(in published, _coordinates);
        view.TracksideObjectCount = (uint)published.TracksideObjectCount;
        FrameViewBuilder.FillReplay(_replayDirector?.Status, ref view.Replay);
        view.BodyAnchors = _bodyAnchorsView;
        view.PauseState = (byte)PauseState;
        view.ResumeCountdown = ResumeCountdown;
        view.SteeringLockRad = wheelLockRad;
        FillControlsPresentation(ref view);
        FrameContext context = new(in _interpolator.Previous, in published, (float)_interpolator.Blend, delta, _coordinates,
            _replayDirector is not null, (float)(_replayDirector?.TimeScale ?? 1d), ref view, frame, (float)_interpolator.AdvancedSeconds, pose);
        // Publieurs de présentation, dans l'ordre des dépendances (pneus et adversaires avant la surface et les effets, météo avant la surface et les adversaires).
        if (_options.MeasureFeatures)
        {
            long[] ticks = _featureTicks;
            for (int i = 0; i < _features.Length; i++)
            {
                IHostFeature feature = _features[i];
                FeatureProbe?.Before(feature, in view);
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                feature.Publish(in context, ref view);
                ticks[i] = System.Diagnostics.Stopwatch.GetTimestamp() - start;
                FeatureProbe?.After(feature, in view);
            }
            RecordImageLatency(in published);
            return;
        }
        foreach (IHostFeature feature in _features)
        {
            FeatureProbe?.Before(feature, in view);
            feature.Publish(in context, ref view);
            FeatureProbe?.After(feature, in view);
        }
        RecordImageLatency(in published);
    }

    /// <summary>Latence volant → image construite : âge de la lecture du volant qui a produit le dernier pas publié, à la fin de l'image. Pas de mesure en pause ni en rejeu.</summary>
    private void RecordImageLatency(in PublishedStep published)
    {
        if (_loop is not { IsPaused: false } loop || _replayFile is not null) return;
        loop.Latency.RecordImageBuilt(published.Attempt, published.Tick, loop.Clock.GetTimestamp());
    }

    private CameraPose UpdateCamera(in VehicleState state, in InterpolatedPresentation presentation, double delta)
    {
        _camera.LookDirection = _controls?.LookDirection ?? 0;
        if (_bodyMotion.IsValid)
        {
            _cameraMotion.Step((float)Math.Clamp(delta, 0.0, 0.1), _bodyMotion.SpecificForce, (_userSettings?.ViewMotionPercent ?? 100f) / 100f);
            _camera.Shake = _cameraMotion.Current;
        }
        PublishedStep latestStep = presentation.Latest;
        Vector3 hoodMount = _hoodMountSampler.Sample(latestStep.Vehicle.Presentation.HoodMount, latestStep.Attempt);
        _camera.HoodMountPitchRad = hoodMount.X;
        _camera.HoodMountRollRad = hoodMount.Y;
        _camera.HoodMountHeaveMeters = hoodMount.Z;
        CameraAnchors anchors = Anchors;
        if (_bodyAnchors is { } body)
        {
            // Le centre de masse bouge avec le carburant : le modèle, et donc capot et arrière, le suivent (VehicleView.ApplyCenterOfMass).
            Vector3 com = latestStep.Vehicle.Presentation.CenterOfMassFromAxleMidpointMeters;
            Vector3 shift = com == default ? Vector3.Zero : _specs.CenterOfMassFromAxleMidpointMeters - com;
            anchors = new CameraAnchors(body.Hood + shift, anchors.Interior, body.Rear + shift);
        }
        _viewFeel.Apply(_camera, _controls, delta, in state, latestStep.SteeringWheelAngleRad, in _specs);
        CameraFrame cameraFrame = new(state.PositionMeters, state.Orientation, state.LinearVelocityMps, anchors.Hood, anchors.Interior, anchors.Rear);
        CameraPose pose = _camera.Update(in cameraFrame, in _freeInput, delta);
        _lastCameraPose = pose;
        _hasCameraPose = true;
        return pose;
    }

    /// <summary>Commandes affichées : celles du rejeu à l'instant présenté (braquage 0), sinon le dernier état du pilote.</summary>
    private InputHudState ReadCommands(in PublishedStep published)
    {
        if (_replayFile is { } replay)
        {
            if (published.Tick < 1 || published.Tick > replay.StepCount) return default;
            DriverInputs command = replay.Commands[(int)(published.Tick - 1)];
            return new InputHudState(0f, command.Throttle, command.Brake, command.Clutch, command.Handbrake, false);
        }
        return _controls?.InputHud ?? default;
    }

    /// <summary>Météo lissée sur le temps réel : pluie du ciel et humidité du sol, nulles sans état d'eau.</summary>
    private void UpdateWeather(double delta)
    {
        TrackWaterState? water = _composed?.Water;
        _weatherPublisher?.Update(water is not null, water?.Latest, delta);
    }

    /// <summary>Bornes d'écrasement des zones : calculées à la composition si les dégâts sont allumés, sinon au premier état endommagé ; nulles (poids de zone 0) tant qu'aucun dégât n'existe.</summary>
    private float[]? DamageMaxCrush(VehiclePresentation presentation) =>
        presentation.Damage is null ? _damageMaxCrush : _damageMaxCrush ??= SessionInfoBuilder.DamageZones(_specs.Damage);

    // Cartes de gomme et d'eau repliées hors du fil principal (RoadMapFolder) : publiées une image après le repli.
    private uint CopyRubber() => _rubberFolder.Update(_composed?.Rubber?.Latest, _buffers.RubberWriteArea);

    private uint CopyWater() => _waterFolder.Update(_composed?.Water?.Latest, _buffers.WaterWriteArea);

    /// <summary>Vide la file des traces dans <see cref="HostBuffers"/> (repère moteur) ; une trace commence au drapeau de départ de bande.</summary>
    private int DrainSkidMarks()
    {
        if (_composed?.Session.SkidMarks is not { } queue) return 0;
        Span<SkidPointView> area = _buffers.SkidWriteArea;
        int count = 0;
        while (count < area.Length && queue.TryDequeue(out SkidMarkSample sample))
        {
            if ((uint)sample.Wheel >= (uint)_ribbonCounters.Length) continue;
            if (sample.StartsStrip || sample.Attempt != _skidAttempt) _ribbonCounters[sample.Wheel]++;
            _skidAttempt = sample.Attempt;
            Vector3 normal = sample.NormalUp.LengthSquared() > 1e-8f ? Vector3.Normalize(sample.NormalUp) : Vector3.UnitZ;
            ref SkidPointView point = ref area[count++];
            point.Position = _coordinates.Position(sample.PositionMeters);
            point.Normal = _coordinates.Direction(normal);
            point.Width = sample.WidthMeters * _coordinates.MetersToEngineUnits;
            point.Intensity01 = sample.Intensity01;
            point.RibbonId = _ribbonCounters[sample.Wheel] * 4u + (uint)sample.Wheel;
        }
        _buffers.CommitSkidPoints(count);
        return count;
    }

    private void UpdateAudio(PublishedStep? newest, RealtimePhysicsLoop loop, double delta)
    {
        if (_audio is not { } audio) return;
        float dt = float.IsFinite((float)delta) ? Math.Clamp((float)delta, 1f / 1000f, .25f) : 0f;
        AudioListener listener = new(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero);
        if (TryReadListenerPose(out Vector3 position, out Vector3 forward, out Vector3 up))
        {
            if (_camera.ConsumeListenerReset()) _hasListenerPosition = false;
            Vector3 velocity = _hasListenerPosition && dt > 0f ? (position - _lastListenerPosition) / dt : Vector3.Zero;
            _lastListenerPosition = position;
            _hasListenerPosition = true;
            listener = new AudioListener(position, forward, up, velocity);
        }
        bool interior = !_camera.FreeActive && _camera.View == CameraRig.CameraView.Interior;
        try
        {
            audio.Update(newest, loop.RequestedAttempt, loop.AudioEvents, in listener, dt, loop.CabinVibration,
                interior ? 1f : 0f, loop.WiperAudio, (_weatherPublisher?.Smoothed ?? default).Rain, loop.IsPaused, loop.Driveline, loop.ContactSamples);
        }
        catch (Exception exception)
        {
            Report(HostLogLevel.Warning, $"FMOD Core audio stopped; continuing silently: {exception.GetBaseException().Message}");
            audio.Dispose();
            _audio = NewAudioRuntime(new NullAudioBackend());
        }
    }

    /// <summary>Écouteur de l'image précédente, en ISO : pose fournie par le moteur, sinon pose de <see cref="Camera"/>.</summary>
    private bool TryReadListenerPose(out Vector3 position, out Vector3 forward, out Vector3 up)
    {
        if (_hasViewerPose)
        {
            position = _coordinates.ToIsoPosition(_viewerPose.Position);
            forward = Unit(_coordinates.ToIsoPosition(_viewerPose.Forward), Vector3.UnitX);
            up = Unit(_coordinates.ToIsoPosition(_viewerPose.Up), Vector3.UnitZ);
            return true;
        }
        if (_hasCameraPose)
        {
            Quaternion rotation = Quaternion.Normalize(_lastCameraPose.RotationIso);
            position = _lastCameraPose.PositionIso;
            forward = Vector3.Transform(Vector3.UnitX, rotation);
            up = Vector3.Transform(Vector3.UnitZ, rotation);
            return true;
        }
        position = forward = up = default;
        return false;
    }

    private static Vector3 Unit(Vector3 value, Vector3 fallback) =>
        value.LengthSquared() > 1e-12f ? Vector3.Normalize(value) : fallback;
}
