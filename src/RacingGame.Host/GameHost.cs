using RacingGame.Audio;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Weather;
using RacingGame.Host.Features;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>
/// Composition et cycle de vie d'une session de conduite (une voiture, une spéciale), sans moteur. <see cref="Create"/> charge les
/// données, <see cref="Compose"/> assemble la session, <see cref="Start"/> lance les threads, <see cref="Tick"/> remplit l'image,
/// <see cref="Dispose"/> arrête tout. Tous les appels sauf ceux de la boucle viennent du thread du moteur ; aucun verrou ici.
/// </summary>
public sealed partial class GameHost : IGameSession
{
    private const int StopTimeoutSeconds = 2;

    private readonly HostOptions _options;
    private readonly VehiclePackageDefinition _definition;
    private readonly VehicleSpecs _specs;
    private float[]? _damageMaxCrush;
    private readonly StageSetup _stage;
    private readonly AudioProfile _audioProfile;
    private readonly float _fuelDensityKgPerLiter;
    private readonly ReplayFile? _replayFile;
    private readonly ReplayConditions _conditions;
    private readonly string _vehicleId;
    private readonly string _stageId;
    private readonly string _vehicleDirectory;
    private readonly HostEvents _events = new();
    private readonly HostCommands _commands;
    private readonly CameraRig _camera = new();
    private readonly EngineCoordinates _coordinates;
    private readonly IContentStore _store;

    private ControlsService? _controls;
    private HostSettings? _settings;
    private bool _ownsControls;
    private ComposedSession? _composed;
    private RealtimePhysicsLoop? _loop;
    private AudioRuntime? _audio;
    private Telemetry.TelemetryOutputPump? _telemetry;
    private VehiclePresentationInterpolator _interpolator = new();
    private readonly IReadOnlyList<OpponentVehicle> _opponentVehicles;
    private DashboardLimits _dashboardLimits = DashboardLimits.Default;
    private ReplayDirector? _replayDirector;
    private PauseArbiter? _pause;
    private float _resumeRemaining;
    private HostBuffers _buffers = new(0, 0, 0);
    private bool _started;
    private readonly VehicleBodyMotion _bodyMotion = new();
    private readonly CameraMotion _cameraMotion = new();
    private readonly HoodMountSampler _hoodMountSampler = new();
    // Modules de présentation (Features/HostFeatures.cs) : rien avant Compose ; les références typées servent aux commandes hors image.
    private IHostFeature[] _features = [];
    private IResettableFeature[] _resettable = [];
    private WeatherPublisher? _weatherPublisher => Feature<WeatherPublisher>();
    private DashboardPublisher? _dashboardPublisher => Feature<DashboardPublisher>();
    private TyresPublisher? _tires => Feature<TyresPublisher>();

    private float _rainOverride = -1f;
    private bool _disposed;
    /// <summary>Arrête le calcul des zones d'herbe (StageInfo.GrassZones) d'une session fermée avant qu'il ne finisse.</summary>
    private readonly CancellationTokenSource _grassCancel = new();

    private GameHost(HostOptions options, VehiclePackageDefinition definition, VehicleSpecs specs, StageSetup stage,
        AudioProfile audioProfile, float fuelDensityKgPerLiter, ReplayFile? replayFile, ReplayConditions conditions,
        string vehicleId, string stageId, string vehicleDirectory, IReadOnlyList<OpponentVehicle> opponents)
    {
        _router = new InputRouter(this);
        _opponentVehicles = opponents;
        _options = options;
        // Horloge virtuelle ou rejeu à pas fixe : les images ne suivent pas le temps réel, le repli des cartes de route se fait donc au fil
        // de Tick pour que la révision publiée ne dépende pas de la vitesse du travailleur (vue de l'hôte reproductible au bit près).
        _rubberFolder.Synchronous = _waterFolder.Synchronous = options.OfflineStep || options.LoopOptions?.Clock is not null;
        _commands = new HostCommands(this);
        _definition = definition;
        _specs = specs;
        _stage = stage;
        _audioProfile = audioProfile with { HasTurbo = specs.Turbo.MaximumBoostAbsoluteBar > 1f };
        _fuelDensityKgPerLiter = fuelDensityKgPerLiter;
        _replayFile = replayFile;
        _dashboardLimits = new DashboardLimits(specs.EngineIdleRpm,
            specs.EngineRedlineRpm, specs.EngineThermal?.WaterAlarmC ?? EngineThermalSpecs.DefaultWaterAlarmC,
            specs.EngineThermal?.OilAlarmC ?? EngineThermalSpecs.DefaultOilAlarmC, specs.PitLimiter?.SpeedLimitKph ?? PitLimiterSpecs.DefaultSpeedLimitKph,
            [.. specs.Cockpit?.EngineMaps?.Select(map => map.Name) ?? []]);
        _conditions = conditions;
        _vehicleId = vehicleId;
        _stageId = stageId;
        _vehicleDirectory = vehicleDirectory;
        _coordinates = options.Content.Coordinates;
        _store = options.Content.AsContentStore();
        Anchors = CameraAnchors.Default;
        Terrain = stage.Terrain;
        _camera.GroundHeightIso = GroundHeightIsoAt;
    }

    /// <summary>
    /// Charge le véhicule et la spéciale par les catalogues Frontend sur <see cref="HostOptions.Content"/>, puis fabrique
    /// <see cref="VehicleSpecs"/> et <see cref="StageSetup"/>. Ne démarre rien (aucun thread, aucun périphérique).
    /// </summary>
    public static GameHost Create(HostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        UserDataLock? userLock = null;
        if (options.OwnsUserData)
        {
            string directory = options.Content.UserDataDirectory;
            userLock = UserDataLock.TryAcquire(directory)
                ?? throw new InvalidOperationException($"réglages déjà utilisés par une autre partie : {directory}");
        }

        try
        {
            GameHost host = CreateCore(options);
            host._userLock = userLock;
            return host;
        }
        catch
        {
            userLock?.Dispose();
            throw;
        }
    }

    private UserDataLock? _userLock;

    private static GameHost CreateCore(HostOptions options)
    {
        if (options.OfflineStep && options.ReplayPath is null)
            throw new ArgumentException("offline_step n'est permis qu'avec un rejeu.", nameof(options));
        ReplayFile? replay = options.ReplayPath is { } path ? ReplayFile.Load(path) : null;
        // Le rejeu fait foi : véhicule, spéciale et conditions viennent de son en-tête.
        string vehicleId = replay?.Header.VehicleId ?? options.VehicleId;
        string stageId = replay?.Header.StageId ?? options.StageId;
        ReplayConditions conditions = replay is not null ? ReplayConditionsCodec.Read(replay.Header) : options.Conditions.ToReplay();
        if (!StagePackage.IsId(vehicleId)) throw new InvalidDataException($"Invalid vehicle folder name '{vehicleId}'.");

        string vehicleDirectory = $"{VehicleCatalog.Root}/{vehicleId}";
        IContentStore store = options.Content.AsContentStore();
        var (definition, _) = VehicleCatalog.ReadManifest(store, vehicleDirectory + "/vehicle.json");
        string? compound = ReplayConditionsCodec.ResolveCompound(definition.Physics, conditions.TireCompound);
        VehicleSpecs specs = definition.Physics.ToVehicleSpecs(options.FuelLoadKg, options.DriverMassKg, compound);
        AudioProfile audio = AudioProfile.FromVehicle(definition.Audio).WithTires(definition.Physics.TireSqueal(compound), specs.MassKg) with
        {
            IdleRpm = definition.Physics.Engine.IdleRpm,
            RedlineRpm = definition.Physics.Engine.RedlineRpm
        };
        float fuelDensity = definition.Physics.Fuel?.DensityKgPerLiter ?? 0.745f;

        if (string.IsNullOrEmpty(stageId))
            stageId = StageCatalog.Discover(store).FirstOrDefault().Id
                ?? throw new InvalidDataException("No stage package is available.");
        StagePackage package = StageCatalog.ReadPackage(store, stageId);
        SimulationSettings simulationSettings = SimulationSettings.Load(options.Content.UserDataDirectory);
        StageSetup stage = package.Load(file => StageCatalog.Open(store, stageId, file),
            simulationSettings.TracksidePhysics, simulationSettings.TireBarriers);
        if (!conditions.IsDefault) stage = stage.WithConditions(conditions.Weather, conditions.InitialWater, conditions.TireCompound, conditions.TireBlanketC);

        // Adversaires : manifestes chargés comme celui du joueur, composé par défaut. Un rejeu v6 n'en connaît aucun ; un rejeu v7 (course contre d'autres
        // voitures) montre ceux de l'enregistrement, numérotés comme alors, sans les simuler.
        IReadOnlyList<string> opponentIds = replay is null ? options.Multiplayer == MultiplayerMode.Join ? [] : options.Opponents ?? []
            : [.. replay.Hybrid?.Participants.Where(p => p.ParticipantId > 0).OrderBy(p => p.ParticipantId).Select(p => p.VehicleId) ?? []];
        if (opponentIds.Count > OpponentViews.MaxOpponents)
            throw new ArgumentException($"At most {OpponentViews.MaxOpponents} opponents ({opponentIds.Count} requested).", nameof(options));
        OpponentVehicle[] opponents = new OpponentVehicle[opponentIds.Count];
        for (int i = 0; i < opponents.Length; i++)
        {
            if (!StagePackage.IsId(opponentIds[i])) throw new InvalidDataException($"Invalid opponent vehicle folder name '{opponentIds[i]}'.");
            var (opponentDefinition, _) = VehicleCatalog.ReadManifest(store, $"{VehicleCatalog.Root}/{opponentIds[i]}/vehicle.json");
            VehicleSpecs opponentSpecs = opponentDefinition.Physics.ToVehicleSpecs(options.FuelLoadKg, options.DriverMassKg,
                ReplayConditionsCodec.ResolveCompound(opponentDefinition.Physics, null));
            opponents[i] = new OpponentVehicle(opponentDefinition, opponentSpecs);
        }

        return new GameHost(options, definition, specs, stage, audio, fuelDensity, replay, conditions, definition.Id, stageId, vehicleDirectory, opponents);
    }

    /// <summary>Véhicule d'un adversaire : manifeste et spécifications résolues.</summary>
    private sealed record OpponentVehicle(VehiclePackageDefinition Definition, VehicleSpecs Specs);

    /// <summary>Pilote d'un adversaire sans fabrique : voiture immobile, frein serré.</summary>
    private sealed class ParkedDriver : IDriverCommandSource
    {
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) => new() { Brake = 1f };
    }

    public HostBuffers Buffers => _buffers;
    IHostBuffers IGameSession.Buffers => _buffers;
    /// <summary>Entrées ponctuelles du client (actions, caméra, rejeu, fenêtre).</summary>
    public HostCommands Commands => _commands;
    IHostCommands IGameSession.Commands => _commands;
    IHostRenderSettings IGameSession.Render => Settings;
    /// <summary>File des événements vers le client (actions sortantes, avis, messages de cockpit).</summary>
    public HostEvents Events => _events;
    IHostEvents IGameSession.Events => _events;
    /// <summary>Profils, commandes et retour de force ; valable après <see cref="Compose"/>.</summary>
    internal ControlsService Controls => _controls ?? throw new InvalidOperationException("Call Compose or Start first.");
    /// <summary>Réglages et menus (véhicule chargé, météo, gomme) ; valable après <see cref="Compose"/>.</summary>
    /// <summary>Rayon des billes et débris (m) selon le préréglage de rendu ; 0 si l'effet « Scatter » est désactivé.</summary>
    private float ScatterRadiusMeters() => !Settings.IsRenderEffectEnabled(HostRenderEffect.Scatter) ? 0f : Settings.RenderQuality switch
    {
        HostRenderQuality.Low => 10f, HostRenderQuality.Medium => 15f, HostRenderQuality.High => 30f, _ => 45f
    };

    public HostSettings Settings => _settings ??= new HostSettings(_options.Content.UserDataDirectory, Controls.Cockpit, _options.Content.Engine);
    /// <summary>Caméra de vue (cycle, poursuite, regard, caméra libre) ; le moteur règle ses entrées avant chaque <see cref="Tick"/>.</summary>
    internal CameraRig Camera => _camera;
    /// <summary>Points d'ancrage des caméras sur la caisse (ISO) ; remplacés par le moteur une fois le modèle chargé.</summary>
    internal CameraAnchors Anchors { get; set; }
    /// <summary>Piste, pour les requêtes de hauteur (caméra libre).</summary>
    internal ITrackQuery Terrain { get; }

    public string VehicleId => _vehicleId;
    internal string StageId => _stageId;
    internal VehicleSpecs Specs => _specs;
    internal CockpitSpecs? CockpitSpecs => _specs.Cockpit;
    internal float DefaultFrontBrakePercent => _specs.DefaultFrontBrakeSharePercent;
    internal float FuelDensityKgPerLiter => _fuelDensityKgPerLiter;
    internal int ForwardGears => _definition.Physics.Gearbox.ForwardRatios.Count;
    internal StageSetup Stage => _stage;
    internal ReplayConditions Conditions => _conditions;
    public AudioProfile AudioProfile => _audioProfile;
    internal VehiclePackageDefinition Definition => _definition;

    internal VehicleSpawn Spawn => Composed.Spawn;
    internal float StaticSagMeters => Composed.StaticSagMeters;
    internal TrackWaterState? Water => Composed.Water;
    internal TrackRubberState? Rubber => Composed.Rubber;
    internal SkidMarkQueue? SkidMarks => _composed?.Session.SkidMarks;

    /// <summary>
    /// Fixture de la scène tests/godot/verify_rubber_overlay.gd : peint la grille de gomme (gomme, billes, débris par décalage latéral en m),
    /// publie l'instantané et rend la texture repliée telle que la reçoit le client. Null sans état de gomme.
    /// </summary>
    public RubberFixture? PaintRubberFixture(Func<float, (float Rubber, float Marbles, float Debris)> byLateralOffset) =>
        PaintRubberFixture(offset => { (float r, float m, float d) = byLateralOffset(offset); return new RubberSample(r, m, d); });

    /// <inheritdoc cref="IGameSession.PaintRubberFixture"/>
    public RubberFixture? PaintRubberFixture(RubberByLateralOffset byLateralOffset)
    {
        if (Composed.Rubber is not { } state) return null;
        RubberGrid grid = state.Grid;
        for (int s = 0; s < grid.StationCells; s++)
            for (int l = 0; l < grid.LateralCells; l++)
            {
                float offset = -grid.HalfWidthMeters + 2 * grid.HalfWidthMeters * l / (grid.LateralCells - 1);
                int i = s * grid.LateralCells + l;
                {
                RubberSample sample = byLateralOffset(offset);
                (grid.Rubber[i], grid.Marbles[i], grid.Debris[i]) = (sample.Rubber, sample.Marbles, sample.Debris);
            }
            }
        state.RefreshDebrisPresence();
        state.PublishIfDue(0);
        if (state.Latest is not { } snapshot) return null;
        byte[] pixels = HostTextureFolding.FoldRubber(snapshot.StationCells, snapshot.LateralCells, snapshot.Rg8, snapshot.Debris8, out int width, out int height);
        return new RubberFixture(snapshot.StationCells, snapshot.LateralCells, snapshot.HalfWidthMeters, width, height, pixels, snapshot.Version,
            snapshot.Debris8.Any(value => value > 0));
    }
    /// <summary>
    /// Fixture de la scène tests/godot/verify_wet_track.gd : publie l'instantané d'eau à t = 0 et rend ses mesures et la texture repliée telle que la
    /// reçoit le client. Null sans état d'eau (piste sèche).
    /// </summary>
    public WaterFixture? PublishWaterFixture()
    {
        if (Composed.Water is not { } state) return null;
        state.PublishIfDue(0);
        if (state.Latest is not { } snapshot) return null;
        byte[] pixels = HostTextureFolding.FoldWater(snapshot.Layout.StationCells, snapshot.Layout.LateralCells, snapshot.R8, out int width, out int height);
        int deepest = 0;
        for (int i = 1; i < snapshot.R8.Length; i++) if (snapshot.R8[i] > snapshot.R8[deepest]) deepest = i;
        RoadGridLayout layout = snapshot.Layout;
        int station = deepest / layout.LateralCells, lateral = deepest % layout.LateralCells;
        return new WaterFixture(snapshot.CloudCover01, snapshot.Intensity, snapshot.OffRoadDepthMeters, width, height, pixels, snapshot.Version,
            station * layout.LengthMeters / layout.StationCells,
            -layout.HalfWidthMeters + 2 * layout.HalfWidthMeters * lateral / (layout.LateralCells - 1), snapshot.R8[deepest])
        { Look = WeatherPublisher.LookAt(snapshot.CloudCover01, snapshot.Intensity, snapshot.OffRoadDepthMeters) };
    }

    internal ReplayStatus? Replay => _replayDirector?.Status;

    public long RequestedAttempt => _loop?.RequestedAttempt ?? 0;
    public bool IsRunning => _loop?.IsRunning ?? false;
    /// <summary>Dernière publication brute lue par <see cref="Tick"/> (défaut avant la première).</summary>
    internal PublishedStep LatestStep { get; private set; }
    /// <summary>Vrai si <see cref="Dispose"/> a pu joindre le thread de la boucle dans le délai.</summary>
    public bool StoppedCleanly { get; private set; } = true;

    internal ComposedSession ComposedSession => Composed;

    /// <summary>Boucle temps réel (lecture de vérification : pause, couple).</summary>
    internal RealtimePhysicsLoop? Loop => _loop;

    private ComposedSession Composed => _composed ?? throw new InvalidOperationException("Call Compose or Start first.");

    internal void SendAction(HostAction action)
    {
        switch (action)
        {
            case HostAction.ResetAttempt: _loop?.QueueReset(); break;
            case HostAction.NextCameraView: _camera.ToggleView(); break;
            case HostAction.ToggleFreeCamera: _camera.ToggleFreeCamera(); break;
            case HostAction.ToggleSuspensionHub: _controls?.ToggleSuspensionHub(); break;
            case HostAction.ToggleInputHud: _controls?.ToggleInputHud(); break;
            case HostAction.BeginEditing: _controls?.BeginEditing(); break;
            case HostAction.EndEditing: _controls?.EndEditing(); break;
            case HostAction.ReplayTogglePause: _replayDirector?.TogglePause(); break;
            case HostAction.ReplaySpeedUp: _replayDirector?.SpeedUp(); break;
            case HostAction.ReplaySpeedDown: _replayDirector?.SpeedDown(); break;
            case HostAction.DashboardPageNext: _dashboardPublisher?.StepPage(1); break;
            case HostAction.DashboardPagePrevious: _dashboardPublisher?.StepPage(-1); break;
        }
    }

    public void NotifyKeyPress(int physicalKeyCode, long timestamp)
    {
        if (physicalKeyCode == HostKeys.Escape)
        {
            HandleEscape();
            return;
        }
        if (_started && _router.OnKey(physicalKeyCode)) return;
        _controls?.NotifyKeyPress(physicalKeyCode, timestamp);
    }

    /// <summary>Échap : jamais remis à <see cref="ControlsService"/>.</summary>
    private void HandleEscape()
    {
        if (_pause is not { } pause || !_started) return;
        if (pause.IsRaised(PauseReason.Editing)) return;
        if (_photo.Active)
        {
            ExitPhoto();
            return;
        }
        if (_controls?.IsKeyHeld(HostKeys.Shift) == true || _options.IsKeyDown?.Invoke(HostKeys.Shift) == true)
        {
            _events.EnqueueQuitRequested();
            return;
        }
        if (_pausedInLauncher)
        {
            if (LinkUsable) { ResumeFromLauncher(); return; }
            _pausedInLauncher = false;
        }
        if (!pause.IsRaised(PauseReason.User) || pause.IsRaised(PauseReason.Countdown))
        {
            if (TryPauseInLauncher("session")) return;
        }
        if (pause.IsRaised(PauseReason.Countdown))
        {
            _resumeRemaining = 0f;
            pause.Set(PauseReason.Countdown, false);
            pause.Set(PauseReason.User, true);
        }
        else if (!pause.IsRaised(PauseReason.User))
            pause.Set(PauseReason.User, true);
        else if (_replayDirector is not null)
            pause.Set(PauseReason.User, false);
        else StartResumeCountdown(pause);
    }

    private void StartResumeCountdown(PauseArbiter pause)
    {
        _resumeRemaining = ResumeCountdownSeconds;
        pause.Set(PauseReason.Countdown, true);
        pause.Set(PauseReason.User, false);
    }

    /// <summary>Durée du décompte de reprise après une pause, en secondes.</summary>
    public const float ResumeCountdownSeconds = 3f;

    public void SetFocused(bool focused) => _controls?.SetFocused(focused);

    /// <summary>Souris transmise par le client : déplacement relatif, molette, boutons.</summary>
    public void NotifyPointer(HostPointerEvent kind, float x, float y)
    {
        if (_started) _router.OnPointer(kind, x, y);
    }

    private readonly InputRouter _router;
    internal bool HasReplay => _replayDirector is not null;
    internal bool IsEditingInput => _pause?.IsRaised(PauseReason.Editing) == true;
    internal bool IsKeyHeld(int code) => _controls?.IsKeyHeld(code) == true || _options.IsKeyDown?.Invoke(code) == true;
    internal void SetFreeInput(in FreeCameraInput input) => _freeInput = input;
    private static readonly RacingGame.Controls.ControlProfile DefaultInputProfile = RacingGame.Controls.ControlDefaults.Hardware("Défaut");
    /// <summary>Affectations lues par <see cref="InputRouter"/> (touches par défaut sans service de commandes).</summary>
    internal RacingGame.Controls.ControlProfile InputProfile => _controls?.ActiveProfile ?? DefaultInputProfile;
    internal IReadOnlyList<RacingGame.Controls.DeviceSample> InputSamples => _controls?.Samples ?? [];
    /// <summary>Vrai pendant un glisser de la caméra libre (le client capture alors la souris).</summary>
    internal bool FreeCameraDragging => _router.Dragging;

    /// <summary>État de pause décidé par l'hôte (Échap, décompte de reprise).</summary>
    public HostPauseState PauseState =>
        _pause is not { } pause ? HostPauseState.Running
        : pause.IsRaised(PauseReason.User) ? (_pausedInLauncher ? HostPauseState.PausedInLauncher : HostPauseState.Paused)
        : pause.IsRaised(PauseReason.Countdown) ? HostPauseState.Resuming
        : HostPauseState.Running;

    /// <summary>Secondes restantes du décompte de reprise ; 0 hors <see cref="HostPauseState.Resuming"/>.</summary>
    public float ResumeCountdown => _pause?.IsRaised(PauseReason.Countdown) == true ? _resumeRemaining : 0f;

    /// <summary>Périphériques simulés (API de vérification) ; null sans <see cref="HostOptions.SimulatedControls"/>.</summary>
    public HostSimulatedControls? SimulatedControls => _simulated;
    private HostSimulatedControls? _simulated;
    private HostSimulatedControls Simulated => _simulated
        ?? throw new InvalidOperationException("partie ouverte sans périphériques simulés.");

    public void SetSimulatedConnected(string fixture, bool connected) => Simulated.SetConnected(fixture, connected);
    public void SetSimulatedAxis(string fixture, int code, float value) => Simulated.SetAxis(fixture, code, value);
    public void SetSimulatedButton(string fixture, int code, bool down) => Simulated.SetButton(fixture, code, down);

    private System.Runtime.GCLatencyMode _previousLatencyMode;
    private bool _latencyModeSet;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _grassCancel.Cancel();
        try { DisposeCore(); }
        finally
        {
            _userLock?.Dispose();
            _userLock = null;
        }
    }

    private void DisposeCore()
    {
        if (_latencyModeSet)
        {
            System.Runtime.GCSettings.LatencyMode = _previousLatencyMode;
            _latencyModeSet = false;
        }
        // Ordre d'arrêt de RacingGameRoot._ExitTree : boucle, audio, désabonnements, détachement des commandes, fin d'application.
        if (_loop is { } loop)
        {
            StoppedCleanly = loop.Stop(TimeSpan.FromSeconds(StopTimeoutSeconds));
            if (!StoppedCleanly) Report(HostLogLevel.Error, "The vehicle simulation did not stop within two seconds.");
            ReportFailure();
            ReportLatency(loop);
        }
        if (StoppedCleanly) FlushRecorder();
        WaitForPendingWrite();
        if (StoppedCleanly) _composed?.Session.Dispose();
        _network?.Attachment.Owner?.Dispose();
        _telemetry?.Dispose(); _telemetry = null;
        _audio?.Dispose();
        _audio = null;
        for (int i = _features.Length - 1; i >= 0; i--) (_features[i] as IDisposable)?.Dispose();
        _rubberFolder.Dispose();
        _waterFolder.Dispose();
        _link?.Send(new EndedMessage("quit"));
        _link?.Dispose();
        _link = null;
        if (_controls is { } controls)
        {
            controls.Cockpit.CameraSettingsChanged -= ApplyCameraSettings;
            controls.Cockpit.CameraFeedback -= RaiseNotice;
            controls.Cockpit.CockpitChanged -= RaiseCockpitMessage;
            controls.SideActionRequested -= OnSideAction;
            _camera.FreeCameraNotice -= RaiseNotice;
            controls.Arbiter = null;
            if (_loop is not null) controls.Detach(_loop);
            if (_ownsControls) controls.Dispose();
        }
    }

    private void Report(HostLogLevel level, string message) => _options.Log?.Invoke(level, message);

    private void ReportFailure()
    {
        if (_loop?.TakeFailure() is not { } failure) return;
        Report(HostLogLevel.Error, $"Vehicle simulation stopped: {failure}");
        if (_faulted) return;
        _faulted = true;
        _faultTick = failure is SimulationFaultException fault ? fault.Tick : -1;
        _events.EnqueueSimulationFault(failure.Message);
    }

    private bool _faulted;
    private long _faultTick = -1;

    internal void RaiseNotice(string message) => _events.EnqueueNotice(message);
    internal void RaiseCockpitMessage(string message) => _events.EnqueueCockpit(message);

    private float? GroundHeightIsoAt(System.Numerics.Vector3 iso) =>
        Terrain.TryQuery(in iso, out TrackSurfaceSample sample) ? sample.HeightMeters : null;
}

