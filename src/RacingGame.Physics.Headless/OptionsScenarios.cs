using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Scénarios « options : ». Dossiers sous <see cref="Path.GetTempPath"/>, jamais %APPDATA%.
/// </summary>
internal static class OptionsScenarios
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
    private static readonly string[] Groups = ["session", "weather", "time", "car", "controls", "ffb", "view", "render", "render-image", "render-light", "render-world", "render-mirrors", "simulation", "wildlife"];

    private static readonly string[] ExpectedIds =
    [
        "session.vehicle", "session.stage", "session.compound", "session.livery", "session.fuel", "session.driverMass", "session.rubber",
        "session.opponents", "session.opponentVehicle", "session.tireBlankets",
        "weather.preset", "weather.intensity", "weather.seed", "weather.scale", "weather.water", "weather.wind", "weather.winddirection", "weather.windcar",
        "weather.temperature", "weather.climate", "weather.propose",
        "time.mode", "time.date", "time.local", "time.rate", "time.season",
        "wildlife.birds", "car.abs", "car.tc", "car.brakeBias", "car.throttle", "car.engineMap", "car.damage", "car.headlights",
        "controls.transmission", "controls.clutch", "controls.wheelRange", "controls.inputHud", "controls.suspensionHub",
        "ffb.mode", "ffb.gain", "ffb.processor", "ffb.outputLimit", "ffb.lowForceTest", "ffb.sign", "ffb.referenceTorque",
        "ffb.nominalGain", "ffb.lateral", "ffb.vertical", "ffb.longitudinal", "ffb.steeringSystem", "ffb.detail", "ffb.filter",
        "ffb.detailCutoff", "ffb.maxSampleAge", "ffb.gainRamp", "ffb.rate",
        "view.fov", "view.hoodFov", "view.motion",
        "view.mirror.left.yaw", "view.mirror.left.pitch", "view.mirror.right.yaw", "view.mirror.right.pitch",
        "view.mirror.center.yaw", "view.mirror.center.pitch", "view.mirror.left.custom", "view.mirror.right.custom",
        "view.resetFov", "view.resetSeat", "view.resetMirrors",
        "render.quality", "render.display",
        .. Enum.GetValues<HostRenderEffect>().Select(e => "render.fx." + e.ToString().ToLowerInvariant()),
        .. Enum.GetValues<HostRenderSetting>().Select(RenderSettingTable.OptionId),
        "simulation.rate", "simulation.tracksidePhysics", "simulation.tireBarriers",
    ];

    // Bornes de ForceFeedbackSettings.Validate attendues pour les options `ffb.*` numériques.
    private static readonly (string Id, double Max)[] FfbMaxima =
    [
        ("ffb.gain", 100), ("ffb.outputLimit", 100), ("ffb.referenceTorque", 10_000), ("ffb.nominalGain", 1), ("ffb.lateral", 2),
        ("ffb.vertical", 3), ("ffb.longitudinal", 3), ("ffb.steeringSystem", 2), ("ffb.detail", 3), ("ffb.filter", 100),
        ("ffb.detailCutoff", 500), ("ffb.maxSampleAge", 100), ("ffb.gainRamp", 5_000),
    ];

    public static void Verify()
    {
        Dossier(); Copiees(); ContenuHorsMoteur(); Catalogue(); Ecriture(); EcritureProfil(); Equivalence(); EnPartie();
        Requete(); Verrou(); LectureSeule(); LancementMoteur(); MoteurUnreal(); PartieLancee(); ReglageVolant(); ReglagesGraphiques();
    }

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

    // ---- catalogue d'options ----

    public static void Catalogue()
    {
        using Scope scope = new();
        OptionCatalog catalog = OptionCatalog.Open(scope.Content());
        Require(catalog.Groups.SequenceEqual(Groups), "groupes dans l'ordre attendu");
        string[] ids = [.. catalog.Descriptors.Select(d => d.Id)];
        Require(ids.Distinct().Count() == ids.Length, "identifiants uniques");
        Require(ids.SequenceEqual(ExpectedIds), "identifiants dans l'ordre attendu : " + string.Join(", ", ExpectedIds.Except(ids).Concat(ids.Except(ExpectedIds))));
        Require(catalog.GetState("weather.wind").Value.Choice == "FromWeather" && catalog.GetState("weather.winddirection").Value.Number == 45
            && catalog.GetState("weather.windcar").Value.AsBool, "défauts du vent : d'après la météo, 45°, sur la voiture");
        foreach (OptionDescriptor d in catalog.Descriptors)
        {
            Require(Groups.Contains(d.Group) && d.Id.StartsWith(d.Group.Split('-')[0] + ".", StringComparison.Ordinal) && d.Label.Length > 0, d.Id + " : groupe et libellé");
            OptionState state = catalog.GetState(d.Id);
            if (d.Kind is OptionKind.Integer or OptionKind.Real)
                Require(d.Min <= d.Max && d.Step > 0 && state.Value.Number >= d.Min && state.Value.Number <= d.Max || !state.Visible, d.Id + " : bornes et défaut");
            if (d.Kind == OptionKind.Choice && state.Visible)
                Require(state.Choices.Count > 0 && state.Choices.Any(c => c.Id == state.Value.Choice), d.Id + " : défaut parmi les choix");
            if (d.Kind != OptionKind.Choice) Require(state.Choices.Count == 0, d.Id + " : Choices vide hors Choice");
        }
        Require(catalog.GetState("simulation.rate").Value.Choice == HostSettings.DefaultSimulation.FrequencyHz.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "défaut simulation.rate = 1000 Hz");
        Require(catalog.GetState("ffb.rate").Value.Choice == "360", "défaut ffb.rate = 360 Hz");
        foreach ((string id, double max) in FfbMaxima)
        {
            OptionDescriptor d = catalog.Descriptors.Single(x => x.Id == id);
            Require(d.Max <= max, $"{id} : borne haute {d.Max} contenue dans ForceFeedbackSettings.Validate ({max})");
        }
    }

    public static void Ecriture()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        Require(catalog.Set("weather.preset", OptionValue.Of(nameof(HostWeatherPreset.Constant))).Status == OptionSetStatus.Applied, "weather.preset Applied");
        Require(catalog.GetState("weather.intensity").Visible && !catalog.GetState("weather.seed").Visible, "intensité visible si Constant, graine cachée");
        Require(catalog.Set("weather.intensity", OptionValue.Of(70)).Status == OptionSetStatus.Applied, "weather.intensity Applied");
        Require(catalog.Set("weather.intensity", OptionValue.Of(500)) is { Status: OptionSetStatus.Clamped, Value.Number: 100 }, "hors bornes → Clamped à 100");
        Require(catalog.Set("weather.intensity", OptionValue.Of(70)).Status == OptionSetStatus.Applied, "retour à 70");
        Require(catalog.Set("weather.seed", OptionValue.Of(5)).Status == OptionSetStatus.Rejected, "option cachée → Rejected");
        Require(catalog.Set("weather.scale", OptionValue.Of("inconnu")).Status == OptionSetStatus.Rejected, "choix inconnu → Rejected");
        Require(catalog.Set("n'existe.pas", OptionValue.Of(1)).Status == OptionSetStatus.Rejected, "id inconnu → Rejected");
        catalog.Set("weather.preset", OptionValue.Of(nameof(HostWeatherPreset.Random)));
        Require(catalog.GetState("weather.seed").Visible && !catalog.GetState("weather.intensity").Visible, "graine visible si Random");
        catalog.Set("weather.seed", OptionValue.Of(1234));
        catalog.Set("session.stage", OptionValue.Of(ReferenceStage));
        catalog.Set("render.quality", OptionValue.Of(nameof(HostRenderQuality.Ultra)));
        catalog.Set("render.display", OptionValue.Of(nameof(HostDisplayMode.Windowed)));
        catalog.Set("simulation.rate", OptionValue.Of("2000"));
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(reopened.GetState("weather.seed").Value.Number == 1234
            && reopened.GetState("render.quality").Value.Choice == nameof(HostRenderQuality.Ultra)
            && reopened.GetState("render.display").Value.Choice == nameof(HostDisplayMode.Windowed)
            && reopened.GetState("simulation.rate").Value.Choice == "2000", "réouverture = même valeur (session, weather, render, simulation)");
        Require(reopened.Revision >= 0 && catalog.Revision > 0, "Revision incrémentée par les Set acceptés");
        EffetsRendu();
    }

    /// <summary>Interrupteurs d'effets : défauts actifs, coupure d'un bit relue, bit inconnu conservé.</summary>
    private static void EffetsRendu()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        const int All = (1 << 23) - 1;
        Require(Enum.GetValues<HostRenderEffect>().Length == 23, "23 effets");
        foreach (HostRenderEffect e in Enum.GetValues<HostRenderEffect>())
        {
            string id = "render.fx." + e.ToString().ToLowerInvariant();
            OptionDescriptor d = catalog.Descriptors.Single(x => x.Id == id);
            bool expected = e != HostRenderEffect.MotionBlur;
            Require(d.Kind == OptionKind.Toggle && d.Group == "render" && d.Apply == OptionApply.NextStart
                && catalog.GetState(id).Value.AsBool == expected, $"{id} : Toggle render NextStart, actif par défaut sauf flou de mouvement");
        }
        Require(HostSettings.Open(content.UserDataDirectory).RenderEffects == (All & ~(1 << (int)HostRenderEffect.MotionBlur)), "RenderEffects : tous actifs par défaut sauf flou de mouvement");
        Require(catalog.Set("render.fx.ssr", OptionValue.Of(false)).Status != OptionSetStatus.Rejected, "render.fx.ssr coupé");
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(!reopened.GetState("render.fx.ssr").Value.AsBool && reopened.GetState("render.fx.ssao").Value.AsBool, "coupure d'un bit relue, les autres intacts");
        string dir = scope.Sub("unknown");
        Require((RenderSettingsFile.Load(dir) with { DisabledEffects = (1 << 30) | (1 << (int)HostRenderEffect.Ssao) }).Save(dir), "écriture du masque");
        HostSettings settings = HostSettings.Open(dir);
        Require(settings.SetRenderEffect(HostRenderEffect.Ssr, false) && settings.SetRenderEffect(HostRenderEffect.Ssao, true), "SetRenderEffect");
        int disabled = RenderSettingsFile.Load(dir).DisabledEffects;
        Require(disabled == ((1 << 30) | (1 << (int)HostRenderEffect.Ssr)), $"bit inconnu conservé, bit ssao rétabli : {disabled:X}");
        Require(settings.RenderEffects == (All & ~(1 << (int)HostRenderEffect.Ssr)), "RenderEffects exclut les bits inconnus");
    }

    public static void ReglagesGraphiques()
    {
        using Scope scope = new();
        string dir = scope.Sub("fins");
        HostSettings settings = HostSettings.Open(dir);
        const HostRenderSetting Scale = HostRenderSetting.ResolutionScale;
        string FileText() => File.ReadAllText(Path.Combine(dir, RenderSettingsFile.FileName));
        Require(settings.RenderSetting(Scale) == HostRenderSettingValues.Auto, "sans fichier : Auto");
        Require(settings.SetRenderSetting(Scale, 85) && HostSettings.Open(dir).RenderSetting(Scale) == 85, "85 écrit puis relu");
        Require(settings.SetRenderSetting(Scale, HostRenderSettingValues.Auto) && !FileText().Contains(nameof(HostRenderSetting.ResolutionScale), StringComparison.Ordinal),
            "Auto retire la clé du JSON");
        File.WriteAllText(Path.Combine(dir, RenderSettingsFile.FileName), """{"version":1,"settings":{"ResolutionScale":33,"Inconnu":5,"SprayRange":40}}""");
        Require(settings.RenderSetting(Scale) == HostRenderSettingValues.Auto, "valeur périmée 33 relue Auto");
        Require(settings.RenderSetting(HostRenderSetting.SprayRange) == 40, "nom inconnu ignoré, les autres relus");
        Require(!settings.SetRenderSetting(Scale, 33), "valeur hors choix refusée");
        Require(RenderSettingTable.Effective(HostRenderSetting.ParticleDensity, HostRenderQuality.Low, HostRenderSettingValues.Auto) == 25, "densité Bas");
        Require(RenderSettingTable.Effective(HostRenderSetting.EmitterCapacity, HostRenderQuality.Ultra, HostRenderSettingValues.Auto) == 200, "capacité Ultra");
        Require(RenderSettingTable.Effective(HostRenderSetting.SprayRange, HostRenderQuality.High, 40) == 40, "le choix prime sur le préréglage");
        Require(RenderSettingTable.OptionId(HostRenderSetting.GodotUpscaler) == "render.set.godot_upscaler", "identifiant d'option");
        Require(Enum.GetValues<HostRenderSetting>().All(s => RenderSettingTable.OptionId(s) == "render.set." + NativeHeaderWriter.Snake(s.ToString())
            && RenderSettingTable.Choices(s).Count > 1), "chaque réglage : identifiant d'après son nom et des choix");
    }

    public static void EcritureProfil()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        Require(!catalog.GetState("ffb.lateral").Visible || catalog.GetState("ffb.processor").Visible, "ffb.lateral caché sans UsesMixSettings");
        Require(catalog.Set("ffb.gain", OptionValue.Of(40)).Status == OptionSetStatus.Applied, "ffb.gain Applied");
        Require(catalog.Set("ffb.gain", OptionValue.Of(400)) is { Status: OptionSetStatus.Clamped, Value.Number: 100 }, "ffb.gain hors bornes → Clamped");
        catalog.Set("ffb.gain", OptionValue.Of(40));
        catalog.Set("controls.wheelRange", OptionValue.Of(540));
        catalog.Set("controls.transmission", OptionValue.Of(nameof(RacingGame.Controls.TransmissionMode.Sequential)));
        catalog.Set("view.fov", OptionValue.Of(70));
        catalog.Set("view.motion", OptionValue.Of(35));
        catalog.Set("car.damage", OptionValue.Of(nameof(HostDamageMode.VisualOnly)));
        catalog.Set("view.fov", OptionValue.Of(95));
        Require(catalog.Set("view.resetFov", OptionValue.Of(true)).Status == OptionSetStatus.Applied, "Command exécutée");
        Require(catalog.GetState("view.fov").Value.Number != 95, "view.resetFov ramène le FOV au défaut");
        catalog.Flush();
        OptionCatalog reopened = OptionCatalog.Open(content);
        Require(reopened.GetState("ffb.gain").Value.Number == 40 && reopened.GetState("controls.wheelRange").Value.Number == 540
            && reopened.GetState("controls.transmission").Value.Choice == nameof(RacingGame.Controls.TransmissionMode.Sequential)
            && reopened.GetState("view.motion").Value.Number == 35
            && reopened.GetState("car.damage").Value.Choice == nameof(HostDamageMode.VisualOnly), "réouverture = même valeur (car, view, controls, ffb)");
    }

    public static void PoidsDirectionParVoiture()
    {
        const string indy = "indycar_2026_road";
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        float profileGain = catalog.Controls.ActiveProfile.Ffb.Settings.NominalGain;
        float Fed() => catalog.Controls.Feedback.Settings.Settings.NominalGain;
        static bool Near(double a, double b) => Math.Abs(a - b) < 1e-4;

        catalog.Set("session.vehicle", OptionValue.Of(indy));
        Require(Near(catalog.GetState("ffb.nominalGain").Value.Number, 0.46) && Near(Fed(), 0.46), "poids de la direction : IndyCar sans valeur stockée = 0,46 du manifeste, reçu par le processeur");
        catalog.Set("session.vehicle", OptionValue.Of(ReferenceVehicle));
        Require(Near(catalog.GetState("ffb.nominalGain").Value.Number, profileGain) && Near(Fed(), profileGain), "poids de la direction : Porsche sans défaut = NominalGain du profil");

        catalog.Set("session.vehicle", OptionValue.Of(indy));
        Require(catalog.Set("ffb.nominalGain", OptionValue.Of(0.3)).Status == OptionSetStatus.Applied && Near(Fed(), 0.3), "poids de la direction : écriture IndyCar appliquée au processeur");
        catalog.Set("session.vehicle", OptionValue.Of(ReferenceVehicle));
        Require(Near(catalog.GetState("ffb.nominalGain").Value.Number, profileGain) && Near(Fed(), profileGain)
            && Near(catalog.Controls.ActiveProfile.Ffb.Settings.NominalGain, profileGain), "poids de la direction : la Porsche garde la valeur du profil, le profil n'est pas modifié");
        catalog.Set("session.vehicle", OptionValue.Of(indy));
        Require(Near(Fed(), 0.3), "poids de la direction : retour sur l'IndyCar, valeur stockée relue");

        catalog.Flush();
        catalog.Controls.Cockpit.Flush();
        RacingGame.Controls.VehicleSettingsLibrary library = new RacingGame.Controls.VehicleSettingsStore(content.UserDataDirectory).Load().Library ?? throw new InvalidOperationException("réglages absents");
        Require(library.Get(indy).SteeringWeight == 0.3f && library.Get(ReferenceVehicle).SteeringWeight is null, "poids de la direction : aller-retour JSON de vehicle-settings.json");
        Require(Near(OptionCatalog.Open(content).Controls.ActiveProfile.Ffb.Settings.NominalGain, profileGain), "poids de la direction : profil enregistré inchangé");
    }

    public static void Equivalence()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        OptionCatalog catalog = OptionCatalog.Open(content);
        catalog.Set("weather.preset", OptionValue.Of(nameof(HostWeatherPreset.Constant)));
        catalog.Set("weather.intensity", OptionValue.Of(66));
        catalog.Set("session.stage", OptionValue.Of(ReferenceStage));
        catalog.Set("session.rubber", OptionValue.Of("practice"));
        catalog.Set("view.motion", OptionValue.Of(35));
        catalog.Flush();
        HostSettings settings = HostSettings.Open(content.UserDataDirectory);
        Require(settings.Weather.Intensity == 66, "weather.intensity relue par HostSettings.Weather");
        Require(settings.RubberLevel(ReferenceStage) == .5f, "session.rubber relue par HostSettings.RubberLevel");
    }

    public static void EnPartie()
    {
        using Scope scope = new();
        HostOptions options = new()
        {
            Content = scope.Content(), VehicleId = ReferenceVehicle, StageId = ReferenceStage,
            Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
        };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        int level = host.Settings.Vehicle.AbsLevel ?? 0;
        int target = level == 0 ? 1 : 0;
        Require(host.Options.Set("car.abs", OptionValue.Of(target)).Status == OptionSetStatus.Applied, "car.abs Applied en partie");
        Require(host.Settings.Vehicle.AbsLevel == target, "car.abs change la sélection du solveur comme AbsIncrease");
        Require(host.Options.Set("ffb.gain", OptionValue.Of(40)).Status == OptionSetStatus.Applied && host.Options.GetState("ffb.gain").Value.Number == 40,
            "ffb.gain : gain du profil actif 40");
        Require(!host.Options.IsReadOnly, "le catalogue de la partie n'est jamais en lecture seule");
    }

    public static void ReglageVolant()
    {
        using Scope scope = new();
        HostOptions options = new() { Content = scope.Content(), VehicleId = ReferenceVehicle, StageId = ReferenceStage };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        string? lastNotice = null;
        void Drain()
        {
            while (host.Events.TryDequeueEvent(out HostEvent e))
                if (e.Kind == (int)HostEventKind.Notice) lastNotice = e.Text.Text();
        }
        double before = host.Options.GetState("ffb.nominalGain").Value.Number;
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTuneNext);
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTuneIncrease);
        Drain();
        double after = host.Options.GetState("ffb.nominalGain").Value.Number;
        Require(Math.Abs(after - (before + 0.01)) < 1e-6, $"ffb.nominalGain {before} + 0,01 (obtenu {after})");
        Require(lastNotice == "FFB · Poids de la direction (cette voiture) : 0,20", $"notice « {lastNotice} »");
        // Borne tenue : 150 pas vers le haut restent à 1.
        for (int i = 0; i < 150; i++) host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTuneIncrease);
        Require(host.Options.GetState("ffb.nominalGain").Value.Number == 1, "borne haute tenue");
        // Option cachée sautée : sans mixage, ffb.nominalGain, lateral, vertical, longitudinal, steeringSystem, detail, filter sont cachés.
        // Next boucle jusqu'à la première option visible.
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbTunePrevious);
        Drain();
        Require(lastNotice is not null && lastNotice.StartsWith("FFB · ", StringComparison.Ordinal), "notice du réglage précédent");
        host.OnSideAction(RacingGame.Controls.ControlActionKind.FfbSettings);
        Drain();
        Require(lastNotice is not null && lastNotice.StartsWith("FFB · ", StringComparison.Ordinal), "FfbSettings annonce le réglage sélectionné");
    }

    // ---- outils ----

    private static string Snapshot(string dir) => string.Join("|", Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
        .Where(f => !f.EndsWith(".lock", StringComparison.Ordinal)).Order(StringComparer.Ordinal).Select(f => f + ":" + new FileInfo(f).Length));

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FakeProcess : IEngineProcess
    {
        public bool HasExited { get; set; }
        public void Dispose() { }
    }

    /// <summary>Dossier temporaire ; RACINGGAME_USERDATA y pointe jusqu'à la fin du scénario.</summary>
    // ---- oiseaux (plan 64) ----

    public static void Oiseaux()
    {
        using Scope scope = new();
        DirectoryHostContent content = scope.Content();
        string file = Path.Combine(content.UserDataDirectory, HostSettings.WildlifeFileName);
        OptionCatalog catalog = OptionCatalog.Open(content);
        OptionState defaults = catalog.GetState("wildlife.birds");
        Require(defaults.Visible && defaults.Enabled && defaults.Value.Choice == "Normal", "défaut : Normal");
        Require(defaults.Choices.Select(c => c.Id).SequenceEqual(new[] { "None", "Few", "Normal" }), "trois choix : None, Few, Normal");
        Require(!File.Exists(file) && catalog.BuildRequest().Birds == HostBirdDensity.Normal, "sans fichier : Normal, requête Normal");
        Require(catalog.Set("wildlife.birds", OptionValue.Of("Bogus")).Status == OptionSetStatus.Rejected, "choix inconnu refusé");
        Require(catalog.Set("wildlife.birds", OptionValue.Of("None")).Status == OptionSetStatus.Applied, "None appliqué");
        Require(File.Exists(file), "écriture de wildlife-settings.json");
        Require(OptionCatalog.Open(content).GetState("wildlife.birds").Value.Choice == "None", "persisté : relu par un nouveau catalogue");
        Require(OptionCatalog.Open(content).BuildRequest().Birds == HostBirdDensity.None, "requête : None");
        Require(SessionRequest.LoadLast(content).Birds == HostBirdDensity.None, "session-request.json écrit au changement");
        Require(catalog.Set("wildlife.birds", OptionValue.Of("Few")).Status == OptionSetStatus.Applied, "Few appliqué");
        Require(OptionCatalog.Open(content).BuildRequest().Birds == HostBirdDensity.Few, "Few relu et requête");
        File.WriteAllText(file, "{ pas du json");
        Require(OptionCatalog.Open(content).GetState("wildlife.birds").Value.Choice == "Normal", "fichier illisible : Normal");
    }

    private sealed class Scope : IDisposable
    {
        private readonly string? _previous = Environment.GetEnvironmentVariable(HostPaths.UserDataVariable);

        public Scope()
        {
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-options-"));
            Directory.CreateDirectory(Root);
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, Root);
        }

        public string Root { get; }

        public string Sub(string name) => Directory.CreateDirectory(Path.Combine(Root, name)).FullName;

        public DirectoryHostContent Content() => new(GameHostScenarios.FindClientRoot(), Sub("godot"));

        public void Dispose()
        {
            Environment.SetEnvironmentVariable(HostPaths.UserDataVariable, _previous);
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
