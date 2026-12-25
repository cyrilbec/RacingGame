using RacingGame.Host;
using RacingGame.Race.Protocol;

namespace RacingGame.Harness;

/// <summary>
/// Scénarios « options : ». Dossiers sous <see cref="Path.GetTempPath"/>, jamais %APPDATA%.
/// </summary>
public static partial class OptionsScenarios
{
    // Session de référence (RacingGameRoot.Prepare), voiture et spéciale par défaut :
    // carburant et masse du pilote non touchés (null), gomme 0, météo par défaut de WeatherSettings.
    private const string ReferenceVehicle = "2024_porsche_992_gt3_r";
    private const string ReferenceStage = "sebring";
    private const string ReferenceCompound = "slick";
    private static readonly HostConditions ReferenceConditions = new(HostWeatherPreset.Dry, 40f, 1u, 1d, HostInitialWater.FromWeather, ReferenceCompound);

    // Partie lancée par l'hôte avec les défauts du catalogue : vent d'après la météo, 45°, graine 1, sur la voiture, air à 20 °C.
    private static readonly HostConditions DefaultHostConditions = ReferenceConditions with { Wind = new HostWind(HostWindMode.FromWeather, 45f, 1u, true), AirTemperatureC = 20f, TireBlanketC = 0f };

    // Ordre attendu des groupes et des identifiants, `view.mirror.*` développés.
    private static readonly string[] Groups = ["session", "weather", "time", "car", "setup", "controls", "hud", "ffb", "view", "render", "render-image", "render-light", "render-world", "render-mirrors", "simulation", "wildlife", "outputs"];

    private static readonly string[] ExpectedIds =
    [
        "session.vehicle", "session.stage", "session.compound", "session.livery", "session.fuel", "session.driverMass", "session.rubber",
        "session.opponents", "session.raceLaps", "session.netLatencyMs", "session.netLossPercent", "session.aiPipeline", "session.aiLevel", "session.ghost", "session.opponentVehicle", "session.tireBlankets",
        "session.multiplayer", "session.joinCode", "session.hostPort", "session.connectionCode", "session.newHostKey",
        "weather.preset", "weather.intensity", "weather.seed", "weather.scale", "weather.water", "weather.wind", "weather.winddirection", "weather.windcar",
        "weather.temperature", "weather.climate", "weather.propose",
        "time.mode", "time.date", "time.local", "time.rate", "time.season",
        "wildlife.birds", "car.abs", "car.tc", "car.brakeBias", "car.throttle", "car.engineMap", "car.damage", "car.headlights",
        "setup.profile", "setup.name", "setup.saveAs", "setup.duplicate", "setup.delete", "setup.reset", "setup.status",
        .. RacingGame.Physics.Setup.SetupCatalog.All.Select(d => "setup.value." + d.Id),
        "controls.transmission", "controls.clutch", "controls.wheelRange",
        "hud.inputs", "hud.suspension", "hud.tyres", "hud.standings",
        "ffb.mode", "ffb.gain", "ffb.processor", "ffb.outputLimit", "ffb.lowForceTest", "ffb.sign", "ffb.referenceTorque",
        "ffb.nominalGain", "ffb.lateral", "ffb.vertical", "ffb.longitudinal", "ffb.steeringSystem", "ffb.detail", "ffb.filter",
        "ffb.detailCutoff", "ffb.maxSampleAge", "ffb.gainRamp", "ffb.rate",
        "view.fov", "view.hoodFov", "view.motion",
        "view.mirror.left.yaw", "view.mirror.left.pitch", "view.mirror.right.yaw", "view.mirror.right.pitch",
        "view.mirror.center.yaw", "view.mirror.center.pitch", "view.mirror.left.custom", "view.mirror.right.custom",
        "view.resetFov", "view.resetSeat", "view.resetMirrors",
        // Ressenti de la vue (OptionCatalog.BuildViewFeel) : volant virtuel, extrapolation, regard, horizon, écran, suivi de tête.
        "view.liveWheel", "view.extrapolation", "view.lookAhead", "view.horizon",
        "view.screen.count", "view.screen.diagonal", "view.screen.aspect", "view.screen.distance", "view.screen.fov", "view.screen.sideAngle", "view.computeFov",
        "view.head.enabled", "view.head.port", "view.head.allInterfaces", "view.head.invertYaw", "view.head.invertPitch", "view.head.invertRoll", "view.head.recenter",
        "render.quality", "render.display",
        .. Enum.GetValues<HostRenderEffect>().Select(e => "render.fx." + e.ToString().ToLowerInvariant()),
        // Le niveau du décor ouvre la liste des réglages fins (OptionCatalog.BuildRender).
        .. Enum.GetValues<HostRenderSetting>().OrderBy(s => s == HostRenderSetting.SceneryLevel ? 0 : 1).Select(RenderSettingTable.OptionId),
        "simulation.rate", "simulation.tracksidePhysics", "simulation.tireBarriers",
        "outputs.sharedMemory", "outputs.udp", "outputs.udpAddress", "outputs.udpPort", "outputs.rateHz", "outputs.haptic", "outputs.hapticDevice",
        "outputs.hapticGain", "outputs.drivingSoundVolume", "outputs.engineSynth", "outputs.listening",
    ];

    // Bornes de ForceFeedbackSettings.Validate attendues pour les options `ffb.*` numériques.
    private static readonly (string Id, double Max)[] FfbMaxima =
    [
        ("ffb.gain", 100), ("ffb.outputLimit", 100), ("ffb.referenceTorque", 10_000), ("ffb.nominalGain", 1), ("ffb.lateral", 2),
        ("ffb.vertical", 3), ("ffb.longitudinal", 3), ("ffb.steeringSystem", 2), ("ffb.detail", 3), ("ffb.filter", 100),
        ("ffb.detailCutoff", 500), ("ffb.maxSampleAge", 100), ("ffb.gainRamp", 5_000),
    ];

    // ---- requête de session ----

    public static void Dossier()
    {
        using Scope scope = new();
        Require(HostPaths.UserDataRoot() == scope.Root, "UserDataRoot doit respecter RACINGGAME_USERDATA");
        string godot = HostPaths.UserDataDirectory(HostEngine.Godot), unreal = HostPaths.UserDataDirectory(HostEngine.Unreal);
        Require(godot != unreal && Path.GetDirectoryName(godot) == scope.Root && Path.GetDirectoryName(unreal) == scope.Root,
            "un dossier par moteur sous UserDataRoot");
        Require(Directory.Exists(godot) && Directory.Exists(unreal), "UserDataDirectory crée le dossier");
        string legacy = scope.Sub("legacy"), target = scope.Sub("target");
        File.WriteAllText(Path.Combine(legacy, "vehicle-settings.json"), "{}");
        File.WriteAllText(Path.Combine(legacy, "weather-settings.json"), "{}");
        File.WriteAllText(Path.Combine(target, "weather-settings.json"), "{\"keep\":1}");
        Require(UserDataMigration.CopyMissing(legacy, target) == 1, "CopyMissing copie seulement l'absent");
        Require(File.ReadAllText(Path.Combine(target, "weather-settings.json")) == "{\"keep\":1}", "CopyMissing n'écrase jamais");
        Require(UserDataMigration.CopyMissing(Path.Combine(scope.Root, "absent"), target) == 0, "source absente → 0");
    }

    public static void Copiees()
    {
        using Scope scope = new();
        string godot = HostPaths.UserDataDirectory(HostEngine.Godot);
        string controls = Path.Combine(godot, "controls");
        Directory.CreateDirectory(controls);
        File.WriteAllText(Path.Combine(controls, "controls-profiles.json"), "{\"p\":1}");
        File.WriteAllText(Path.Combine(godot, "vehicle-settings.json"), "{}");
        string unreal = HostPaths.UserDataDirectory(HostEngine.Unreal);
        string copy = Path.Combine(unreal, "controls", "controls-profiles.json");
        Require(File.Exists(copy) && File.ReadAllText(copy) == "{\"p\":1}", "premier UserDataDirectory(Unreal) copie les profils");
        Require(UserDataMigration.SeedControls(HostEngine.Unreal) == 0, "second appel → 0");
        File.WriteAllText(copy, "{\"p\":2}");
        HostPaths.UserDataDirectory(HostEngine.Unreal);
        Require(File.ReadAllText(copy) == "{\"p\":2}", "fichier modifié côté Unreal non écrasé");
        Require(!File.Exists(Path.Combine(unreal, "vehicle-settings.json")), "aucun autre fichier copié");
    }

    public static void ContenuHorsMoteur()
    {
        using Scope scope = new();
        string client = GameHostScenarios.FindClientRoot();
        DirectoryHostContent content = new(client, scope.Sub("ud"));
        string[] vehicles = [.. HostSettings.Vehicles(content).Select(v => Path.GetFileName(Path.GetDirectoryName(v.ManifestPath)!))];
        Require(vehicles.Contains(ReferenceVehicle), "le contenu du dossier du client liste " + ReferenceVehicle);
        Require(HostSettings.Stages(content).Any(s => s.Id == ReferenceStage), "le contenu du dossier du client liste " + ReferenceStage);
        string[] onDisk = [.. Directory.GetDirectories(Path.Combine(client, "vehicles")).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)];
        Require(vehicles.Order(StringComparer.Ordinal).SequenceEqual(onDisk.Where(d => File.Exists(Path.Combine(client, "vehicles", d, "vehicle.json")))),
            "mêmes véhicules que le dossier");
    }

    /// <summary>Réseau simulé (plan 138, prompt 04) : <c>session.netLatencyMs</c> et <c>session.netLossPercent</c> vont du catalogue aux conditions de la composition ; à 0, aucun réseau.</summary>
    public static void ReseauSimule()
    {
        using Scope scope = new();
        OptionCatalog catalog = OptionCatalog.Open(scope.Content());
        HostLaunch launch = new(HostEngine.Godot, "");
        NetworkConditions Current()
        {
            HostOptions options = HostOptionsMapping.ToOptions(in launch, catalog.BuildRequest().ToStart());
            return NetworkConditions.FromOptions(options.NetLatencyMs, options.NetLossPercent);
        }
        Require(Current().IsNone, "à 0 et 0 : aucune condition réseau");
        Require(catalog.Set("session.netLatencyMs", OptionValue.Of(100)).Status == OptionSetStatus.Applied, "latence 100 ms appliquée");
        Require(catalog.Set("session.netLossPercent", OptionValue.Of(2)).Status == OptionSetStatus.Applied, "pertes 2 % appliquées");
        NetworkConditions conditions = Current();
        Require(!conditions.IsNone && conditions.LatencyMs == 100 && conditions.JitterMs == 20 && conditions.LossRate == .02 && conditions.StateRateHz == 60
            && conditions.Seed == NetworkConditions.Reference.Seed, $"conditions : {conditions}");
    }

    /// <summary>Multijoueur (plan 140, prompt 05) : visibilités par mode, clé tirée une fois et relue identique, champs de la requête.</summary>
    public static void Multijoueur()
    {
        using Scope scope = new();
        OptionCatalog catalog = OptionCatalog.Open(scope.Content());
        bool Visible(string id) => catalog.GetState(id).Visible;
        Require(catalog.GetState("session.multiplayer").Value.Choice == "aucun" && catalog.BuildRequest().Multiplayer == MultiplayerMode.None, "défaut : aucun");
        Require(!Visible("session.joinCode") && !Visible("session.hostPort") && !Visible("session.connectionCode") && !Visible("session.newHostKey"), "aucun : options réseau cachées");
        Require(Visible("session.netLatencyMs") && Visible("session.opponents") && Visible("session.raceLaps"), "aucun : options locales visibles");
        Require(catalog.GetState("session.hostPort").Value.Number == 47800, "port par défaut 47800");
        Require(catalog.GetState("session.aiLevel").Value.Number == 80 && !Visible("session.aiLevel"), "niveau des IA : défaut 80, caché sans adversaire");
        Require(catalog.Set("session.opponents", OptionValue.Of(2d)).Status == OptionSetStatus.Applied && Visible("session.aiLevel") && catalog.BuildRequest().AiLevel == 80, "niveau des IA : visible avec adversaires");
        catalog.Set("session.opponents", OptionValue.Of(0d));

        Require(catalog.Set("session.multiplayer", OptionValue.Of("heberger")).Status == OptionSetStatus.Applied, "héberger accepté");
        Require(Visible("session.hostPort") && Visible("session.connectionCode") && Visible("session.newHostKey") && !Visible("session.joinCode"), "héberger : options d'hôte");
        Require(!Visible("session.netLatencyMs") && !Visible("session.netLossPercent") && !Visible("session.aiPipeline") && !Visible("session.ghost"), "héberger : réseau simulé caché");
        Require(Visible("session.opponents") && Visible("session.raceLaps"), "héberger : adversaires et tours visibles");
        string? code = catalog.GetState("session.connectionCode").Value.Choice;
        byte[] key = new byte[16];
        Require(code is not null && ConnectionCode.TryParse(code, out _, out int port, key) && port == 47800, $"code de connexion {code}");
        SessionRequest hosting = catalog.BuildRequest();
        Require(hosting.Multiplayer == MultiplayerMode.Host && hosting.HostPort == 47800 && hosting.HostKey == ConnectionCode.EncodeKey(key), "requête d'hébergement");
        OptionCatalog reopened = OptionCatalog.Open(scope.Content());
        reopened.Set("session.multiplayer", OptionValue.Of("heberger"));
        Require(reopened.BuildRequest().HostKey == hosting.HostKey, "clé relue identique après rechargement");
        Require(catalog.Set("session.connectionCode", OptionValue.Of("x")).Status == OptionSetStatus.Rejected, "code de connexion en lecture seule");
        Require(catalog.Set("session.newHostKey", OptionValue.Of(true)).Status == OptionSetStatus.Applied
            && catalog.BuildRequest().HostKey != hosting.HostKey && reopened.BuildRequest().HostKey == catalog.BuildRequest().HostKey, "nouveau code tiré et enregistré");

        Require(catalog.Set("session.multiplayer", OptionValue.Of("rejoindre")).Status == OptionSetStatus.Applied, "rejoindre accepté");
        Require(Visible("session.joinCode") && !Visible("session.hostPort") && !Visible("session.opponents") && !Visible("session.raceLaps"), "rejoindre : visibilités");
        Require(catalog.Set("session.joinCode", OptionValue.Of(" 192.168.1.20:47800:AAAQEAYEAUDAOCAJBIFQYDIOB4 ")).Status == OptionSetStatus.Applied, "code saisi");
        SessionRequest join = catalog.BuildRequest();
        Require(join.Multiplayer == MultiplayerMode.Join && join.JoinCode == "192.168.1.20:47800:AAAQEAYEAUDAOCAJBIFQYDIOB4" && join.HostKey is null, "requête de jonction");
    }

    /// <summary>Livrée : choix du launcher (liste du manifeste, défaut, mémorisation par véhicule) jusqu'à la description de scène publiée.</summary>
    public static void Livree()
    {
        const string vehicle = "indycar_2026_road", other = "5_pato_o_ward_arrow";
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        Require(catalog.Set("session.vehicle", OptionValue.Of(vehicle)).Status == OptionSetStatus.Applied, "véhicule à livrées choisi");
        OptionState state = catalog.GetState("session.livery");
        Require(state.Visible && state.Choices.Count > 1 && state.Choices.Any(c => c.Id == other), $"livrées proposées : {state.Choices.Count}");
        string defaultId = state.Value.Choice!;
        Require(catalog.BuildRequest().LiveryId == defaultId, "sans choix, la requête porte la livrée par défaut");
        Require(catalog.Set("session.livery", OptionValue.Of("inconnue")).Status == OptionSetStatus.Rejected, "livrée inconnue refusée");
        Require(catalog.Set("session.livery", OptionValue.Of(other)).Status == OptionSetStatus.Applied && catalog.BuildRequest().LiveryId == other, "choix dans la requête");
        catalog.Flush();
        Require(OptionCatalog.Open(content).GetState("session.livery").Value.Choice == other, "choix mémorisé pour le véhicule");

        RacingGame.Frontend.Content.IContentStore store = content.AsContentStore();
        VehicleSceneInfo chosen = SessionInfoBuilder.VehicleScene(store, vehicle, other)!;
        VehicleLiveriesSceneInfo liveries = chosen.Liveries ?? throw new InvalidOperationException("description sans livrées");
        Require(liveries.Selected == other && liveries.Default == defaultId && liveries.Items.Count == state.Choices.Count
            && liveries.Items.All(i => i.Texture.StartsWith($"vehicles/{vehicle}/liveries/", StringComparison.Ordinal) && store.FileExists(i.Texture)),
            "description : livrée choisie, défaut, catalogue et textures présentes");
        Require(SessionInfoBuilder.VehicleScene(store, vehicle, "inconnue")!.Liveries!.Selected == defaultId
            && SessionInfoBuilder.VehicleScene(store, vehicle)!.Liveries!.Selected == defaultId, "livrée inconnue ou absente : défaut");
        Require(SessionInfoBuilder.VehicleScene(store, "mercedes_amg_gt3")!.Liveries is null, "véhicule sans livrées : aucune description");

        // Adversaires : une livrée du catalogue autre que celle du joueur quand c'est la même voiture, déterministe et variée.
        var (definition, _) = RacingGame.Frontend.Content.VehicleCatalog.ReadManifest(store, $"{RacingGame.Frontend.Content.VehicleCatalog.Root}/{vehicle}/vehicle.json");
        RacingGame.Physics.Configuration.VehicleLiveriesConfiguration manifest = definition.Visual.ResolveLiveries() ?? throw new InvalidOperationException("manifeste sans livrées");
        string[] grid = [.. Enumerable.Range(0, 5).Select(i => manifest.OpponentLivery(other, i))];
        Require(grid.All(id => id != other) && grid.Distinct().Count() == grid.Length && grid.All(id => manifest.Items.Any(i => i.Id == id)),
            $"adversaires : livrées distinctes de celle du joueur ({string.Join(", ", grid)})");
        Require(grid.SequenceEqual(Enumerable.Range(0, 5).Select(i => manifest.OpponentLivery(other, i))) && manifest.OpponentLivery(null, 0) == manifest.Items[0].Id
            && manifest.OpponentLivery(other, manifest.Items.Length - 1) == manifest.OpponentLivery(other, 0), "adversaires : attribution déterministe, bouclée sur le catalogue");
    }

    /// <summary>Livrée dans l'hôte : celle du joueur, une autre par adversaire, et celle enregistrée pour un rejeu (vide : par défaut).</summary>
    public static void LivreeHote()
    {
        const string vehicle = "indycar_2026_road", other = "5_pato_o_ward_arrow", defaultId = "10_alex_palou_dhl";
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        string path = Path.Combine(scope.Root, "livree.rgreplay");
        string path2 = Path.Combine(scope.Root, "sans-livree.rgreplay");
        using (GameHost host = GameHost.Create(new HostOptions
        {
            Content = content, VehicleId = vehicle, StageId = ReferenceStage, LiveryId = other, Opponents = [vehicle, vehicle, vehicle, ReferenceVehicle],
        }))
        {
            host.Compose();
            SessionInfo info = host.Info;
            Require(info.Vehicle.Visual.LiveryId == other && info.Vehicle.Scene?.Liveries?.Selected == other, "joueur : livrée choisie");
            string[] worn = [.. info.Opponents.Take(3).Select(o => o.Visual.LiveryId)];
            Require(worn.All(id => id.Length > 0 && id != other) && worn.Distinct().Count() == 3 && info.Opponents.Take(3).All(o => o.Scene?.Liveries?.Selected == o.Visual.LiveryId),
                $"adversaires de la même voiture : livrées distinctes de celle du joueur ({string.Join(", ", worn)})");
            Require(info.Opponents[3].Visual.LiveryId == "" && info.Opponents[3].Scene?.Liveries is null, "adversaire d'une voiture sans livrées : aucune livrée");
            RacingGame.Session.Replay.ReplayHeader header = new() { VehicleId = vehicle, StageId = ReferenceStage, PhysicsHz = 1000, LiveryId = other };
            RacingGame.Physics.Contracts.DriverInputs[] commands = [new(), new()];
            new RacingGame.Session.Replay.ReplayFile(header, host.Spawn, commands).Save(path);
            new RacingGame.Session.Replay.ReplayFile(header with { LiveryId = "" }, host.Spawn, commands).Save(path2);
        }

        // Rejeu : la livrée vient de l'en-tête, pas du launcher ; sans livrée enregistrée, celle par défaut.
        using (GameHost replay = GameHost.Create(new HostOptions { Content = content, VehicleId = ReferenceVehicle, StageId = ReferenceStage, LiveryId = defaultId, ReplayPath = path }))
        {
            replay.Compose();
            Require(replay.Info.Vehicle.Visual.LiveryId == other, $"rejeu : livrée de l'en-tête attendue ({replay.Info.Vehicle.Visual.LiveryId})");
        }
        using (GameHost replay = GameHost.Create(new HostOptions { Content = content, VehicleId = ReferenceVehicle, StageId = ReferenceStage, LiveryId = other, ReplayPath = path2 }))
        {
            replay.Compose();
            Require(replay.Info.Vehicle.Visual.LiveryId == defaultId, $"rejeu sans livrée enregistrée : livrée par défaut attendue ({replay.Info.Vehicle.Visual.LiveryId})");
        }
    }

    public static void Requete()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        SessionRequest request = new()
        {
            VehicleId = ReferenceVehicle, StageId = ReferenceStage, FuelLoadKg = 55.5f, DriverMassKg = 82f, RubberLevel = .5f, LiveryId = "livree_test",
            Opponents = ["mercedes_amg_gt3", "mercedes_amg_gt3"], Conditions = ReferenceConditions,
        };
        string path = Path.Combine(scope.Sub("req"), "session-request.json");
        request.Save(path);
        SessionRequest back = SessionRequest.Load(path);
        Require(back.VehicleId == request.VehicleId && back.StageId == request.StageId && back.FuelLoadKg == 55.5f && back.DriverMassKg == 82f
            && back.RubberLevel == .5f && back.LiveryId == "livree_test" && back.Opponents.SequenceEqual(request.Opponents) && back.Conditions == ReferenceConditions && back.Version == 1,
            "aller-retour JSON exact");
        // Défauts du catalogue : premier véhicule et première spéciale, carburant et masse du pilote du véhicule, gomme 0, conditions par défaut.
        SessionRequest defaults = SessionRequest.LoadLast(content);
        VehicleOption firstVehicle = HostSettings.Vehicles(content)[0];
        float defaultFuelKg = firstVehicle.FuelSimulated ? firstVehicle.DefaultFuelKg : float.NaN;
        Require(defaults.VehicleId == Path.GetFileName(Path.GetDirectoryName(firstVehicle.ManifestPath)) && defaults.StageId == HostSettings.Stages(content)[0].Id
            && (firstVehicle.FuelSimulated ? defaults.FuelLoadKg is { } fuel && MathF.Abs(fuel - defaultFuelKg) < 0.01f : defaults.FuelLoadKg is null)
            && defaults.DriverMassKg == firstVehicle.DefaultDriverKg
            && defaults.RubberLevel == 0f && defaults.Opponents.Count == 0 && defaults.Conditions == DefaultHostConditions,
            "LoadLast sans fichier = défauts du catalogue (premier véhicule et première spéciale, carburant et masse du véhicule)");
        HostOptions applied = request.ApplyTo(new HostOptions { Content = content, VehicleId = "x", StageId = "y" });
        Require(applied.VehicleId == ReferenceVehicle && applied.StageId == ReferenceStage && applied.FuelLoadKg == 55.5f && applied.DriverMassKg == 82f
            && applied.RubberLevel == .5f && applied.LiveryId == "livree_test" && request.ToStart().LiveryId == "livree_test" && applied.Conditions == ReferenceConditions && applied.Opponents.SequenceEqual(request.Opponents), "ApplyTo = valeurs de référence");
        string future = Path.Combine(scope.Sub("req"), "v2.json");
        string written = File.ReadAllText(path);
        string bumped = System.Text.RegularExpressions.Regex.Replace(written, @"""version""\s*:\s*1", "\"version\": 2", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Require(bumped != written, "le fichier de requête porte sa version");
        File.WriteAllText(future, bumped);
        bool refused = false;
        try { SessionRequest.Load(future); } catch (InvalidDataException) { refused = true; }
        Require(refused, "version 2 refusée (InvalidDataException)");
        Require(SessionRequest.TryFromCommandLine(["--session", "a b.json"], out string? cli) && cli == "a b.json", "--session <chemin>");
    }

    public static void Verrou()
    {
        using Scope scope = new();
        string godot = HostPaths.UserDataDirectory(HostEngine.Godot), unreal = HostPaths.UserDataDirectory(HostEngine.Unreal);
        using (UserDataLock? first = UserDataLock.TryAcquire(godot))
        {
            Require(first is not null, "TryAcquire prend le verrou libre");
            Require(UserDataLock.TryAcquire(godot) is null && UserDataLock.IsHeld(godot), "second TryAcquire null, IsHeld vrai");
            Require(!UserDataLock.IsHeld(unreal) && UserDataLock.IsAnyHeld(), "le dossier Unreal reste libre");
        }
        Require(!UserDataLock.IsHeld(godot) && !UserDataLock.IsAnyHeld(), "après Dispose : libre");
        HostOptions Own() => new()
        {
            Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), godot), VehicleId = ReferenceVehicle, StageId = ReferenceStage,
            OwnsUserData = true,
        };
        using GameHost host = GameHost.Create(Own());
        Require(UserDataLock.IsHeld(godot), "OwnsUserData : GameHost.Create prend le verrou");
        bool refused = false;
        try { GameHost.Create(Own()).Dispose(); } catch (InvalidOperationException) { refused = true; }
        Require(refused, "second GameHost.Create sur le même dossier refusé");
    }

    public static void LectureSeule()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        string dir = content.UserDataDirectory;
        using HostUserData data = HostUserData.Open(content, 0);
        using UserDataLock? other = UserDataLock.TryAcquire(dir);
        data.Update(1d);
        Require(data.IsReadOnly && data.Options.IsReadOnly, "verrou tenu par un tiers : lecture seule");
        string before = Snapshot(dir);
        Require(data.Options.Set("weather.seed", OptionValue.Of(42)).Status == OptionSetStatus.ReadOnly, "Set → ReadOnly");
        Require(Snapshot(dir) == before, "rien n'est écrit");
        other?.Dispose();
        data.Update(1d);
        data.Reload();
        Require(!data.IsReadOnly, "verrou rendu : écriture à nouveau possible");
    }

    public static void LancementMoteur()
    {
        EngineLaunchSettings s = new(HostEngine.Godot, "C:/Mon Dossier/godot.exe", "--path {content} -- --session {session}", "C:/Mon Dossier/client");
        (string file, string args) = EngineLaunch.Build(s, "C:/Mes Données/session-request.json");
        Require(file == s.ExecutablePath && args == "--path \"C:/Mon Dossier/client\" -- --session \"C:/Mes Données/session-request.json\"",
            "substitution de {session} et {content} avec espaces : " + args);
        Require(EngineLaunch.Build(s with { Arguments = "-session={session}" }, "C:/a b/r.json").Arguments == "-session=\"C:/a b/r.json\"", "-session={session}");
        bool refused = false;
        try { EngineLaunch.Build(s, "C:/a\"b/r.json"); } catch (ArgumentException) { refused = true; }
        Require(refused, "guillemet interne refusé");
        string? root = EngineLaunch.FindRepositoryRoot(Path.Combine(GameHostScenarios.FindClientRoot(), "vehicles"));
        Require(root is not null && File.Exists(Path.Combine(root, "RacingGame.sln")), "racine trouvée depuis un sous-dossier");
    }

    /// <summary>Éditeur Unreal (variable prioritaire, plus haute version, 5.4 ignorée) et arguments <c>-session</c>, <c>-link</c>.</summary>
    public static void MoteurUnreal()
    {
        using Scope scope = new();
        string Engine(string root, string version)
        {
            string exe = Path.Combine(scope.Sub(Path.Combine(root, "UE_" + version, "Engine", "Binaries", "Win64")), "UnrealEditor.exe");
            File.WriteAllText(exe, "");
            return exe;
        }
        string old = Engine("epic-old", "5.4"), full = Path.Combine(scope.Root, "epic-old");
        string six = Engine("epic", "5.6"), eight = Engine("epic", "5.8");
        Engine("epic", "5.4");
        string epic = Path.Combine(scope.Root, "epic"), other = Path.Combine(scope.Root, "epic-vide");
        Directory.CreateDirectory(other);
        string? Find(string? variable, params string[] roots) => EngineLaunch.FindUnrealEditor(variable, roots);
        Require(Find(null, epic) == eight, "plus haute version (5.8 avant 5.6 et 5.4)");
        Require(Find(Path.Combine(epic, "UE_5.6"), epic) == six, "RACINGGAME_UNREAL prioritaire sur la plus haute version");
        Require(Find(Path.Combine(scope.Root, "absent"), epic) == eight, "variable sans éditeur : retour à la recherche");
        Require(Find(null, full) is null, "5.4 ignorée (5.5 au moins)");
        Require(Find(null, other) is null && Find(null) is null, "aucun moteur : null");
        Require(Find(null, other, epic) == eight, "racines parcourues dans l'ordre");
        Require(old.Length > 0, "arborescence 5.4 écrite");
        EngineLaunchSettings s = new(HostEngine.Unreal, "UnrealEditor.exe", "-game -session={session} -link={link}", "C:/Mon Dossier/client");
        (_, string args) = EngineLaunch.Build(s, "C:/Mes Données/session-request.json", "RacingGame.Link.1.1");
        Require(args == "-game -session=\"C:/Mes Données/session-request.json\" -link=\"RacingGame.Link.1.1\"", "-session et -link entre guillemets : " + args);
    }

    /// <summary>Réglages du launcher, communs à tous les worktrees : un autre dépôt ou un chemin disparu reprend les défauts du dépôt courant.</summary>
    public static void ReglagesLauncher()
    {
        using Scope scope = new();
        string Repository(string name)
        {
            string root = scope.Sub(name);
            File.WriteAllText(Path.Combine(root, "RacingGame.sln"), "");
            scope.Sub(Path.Combine(name, "content"));
            File.WriteAllText(Path.Combine(root, "client.uproject"), "");
            return root;
        }
        EngineLaunchSettings In(string root, string editor, string options = "") => new(HostEngine.Unreal, editor,
            "\"" + Path.Combine(root, "client.uproject") + "\" -game -session={session}" + options, Path.Combine(root, "content"));
        string current = Repository("courant"), other = Repository("autre");
        string editor = Path.Combine(scope.Root, "editeur.exe"), found = Path.Combine(scope.Root, "trouve.exe");
        File.WriteAllText(editor, "");
        File.WriteAllText(found, "");
        EngineLaunchSettings defaults = In(current, found), expected = defaults with { ExecutablePath = editor };
        EngineLaunchSettings Reconcile(EngineLaunchSettings stored) => EngineLaunch.Reconcile(stored, defaults, current);
        Require(Reconcile(In(other, editor)) == expected, "autre dépôt : défauts du dépôt courant, exécutable gardé");
        Require(Reconcile(In(Path.Combine(current, "ancien"), editor)) == expected, "chemins disparus : défauts");
        Require(Reconcile(In(current, editor) with { ContentDirectory = Path.Combine(current, "src", "absent") }) == expected, "contenu disparu : défauts");
        EngineLaunchSettings custom = In(current, editor, " -windowed");
        Require(Reconcile(custom) == custom, "réglages du dépôt courant : inchangés");
        EngineLaunchSettings outside = custom with { ContentDirectory = scope.Sub("contenu-externe") };
        Require(Reconcile(outside) == outside, "contenu hors de tout dépôt : gardé");
        Require(Reconcile(custom with { ExecutablePath = Path.Combine(scope.Root, "parti.exe") }).ExecutablePath == found, "exécutable disparu : celui des défauts");
        Require(EngineLaunch.Reconcile(In(other, editor), defaults, null) == In(other, editor), "hors dépôt (jeu livré) : inchangé");
    }

    public static void PartieLancee()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        using HostUserData data = HostUserData.Open(content, 0);
        string exe = Path.Combine(scope.Sub("bin"), "moteur.exe");
        File.WriteAllText(exe, "");
        FakeProcess? process = null;
        string? startedArgs = null;
        using EngineSession session = new(data, new EngineLaunchSettings(HostEngine.Godot, exe, "--session {session}", scope.Root),
            (file, args) => { startedArgs = args; return process = new FakeProcess(); });
        Require(session.State == EngineSessionState.Ready && session.CanLaunch, "Ready et lançable");
        Require(session.Launch() && startedArgs is not null, "Launch démarre le processus");
        Require(File.Exists(Path.Combine(content.UserDataDirectory, "session-request.json")), "Launch écrit session-request.json avant de démarrer");
        session.Update();
        Require(session.State == EngineSessionState.Running, "Running tant que le processus vit");
        process!.HasExited = true;
        session.Update();
        Require(session.State == EngineSessionState.Ready, "sortie du processus → Ready (et Reload)");
        File.Delete(exe);
        Require(!session.CanLaunch, "exécutable absent → CanLaunch faux");
    }
}
