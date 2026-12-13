using System.Numerics;
using RacingGame.AI;
using RacingGame.Audio;
using RacingGame.Frontend;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Frontend.Track;
using RacingGame.Host.Wildlife;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Driving;
using RacingGame.Session.Hosting;

namespace RacingGame.Host;

// Composition : Compose assemble la session, Start la branche et la lance.
public sealed partial class GameHost
{
    /// <summary>
    /// Assemble la session sans démarrer la boucle : commandes (créées si l'appelant n'en a pas fourni), solveur, audio, traces,
    /// boucle temps réel. Après cet appel le moteur peut lire <see cref="Spawn"/>, <see cref="Water"/>, <see cref="Rubber"/>…
    /// Idempotent ; <see cref="Start"/> l'appelle au besoin.
    /// </summary>
    public void Compose()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_composed is not null) return;
        string userData = _options.Content.UserDataDirectory;

        _controls = _options.Controls;
        if (_controls is null)
        {
            IReadOnlyList<RacingGame.Controls.IControlBackend> backends = _options.ControlBackendsFactory?.Invoke(_options.WindowHandle) ?? [];
            if (_options.SimulatedControls)
            {
                _simulated = new HostSimulatedControls();
                backends = [.. backends, _simulated.Backend];
            }
            _controls = new ControlsService(new ControlsServiceOptions
            {
                UserDataDirectory = userData,
                WindowHandle = _options.WindowHandle,
                IsKeyDown = _options.IsKeyDown,
                Backends = backends,
                Processors = _options.ForceFeedbackProcessors,
                // Horloge des horodatages de couple : celle de la boucle injectée (vérification), Stopwatch en jeu.
                Clock = _options.LoopOptions?.Clock,
            });
            _ownsControls = true;
        }

        // Le mode de dégâts est celui des réglages de cette voiture : l'identifiant est donc posé avant la lecture (contrat : Create lit
        // VehicleUserSettings.DamageMode).
        _controls.Cockpit.VehicleId = _vehicleId;
        // Les réglages de cockpit (ABS, antipatinage…) sont utilisables dès Compose, par GameHost.Options.
        _controls.Cockpit.ConfigureCockpit(_specs.Cockpit, _specs.DefaultFrontBrakeSharePercent);
        // Seul un rétroviseur central en reflet se règle (un écran de caméra ne se vise pas).
        _controls.Cockpit.CenterMirrorAdjustable = _definition.Visual is { Nodes.CenterMirror: not null, CenterMirrorIsCamera: false };

        // 2. Fréquence : en-tête du rejeu, sinon réglage.
        SimulationRate rate = _replayFile is { } header ? new SimulationRate(header.Header.PhysicsHz) : _controls.SimulationRate;

        // 3. Session et solveur.
        _recordedDamage = _replayFile?.Header.Damage ?? _controls.Cockpit.Current.DamageMode;
        ComposedSession composed = SessionComposer.Compose(new(_definition.Physics, _specs, _stage, rate, _replayFile,
            _options.DriverOverride, _options.SimulationFactory, _audioProfile.CabinVibration?.HighPassHz, _options.RubberLevel,
            _controls.Cockpit.Current.DamageMode, RecordPlayer: _replayFile is null, Opponents: OpponentRequests(),
            OpponentDriverFactory: _options.OpponentDriverFactory ?? AiOpponentFactory(), Wind: _conditions.Wind));
        Report(HostLogLevel.Info, $"Vehicle solver: {composed.Solver.GetType().FullName}");

        // 4. Audio : fabrique du moteur, sinon silence.
        IAudioBackend backend;
        try
        {
            backend = CreateAudioBackend();
        }
        catch (Exception exception)
        {
            Report(HostLogLevel.Warning, $"FMOD Core audio is unavailable; continuing silently: {exception.GetBaseException().Message}");
            backend = new NullAudioBackend();
        }
        _audio = NewAudioRuntime(backend);
        _interpolator = new(rate);

        // 5. Traces de gomme et boucle temps réel.
        composed.Session.ConfigureSkidMarks(SkidMarkSettings.For(_specs.PhysicsModel is not null));
        RealtimeLoopOptions loopOptions = _options.LoopOptions ?? LoadLoopOptions(userData);
        _loop = new RealtimePhysicsLoop(composed.Session, composed.Spawn, loopOptions);
        _pause = new PauseArbiter(_loop);
        _controls.Arbiter = _pause;
        _composed = composed;
        _info = SessionInfoBuilder.Build(_definition, in _specs, _fuelDensityKgPerLiter, composed.StaticSagMeters, composed.Spawn, _coordinates, _stageId, _stage,
            composed.Rubber, composed.Water, _conditions, _store) with
        {
            LastReplayPath = Path.Combine(ReplayDirectory, LastReplayName),
            FfbStatusLabels = string.Join('\n', Enum.GetValues<RacingGame.ForceFeedback.ForceFeedbackStatus>().Select(s => HostBuffers.DescribeFfbStatus((byte)s))),
            TracksideObjects = BuildTracksideObjects(),
        };
        _cameraDirector.ConfigureRoad(_info.Stage.RoadFrameAt, _info.Stage.RoadLengthMeters, _info.Stage.StartStation, _coordinates, GroundHeightIsoAt);
        if (_opponentVehicles.Count > 0)
        {
            VehicleSpawn[] grid = GridSpawns.Behind(_stage, composed.Spawn, _opponentVehicles.Count);
            VehicleInfo[] infos = new VehicleInfo[grid.Length];
            for (int i = 0; i < infos.Length; i++)
            {
                VehicleSpecs opponentSpecs = _opponentVehicles[i].Specs;
                _stage.GetSpawn(in opponentSpecs, out float sag);
                infos[i] = SessionInfoBuilder.Vehicle(_opponentVehicles[i].Definition, in opponentSpecs,
                    _opponentVehicles[i].Definition.Physics.Fuel?.DensityKgPerLiter ?? 0.745f, sag, grid[i], _coordinates, _store);
            }
            _info = _info with { Opponents = infos };
        }
        _tires = _info.Vehicle.Visual.TireDeformation is { } tireVisual
            ? new TyresPublisher(new TireDeformationVisualSettings(tireVisual.RadialGain, tireVisual.LateralGain, tireVisual.LongitudinalGain,
                tireVisual.BulgeFactor, tireVisual.InfluenceAngleDegrees * MathF.PI / 180f, tireVisual.MaxDeflectionFraction, tireVisual.SmoothingSeconds))
            : null;
        ConfigureWildlife(composed);
        _buffers = new HostBuffers(SkidMarkQueue.DefaultCapacity, RubberCapacity(composed), WaterCapacity(composed), birdCapacity: _birdDefinition is null ? 0 : HostBufferLimits.BirdCapacity, tracksideCapacity: _info.TracksideObjects.Count) { Windscreen = _windscreen, Verge = _vergePublisher, Scatter = _scatterPublisher };
        _buffers.ConfigureTrackside(_info.TracksideObjects);
        _scatterPublisher.Configure(_info.Stage, _coordinates, _buffers.RubberTexture.Length);
        _particlePublisher.ConfigureTrackside(_info.TracksideObjects.Count);
        _particlePublisher.Configure(0, _info.Vehicle.Dynamics.FrontWheelRadiusMeters, _info.Vehicle.Dynamics.WheelRadiusMeters);
        {
            // Lecture unique à l'ouverture de la session : le pas ne lit aucun fichier.
            HostSettings settings = Settings;
            HostRenderQuality quality = settings.RenderQuality;
            int Effective(HostRenderSetting s) => RenderSettingTable.Effective(s, quality, settings.RenderSetting(s), _options.Content.Engine);
            _effectsPublisher.ConfigureDensity(Effective(HostRenderSetting.ParticleDensity));
            _particlePublisher.ConfigureSprayRange(Effective(HostRenderSetting.SprayRange));
            _emitterCapacityPercent = Effective(HostRenderSetting.EmitterCapacity);
            _particleLighting = Effective(HostRenderSetting.ParticleLighting) != 0;
            _lampsPublisher.Configure(settings.Time.Headlights, Effective(HostRenderSetting.OpponentLights));
        }
        {
            IReadOnlyList<VehicleInfo> opponentInfos = _info.Opponents;
            for (int i = 0; i < opponentInfos.Count && i + 1 < FrameView.MaxSprayCars; i++)
            {
                VehicleDynamicsInfo d = opponentInfos[i].Dynamics;
                _particlePublisher.Configure(i + 1, d.FrontWheelRadiusMeters, d.WheelRadiusMeters);
                // Centres de roue dans le repère de la caisse (ISO) : mêmes formules que VehicleSpecs.GetWheelOffset.
                _particlePublisher.ConfigureWheelOffsets(i + 1, [
                    WheelOffset(d, true, true), WheelOffset(d, true, false), WheelOffset(d, false, true), WheelOffset(d, false, false)]);
            }
        }
        // Ciel : réglage Heure lu au départ de la séance ; site absent en mode Date : mode Actuel, journalisé une fois.
        SiteInfo? site = SiteData.Load(_store, _stageId);
        _skyPublisher.Configure(site, Settings.Time, Settings.Time.Rate, SeasonData.LoadClimate(_store, _stageId), _stageId, (uint)Settings.Weather.Seed);
        if (Settings.Time.Mode == HostTimeMode.Date && site is null) Report(HostLogLevel.Warning, $"SITE absent {_stageId}");
        _seasonPublisher.Configure(site, SeasonData.LoadSiteSeason(_store, _stageId), SeasonData.LoadSpeciesIds(_store), SeasonData.LoadPhenology(_store),
            Settings.Time.Season == HostSeasonMode.Date && Settings.IsRenderEffectEnabled(HostRenderEffect.Seasons));
        BuildFramePublishers();
        if (_birdDefinition is { } birds)
            _birdPublisher = new BirdPublisher(new BirdWorld(birds, WildlifeDensity), birds, composed.Session.WildlifeTraffic!, _buffers, WeatherSourcesOfFrame,
                () => _hasViewerPose ? _coordinates.ToIsoPosition(_viewerPose.Position) : null);
    }

    private RacingGame.Frontend.Wildlife.BirdWorldDefinition? _birdDefinition;
    private HostBirdDensity WildlifeDensity => _options.Birds ?? Settings.Wildlife.Birds;

    /// <summary>Oiseaux (plan 64) : actifs seulement avec un <c>wildlife.json</c> et une densité autre que <c>None</c> ; sinon rien n'est alloué.</summary>
    private void ConfigureWildlife(ComposedSession composed)
    {
        _birdDefinition = null;
        _birdPublisher = null;
        if (WildlifeDensity != HostBirdDensity.None)
            _birdDefinition = RacingGame.Frontend.Wildlife.WildlifeData.TryLoad(_store, _stageId);
        if (_birdDefinition is not null) composed.Session.ConfigureWildlifeTraffic();
        // Désactivation totale : le client ne reçoit aucune espèce, donc ne charge rien.
        else if (_info?.StageScene is { } scene && scene.Birds.Species.Count > 0) _info = _info with { StageScene = scene with { Birds = new BirdSceneInfo([]) } };
    }

    private static System.Numerics.Vector3 WheelOffset(VehicleDynamicsInfo d, bool front, bool left)
    {
        float half = (front ? d.FrontTrackMeters : d.RearTrackMeters) * 0.5f;
        return new(front ? d.FrontAxleOffsetMeters : d.RearAxleOffsetMeters, (left ? half : -half) - d.CenterOfMassLateralOffsetMeters,
            (front ? d.FrontWheelRadiusMeters : d.WheelRadiusMeters) - d.CenterOfMassHeightMeters);
    }

    /// <summary>
    /// Raccorde et lance : balais d'essuie-glace, commandes, réglages de caméra, boucle, puis rejeu. Les nœuds du moteur sont
    /// construits entre <see cref="Compose"/> et cet appel.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_started) throw new InvalidOperationException("The host can only be started once.");
        Compose();
        ComposedSession composed = Composed;
        RealtimePhysicsLoop loop = _loop!;
        ControlsService controls = _controls!;
        ConnectLink();

        // 7. Essuie-glaces : les spécifications viennent du modèle visuel, résolues avant le démarrage de la boucle.
        if (_definition.Visual.Wipers is { } wipers && _options.WiperGeometryProvider?.Invoke() is { } geometry)
        {
            WiperSpecs wiperSpecs = VehicleConfigurationInfo.ResolveSpecs(wipers, geometry);
            if (_options.WiperSpecsOverride is { } adjust) wiperSpecs = adjust(wiperSpecs);
            composed.Session.ConfigureWipers(wiperSpecs, _audioProfile.Wipers is not null);
            _audio!.ConfigureWipers([wiperSpecs.MotorBodyMeters, .. wiperSpecs.Blades.Select(blade => blade.PivotBodyMeters)]);
        }

        // Support de la caméra capot : présentation seule, jamais lu par le solveur.
        if (_definition.Visual.ResolveHoodCamera() is { } hoodCamera)
        {
            _camera.HoodPitchDownDegrees = hoodCamera.PitchDownDegrees;
            // Sans position imposée (essais), l'œil capot est celui que l'hôte déduit de la boîte de la caisse reçue avant le départ.
            if (hoodCamera.Mount is { } mount && (_options.HoodMountProvider?.Invoke() ?? _bodyAnchors?.Hood) is { } mountPosition)
                composed.Session.ConfigureHoodMount(mount, mountPosition);
        }

        // 9. Commandes : le retour de force reste coupé pendant un rejeu (rien n'est conduit).
        controls.Attach(loop, composed.Driver, loop.QueueReset,
            () => _displayedAttempt == loop.RequestedAttempt ? _engagedGear : null, forceFeedback: _replayFile is null);
        controls.Cockpit.CockpitChanged += RaiseCockpitMessage;
        controls.Cockpit.CameraSettingsChanged += ApplyCameraSettings;
        controls.Cockpit.CameraFeedback += RaiseNotice;
        controls.SideActionRequested += OnSideAction;
        _camera.FreeCameraNotice += RaiseNotice;
        // Les actions de FOV suivent la vue active ; sans valeur stockée, le FOV capot est celui du manifeste.
        controls.Cockpit.HoodViewActive = () => _camera.View == CameraRig.CameraView.Hood;
        controls.Cockpit.DefaultHoodFovDegrees = _definition.Visual.ResolveHoodCamera()?.FovDegrees ?? CameraRig.BaseFov;
        ApplyCameraSettings();

        // 10. Boucle, puis rejeu (ordre de l'inventaire : le directeur lit RequestedAttempt après le démarrage).
        _started = true;
        PrefillRecorder();
        // Les collectes bloquantes de génération 2 sont évitées pendant la session ; Dispose restaure le mode.
        _previousLatencyMode = System.Runtime.GCSettings.LatencyMode;
        System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
        _latencyModeSet = true;
        if (_options.OfflineStep) loop.StartOffline();
        else loop.Start();
        if (_replayFile is { } replay)
            _replayDirector = new ReplayDirector(loop, replay, _options.ReplayStartsPaused, loop.QueueReset, _pause!, RaiseNotice);
    }

    /// <summary>Adversaires de la session : grille derrière la pose de départ du joueur, pilote fourni par la fabrique de la composition.</summary>
    private IReadOnlyList<OpponentRequest>? OpponentRequests()
    {
        if (_opponentVehicles.Count == 0) return null;
        VehicleSpawn player = _stage.GetSpawn(in _specs, out _);
        VehicleSpawn[] grid = GridSpawns.Behind(_stage, player, _opponentVehicles.Count);
        OpponentRequest[] requests = new OpponentRequest[grid.Length];
        for (int i = 0; i < requests.Length; i++)
            requests[i] = new OpponentRequest(_opponentVehicles[i].Definition.Physics, _opponentVehicles[i].Specs, grid[i], null);
        return requests;
    }

    /// <summary>
    /// Pilotes des adversaires : un <see cref="AiDriver"/> par adversaire (ligne à l'axe du couloir, allure .8, comme le scénario « adversaires : grille IA »),
    /// créé une fois à la composition. Sans capacité de conduite fournie (<see cref="HostOptions.OpponentCapability"/>), l'adversaire reste immobile.
    /// </summary>
    private Func<int, IDriverCommandSource> AiOpponentFactory()
    {
        if (_options.OpponentCapability is not { } capabilityOf || _opponentVehicles.Count == 0) return _ => new ParkedDriver();
        RacingLine line = RacingLine.Constant(new DrivableCorridor(_stage), 0f);
        Dictionary<string, DriverCapability> capabilities = [];
        return index =>
        {
            string id = _options.Opponents[index];
            VehicleSpecs specs = _opponentVehicles[index].Specs;
            if (!capabilities.TryGetValue(id, out DriverCapability? capability)) capabilities[id] = capability = capabilityOf(id, specs);
            return new AiDriver(in specs, line, capability, OpponentPace);
        };
    }

    private const float OpponentPace = .8f;

    /// <summary>Dossier disque de <c>audio/impacts</c> (contenu commun) ; null si le contenu n'est pas sur disque.</summary>
    private string? ImpactSamplesDirectory() =>
        _options.Content.TryGetDiskPath("audio/impacts/impacts.json", out string manifest) ? Path.GetDirectoryName(manifest) : null;

    /// <summary>Dossier disque de <c>audio/surfaces</c> ; null si le contenu n'est pas sur disque.</summary>
    private string? SurfaceSamplesDirectory() =>
        _options.Content.TryGetDiskPath("audio/surfaces/README.md", out string readme) ? Path.GetDirectoryName(readme) : null;

    /// <summary>Audio runtime with the stage's acoustic field (impact materials, reverb input) and the reverb tuning; both optional.</summary>
    private AudioRuntime NewAudioRuntime(IAudioBackend backend)
    {
        Action<string> warn = message => Report(HostLogLevel.Warning, message);
        AcousticField? field = null;
        if (_options.Content.TryGetDiskPath($"stages/{_stageId}/{AcousticField.HeaderName}", out string header))
            field = AcousticField.Load(Path.GetDirectoryName(header)!, warn);
        ReverbTuning tuning = _options.Content.TryGetDiskPath($"audio/{ReverbTuning.FileName}", out string tuningPath)
            ? ReverbTuning.Load(tuningPath, warn) : new ReverbTuning();
        return new AudioRuntime(backend, _audioProfile)
        {
            Settings = Settings.Audio, AcousticField = field, MaterialLookup = field, ReverbTuning = tuning
        };
    }

    private IAudioBackend CreateAudioBackend()
    {
        if (_options.AudioBackendContextFactory is { } contextFactory)
        {
            Action<string> warn = message => Report(HostLogLevel.Warning, message);
            StudioBankSource? banks = StudioBankLocator.Load(_store, _audioProfile, _vehicleDirectory, warn);
            return contextFactory(new AudioBackendContext(_audioProfile, banks, warn));
        }
        if (_options.AudioBackendFactory is { } factory) return factory();
        if (_options.Audio == HostAudio.Fmod)
        {
            Action<string> warn = message => Report(HostLogLevel.Warning, message);
            StudioBankSource? banks = StudioBankLocator.Load(_store, _audioProfile, _vehicleDirectory, warn);
            return new RacingGame.Audio.Fmod.FmodCoreAudioBackend(_audioProfile, banks, warn, ImpactSamplesDirectory(), SurfaceSamplesDirectory());
        }
        return new NullAudioBackend();
    }

    private RacingGame.Controls.VehicleUserSettings? _userSettings;

    private void ApplyCameraSettings()
    {
        if (_controls is null) return;
        // Lecture unique : Current copie les réglages (allocation), le Tick lit la copie.
        RacingGame.Controls.VehicleUserSettings user = _controls.Cockpit.Current;
        _userSettings = user;
        _camera.ApplySettings(user);
        _camera.HoodFovDegrees = user.HoodFovDegrees ?? _controls.Cockpit.DefaultHoodFovDegrees;
    }

    private FfbTuner? _ffbTunerValue;
    private FfbTuner _ffbTuner => _ffbTunerValue ??= new FfbTuner(Options, RaiseNotice);

    internal void OnSideAction(RacingGame.Controls.ControlActionKind kind)
    {
        switch (kind)
        {
            case RacingGame.Controls.ControlActionKind.Camera: _camera.ToggleView(); break;
            case RacingGame.Controls.ControlActionKind.FreeCamera: _camera.ToggleFreeCamera(); break;
            case RacingGame.Controls.ControlActionKind.FreeCameraFly: _camera.ToggleFreeFlight(); break;
            case RacingGame.Controls.ControlActionKind.FreeCameraToggleMode or RacingGame.Controls.ControlActionKind.FreeCameraToggleFrame
                or RacingGame.Controls.ControlActionKind.FreeCameraRecenter:
                _router.RunFreeCameraAction(kind); break;
            case RacingGame.Controls.ControlActionKind.PhotoMode or >= RacingGame.Controls.ControlActionKind.PhotoCapture and <= RacingGame.Controls.ControlActionKind.PhotoExposureIncrease:
                RunPhotoAction(kind); break;
            case RacingGame.Controls.ControlActionKind.Telemetry: TelemetryVisible = !TelemetryVisible; _events.EnqueueAction(HostAction.ToggleTelemetryPanel); break;
            case RacingGame.Controls.ControlActionKind.FfbSettings: if (!TryPauseInLauncher("ffb")) _ffbTuner.Announce(); break;
            case RacingGame.Controls.ControlActionKind.FfbTuneNext or RacingGame.Controls.ControlActionKind.FfbTunePrevious
                or RacingGame.Controls.ControlActionKind.FfbTuneIncrease or RacingGame.Controls.ControlActionKind.FfbTuneDecrease:
                _ffbTuner.Run(kind); break;
            case RacingGame.Controls.ControlActionKind.DashboardPageNext: _dashboardPublisher.StepPage(1); _events.EnqueueAction(HostAction.DashboardPageNext); break;
            case RacingGame.Controls.ControlActionKind.DashboardPagePrevious: _dashboardPublisher.StepPage(-1); _events.EnqueueAction(HostAction.DashboardPagePrevious); break;
        }
    }

    private IReadOnlyList<TracksideObjectInfo> BuildTracksideObjects()
    {
        List<TracksideObjectInfo> objects = new(_stage.TireBarriers.Length + _stage.MobileObjects.Sum(x => 1 + x.Pieces.Length));
        foreach (TireBarrierDefinition barrier in _stage.TireBarriers)
            objects.Add(new TracksideObjectInfo(barrier.Id, null, 1, Array.AsReadOnly(barrier.VisualBindings))
            { PositionMeters = barrier.FaceMeters, Forward = barrier.Normal, Up = barrier.Up,
              ClipCenterMeters = barrier.ClipCenterMeters, ClipHalfSizeMeters = barrier.ClipHalfSizeMeters,
              HalfSizeMeters = new(barrier.VisualDepthMeters * .5f, barrier.HalfWidthMeters, barrier.HalfHeightMeters) });
        foreach (MobileObjectDefinition mobile in _stage.MobileObjects)
        {
            objects.Add(new TracksideObjectInfo(mobile.Id, null, 2, Array.AsReadOnly(mobile.VisualBindings))
            { PositionMeters = mobile.PositionMeters, Forward = mobile.Forward, Up = mobile.Up, HalfSizeMeters = mobile.HalfSizeMeters,
              VisualOriginOffsetMeters = mobile.VisualOriginOffsetMeters });
            foreach (MobilePieceDefinition piece in mobile.Pieces)
            {
                Vector3 side = Vector3.Normalize(Vector3.Cross(mobile.Up, mobile.Forward));
                Matrix4x4 basis = new(mobile.Forward.X, mobile.Forward.Y, mobile.Forward.Z, 0,
                    side.X, side.Y, side.Z, 0, mobile.Up.X, mobile.Up.Y, mobile.Up.Z, 0, 0, 0, 0, 1);
                Quaternion rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis));
                objects.Add(new TracksideObjectInfo($"{mobile.Id}/{piece.Id}", mobile.Id, 2, [])
                { PositionMeters = mobile.PositionMeters + Vector3.Transform(piece.OffsetMeters, rotation), Forward = mobile.Forward,
                    Up = mobile.Up, HalfSizeMeters = piece.HalfSizeMeters, LocalOffsetMeters = piece.OffsetMeters });
            }
        }
        objects.Sort(static (a, b) => StringComparer.Ordinal.Compare(a.Id, b.Id));
        return objects.AsReadOnly();
    }

    private static RealtimeLoopOptions LoadLoopOptions(string userData)
    {
        SimulationSettings settings = SimulationSettings.Load(userData);
        return new(settings.HighPriority, settings.AffinityCore, settings.MaxCatchUpBatches);
    }

    // Instantanés : gomme = canaux RG puis débris (3 octets par cellule), eau = 1 octet par cellule.
    private static int RubberCapacity(ComposedSession composed) =>
        composed.Rubber is { } rubber ? FoldedBytes(rubber.Grid.StationCells, rubber.Grid.LateralCells, 3) : 0;

    private static int WaterCapacity(ComposedSession composed) =>
        composed.Water is { } water ? FoldedBytes(water.Layout.StationCells, water.Layout.LateralCells, 1) : 0;

    private static int FoldedBytes(int stationCells, int lateralCells, int bytesPerPixel)
    {
        (int width, int height) = RubberOverlayGeometry.FoldedSize(stationCells, lateralCells);
        return checked(width * height * bytesPerPixel);
    }
}
