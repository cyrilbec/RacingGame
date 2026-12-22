using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Audio;
using RacingGame.Frontend;
using RacingGame.Frontend.Content;
using RacingGame.Session.Replay;
using RacingGame.Frontend.Settings;
using RacingGame.Frontend.Sky;
using RacingGame.Frontend.Track;
using RacingGame.Host.Features;
using RacingGame.Host.Multiplayer;
using RacingGame.Host.Wildlife;
using RacingGame.Physics.Configuration;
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

        // Sorties de ressenti (éteintes par défaut) : canal tactile et télémétrie sortante.
        OutputSettings outputs = Settings.Outputs;
        bool hapticWanted = Telemetry.OutputsComposer.WantsHaptic(outputs, _options.Audio, _options.AudioBackendFactory is not null || _options.AudioBackendContextFactory is not null);
        // 3. Session et solveur.
        _recordedDamage = _replayFile?.Header.Damage ?? _controls.Cockpit.Current.DamageMode;
        // Multijoueur : sans rejeu seulement. En réseau (héberger, rejoindre) le transport est réel : conditions simulées et pipeline sans objet ; en rejoignant, adversaires et tours viennent du serveur.
        MultiplayerMode multiplayer = _replayFile is null ? _options.Multiplayer : MultiplayerMode.None;
        bool joining = multiplayer == MultiplayerMode.Join;
        NetworkAttachment? network = null;
        Func<RaceCompositionContext, RaceAttachment> attach = multiplayer switch
        {
            MultiplayerMode.Host => context => (network = HostNetworkSession(context)).Attachment,
            MultiplayerMode.Join => context => (network = JoinNetworkSession(context)).Attachment,
            _ => LocalRaceComposer.Attach,
        };
        ComposedSession composed = SessionComposer.Compose(new(_definition.Physics, _specs, _stage, rate, _replayFile,
            _options.DriverOverride, _options.SimulationFactory, _audioProfile.CabinVibration?.HighPassHz, _options.RubberLevel,
            _controls.Cockpit.Current.DamageMode, RecordPlayer: _replayFile is null, Opponents: _replayFile is null && !joining ? OpponentRequests() : null, Race: attach,
            OpponentDriverFactory: _replayFile is null ? _options.OpponentDriverFactory ?? AiOpponentFactory() : null, Wind: _conditions.Wind, RaceLaps: _replayFile is null && !joining ? _options.RaceLaps : 0,
            Network: multiplayer != MultiplayerMode.None ? NetworkConditions.Live : _replayFile is null ? NetworkConditions.FromOptions(_options.NetLatencyMs, _options.NetLossPercent) : default,
            AiPipeline: _replayFile is null && multiplayer == MultiplayerMode.None && _options.AiPipeline, HapticVibration: hapticWanted));
        if (network is not null) composed = ConnectNetwork(composed, network, multiplayer);
        Report(HostLogLevel.Info, $"Vehicle solver: {composed.Solver.GetType().FullName}");

        if (_controls.Cockpit.Current.DamageMode != DamageMode.Off) _damageMaxCrush = SessionInfoBuilder.DamageZones(_specs.Damage);
        // 4. Audio : fabrique du moteur, sinon silence.
        if (AudioComposed)
        {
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
            _audio.HapticLevelsEnabled = outputs.TelemetryEnabled;
            if (hapticWanted)
                _audio.Haptics = Telemetry.OutputsComposer.OpenHaptic(outputs, _audioProfile.CabinVibration, composed.Session.HapticVibration,
                    message => Report(HostLogLevel.Warning, message));
        }
        _interpolator = new(rate);

        // 5. Traces de gomme et boucle temps réel.
        if (_options.SkidMarks) composed.Session.ConfigureSkidMarks(SkidMarkSettings.For(_specs.PhysicsModel is not null));
        RealtimeLoopOptions loopOptions = _options.LoopOptions ?? LoadLoopOptions(userData);
        _loop = new RealtimePhysicsLoop(composed.Session, composed.Spawn, loopOptions);
        _pause = new PauseArbiter(_loop);
        _controls.Arbiter = _pause;
        _composed = composed;
        _info = SessionInfoBuilder.Build(_definition, in _specs, _fuelDensityKgPerLiter, composed.StaticSagMeters, composed.Spawn, _coordinates, _stageId, _stage,
            composed.Rubber, composed.Water, _conditions, _store,
            // Un rejeu porte la livrée de son enregistrement (vide : par défaut) ; la livrée du launcher ne vaut que pour une session vivante.
            _replayFile is { } recorded ? recorded.Header.LiveryId : _options.LiveryId, _options.GrassZones ? _grassCancel.Token : null) with
        {
            LastReplayPath = Path.Combine(ReplayDirectory, LastReplayName),
            FfbStatusLabels = string.Join('\n', Enum.GetValues<RacingGame.ForceFeedback.ForceFeedbackStatus>().Select(s => HostBuffers.DescribeFfbStatus((byte)s))),
            TracksideObjects = BuildTracksideObjects(),
        };
        if (_opponentVehicles.Count > 0)
        {
            VehicleSpawn[] grid = GridSpawns.Behind(_stage, composed.Spawn, _opponentVehicles.Count);
            VehicleInfo[] infos = new VehicleInfo[grid.Length];
            for (int i = 0; i < infos.Length; i++)
            {
                VehicleSpecs opponentSpecs = _opponentVehicles[i].Specs;
                _stage.GetSpawn(in opponentSpecs, out float sag);
                VehiclePackageDefinition opponentDefinition = _opponentVehicles[i].Definition;
                // Livrée d'un adversaire : une autre que celle du joueur quand c'est la même voiture (grille variée, identique pour tous les clients).
                string? opponentLivery = opponentDefinition.Visual.ResolveLiveries()?.OpponentLivery(
                    opponentDefinition.Id == _definition.Id ? _info.Vehicle.Visual.LiveryId : null, i);
                // Un rejeu garde les livrées de l'enregistrement.
                if (_replayFile?.Hybrid?.Participants.FirstOrDefault(p => p.ParticipantId == i + 1) is { LiveryId.Length: > 0 } recordedLivery) opponentLivery = recordedLivery.LiveryId;
                infos[i] = SessionInfoBuilder.Vehicle(opponentDefinition, in opponentSpecs,
                    opponentDefinition.Physics.Fuel?.DensityKgPerLiter ?? 0.745f, sag, grid[i], _coordinates, _store, opponentLivery);
            }
            _info = _info with { Opponents = infos };
        }
        ConfigureWildlife(composed);
        _buffers = new HostBuffers(SkidMarkQueue.DefaultCapacity, RubberCapacity(composed), WaterCapacity(composed), birdCapacity: _birdDefinition is null ? 0 : HostBufferLimits.BirdCapacity, tracksideCapacity: _info.TracksideObjects.Count);
        _buffers.ConfigureTrackside(_info.TracksideObjects);
        // Lecture unique à l'ouverture de la session : le pas ne lit aucun fichier.
        HostSettings settings = Settings;
        HostRenderQuality quality = settings.RenderQuality;
        int Effective(HostRenderSetting s) => RenderSettingTable.Effective(s, quality, settings.RenderSetting(s), _options.Content.Engine);
        _emitterCapacityPercent = Effective(HostRenderSetting.EmitterCapacity);
        _particleLighting = Effective(HostRenderSetting.ParticleLighting) != 0;
        // Ciel : réglage Heure lu au départ de la séance ; site absent en mode Date : mode Actuel, journalisé une fois.
        SiteInfo? site = SiteData.Load(_store, _stageId);
        if (Settings.Time.Mode == HostTimeMode.Date && site is null) Report(HostLogLevel.Warning, $"SITE absent {_stageId}");
        HostFeatureContext features = new()
        {
            Options = _options, Definition = _definition, Specs = _specs, OpponentSpecs = [.. _opponentVehicles.Select(o => o.Specs)],
            StepsPerSecond = rate.FrequencyHz, FuelDensityKgPerLiter = _fuelDensityKgPerLiter, ReplayDurationSeconds = _replayFile?.DurationSeconds ?? 0d, Info = _info,
            Settings = settings, Store = _store, StageId = _stageId, Site = site, DashboardLimits = _dashboardLimits,
            EffectiveRender = Effective, WeatherSources = WeatherSourcesOfFrame,
            Buffers = _buffers, Coordinates = _coordinates, Composed = composed, Stage = _stage, BodyMotion = _bodyMotion,
            StandingsHudEnabled = () => _controls?.StandingsHudVisible ?? true,
            ScatterRadiusMeters = ScatterRadiusMeters, UserSettings = () => _userSettings, Photo = _photo, Camera = _camera, CycleCameraView = _camera.ToggleView,
            GroundHeightIso = GroundHeightIsoAt, BirdDefinition = _birdDefinition, BirdDensity = WildlifeDensity,
            ViewerIsoPosition = () => _hasViewerPose ? _coordinates.ToIsoPosition(_viewerPose.Position) : null,
            VehicleSha = _options.Ghost ? _vehicleSha ??= Fingerprint($"{_vehicleDirectory}/vehicle.json") : "",
            StageSha = _options.Ghost ? _stageSha ??= Fingerprint($"stages/{_stageId}/stage.json") : "",
            Log = message => Report(HostLogLevel.Info, message),
        };
        _features = HostFeatures.Build(features);
        _resettable = [.. _features.OfType<IResettableFeature>()];
        _featureTicks = new long[_features.Length];
        if (_rainOverride >= 0f) _weatherPublisher?.SetRainOverride(_rainOverride);
    }

    private NetworkAttachment? _network;
    private Func<double>? _clockRate;

    /// <summary>Port d'écoute de la partie hébergée (0 hors hébergement) ; valable après <see cref="Compose"/>.</summary>
    internal int HostedPort => _network?.Port ?? 0;

    // Empreintes de la partie : solveur (révision du modèle, indépendante du véhicule), circuit, conditions de départ et véhicule du joueur (contrat-fil.md, section 3).
    private JoinFingerprints NetworkFingerprints()
    {
        byte[] Bytes(string path)
        {
            try { return _options.Content.ReadBytes(path); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return []; }
        }
        return RacingGame.Race.Server.NetworkFingerprints.Build(_stage, Bytes($"stages/{_stageId}/stage.json"), _options.RubberLevel, Bytes($"{_vehicleDirectory}/vehicle.json"), _vehicleId);
    }

    private NetworkAttachment HostNetworkSession(RaceCompositionContext context)
    {
        byte[]? key = null;
        if (_options.HostKey is { Length: > 0 } text)
        {
            key = new byte[ConnectionCode.KeyBytes];
            if (!ConnectionCode.TryDecodeKey(text, key)) throw new NetworkSessionException("Clé de partie invalide : 26 caractères en base32 attendus.");
        }
        System.Net.IPAddress bind = _options.HostBindAddress is { Length: > 0 } address ? System.Net.IPAddress.Parse(address) : System.Net.IPAddress.Any;
        // Le contenu doit être sur disque pour que le serveur vérifie le véhicule des arrivants.
        string? vehicles = _options.Content.TryGetDiskPath($"{_vehicleDirectory}/vehicle.json", out string manifest) ? Path.GetDirectoryName(Path.GetDirectoryName(manifest)) : null;
        NetworkAttachment hosted = NetworkSessions.Host(context, bind, _options.HostPort, key, NetworkFingerprints(), vehicles);
        // Le serveur de l'hébergement vérifie les tours des humains distants, sur un circuit ouvert pour la vérification seule (contrat-verification.md, section 2).
        if (vehicles is not null && hosted.Attachment.LocalServer is HostedLocalServer { Inner: { } server })
        {
            IContentStore store = _store;
            string stageId = _stageId;
            SimulationSettings simulation = SimulationSettings.Load(_options.Content.UserDataDirectory);
            ReplayConditions conditions = _conditions;
            StageSetup OpenStage()
            {
                StageSetup opened = StageCatalog.ReadPackage(store, stageId).Load(file => StageCatalog.Open(store, stageId, file), simulation.TracksidePhysics, simulation.TireBarriers);
                return conditions.IsDefault ? opened : opened.WithConditions(conditions.Weather, conditions.InitialWater, conditions.TireCompound, conditions.TireBlanketC);
            }
            server.UseVerification(new LapVerificationContent(OpenStage, stageId, _stageSha ??= Fingerprint($"stages/{stageId}/stage.json"), vehicles, _options.RubberLevel));
        }
        return hosted;
    }

    private NetworkAttachment JoinNetworkSession(RaceCompositionContext context)
    {
        try { return NetworkSessions.Join(context, _options.JoinCode ?? "", NetworkFingerprints()); }
        catch (NetworkSessionException exception)
        {
            RaiseNotice(exception.Message);
            throw;
        }
    }

    // Après la composition : le joueur de l'hôte se présente au serveur, celui qui rejoint attend l'instantané de la piste et prend place derrière la grille.
    private ComposedSession ConnectNetwork(ComposedSession composed, NetworkAttachment network, MultiplayerMode mode)
    {
        _network = network;
        _clockRate = network.Attachment.ClockRate;
        PhysicsSession session = composed.Session;
        if (network.Attachment.LocalServer is HostedLocalServer hosted)
        {
            hosted.Player = network.Attachment.Connection;
            hosted.DescribePlayer = () => session.PlayerDescription;
        }
        if (mode != MultiplayerMode.Join) return composed;
        if (network.ServerStep > 0) session.AwaitTrackSnapshot();
        // Les IA et l'hôte occupent la grille : un joueur qui arrive se range loin derrière (une place par participant).
        int index = JoinRowFirstIndex + network.Participant.Value % JoinRowCount;
        return composed with { Spawn = GridSpawns.Behind(_stage, composed.Spawn, index + 1)[index] };
    }

    private const int JoinRowFirstIndex = 24, JoinRowCount = 8;

    private RacingGame.Frontend.Wildlife.BirdWorldDefinition? _birdDefinition;
    private HostBirdDensity WildlifeDensity => _options.Birds ?? Settings.Wildlife.Birds;

    /// <summary>Oiseaux (plan 64) : actifs seulement avec un <c>wildlife.json</c> et une densité autre que <c>None</c> ; sinon rien n'est alloué.</summary>
    private void ConfigureWildlife(ComposedSession composed)
    {
        _birdDefinition = null;
        if (WildlifeDensity != HostBirdDensity.None)
            _birdDefinition = RacingGame.Frontend.Wildlife.WildlifeData.TryLoad(_store, _stageId);
        if (_birdDefinition is not null) composed.Session.ConfigureWildlifeTraffic();
        // Désactivation totale : le client ne reçoit aucune espèce, donc ne charge rien.
        else if (_info?.StageScene is { } scene && scene.Birds.Species.Count > 0) _info = _info with { StageScene = scene with { Birds = new BirdSceneInfo([]) } };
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
            _audio?.ConfigureWipers([wiperSpecs.MotorBodyMeters, .. wiperSpecs.Blades.Select(blade => blade.PivotBodyMeters)]);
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
        OutputSettings outputs = Settings.Outputs;
        bool telemetryOut = outputs.TelemetryEnabled && !_options.OfflineStep;
        if (telemetryOut) loop.EnableTelemetryTap();
        if (_options.OfflineStep) loop.StartOffline();
        else loop.Start();
        if (telemetryOut)
            _telemetry = Telemetry.OutputsComposer.StartTelemetry(outputs, loop, () => _audio?.HapticLevels ?? default, _audio is not null,
                _vehicleId, _stageId, message => Report(HostLogLevel.Warning, message));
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
    /// Pilotes des adversaires, créés une fois à la composition. Avec <see cref="HostOptions.OpponentCapability"/> (harnais) : un <see cref="AiDriver"/> sur l'axe du couloir,
    /// allure .8, comme le scénario « adversaires : grille IA ». Sinon : la grille <see cref="AiRoster"/>, sur la ligne apprise du contenu, du cache ou de repli.
    /// </summary>
    private Func<int, IDriverCommandSource> AiOpponentFactory()
    {
        if (_opponentVehicles.Count == 0) return _ => new ParkedDriver();
        if (_options.OpponentCapability is not { } capabilityOf)
        {
            Action<string> warn = message => Report(HostLogLevel.Warning, message);
            AiLineSource lines = new(relative => _options.Content.TryGetDiskPath(relative, out string path) ? path : null,
                _options.AiLineCacheDirectory ?? AiLineSource.DefaultCacheDirectory, warn);
            AiRosterCar[] cars = [.. _opponentVehicles.Select((vehicle, i) => new AiRosterCar(_options.Opponents[i], vehicle.Specs, vehicle.Definition.Physics))];
            return new AiRoster(lines, _options.AiLevel).Factory(_stage, _stageId, cars);
        }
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

    /// <summary>Audio éteint (<see cref="HostAudio.None"/> sans fabrique du moteur) : aucun runtime, <c>UpdateAudio</c> ne fait rien.</summary>
    private bool AudioComposed => _options.Audio != HostAudio.None || _options.AudioBackendContextFactory is not null || _options.AudioBackendFactory is not null;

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
            case RacingGame.Controls.ControlActionKind.DashboardPageNext: _dashboardPublisher?.StepPage(1); _events.EnqueueAction(HostAction.DashboardPageNext); break;
            case RacingGame.Controls.ControlActionKind.DashboardPagePrevious: _dashboardPublisher?.StepPage(-1); _events.EnqueueAction(HostAction.DashboardPagePrevious); break;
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
