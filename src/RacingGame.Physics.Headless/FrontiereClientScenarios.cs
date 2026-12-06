using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Client factice et champs consommés. Une session de 10 s pilotée par un script (pluie progressive, essuie-glaces,
/// sortie de piste contre un obstacle, reset) est jouée par <see cref="ProbeClient"/>, qui ne connaît que <c>RacingGame.Host</c> ; chaque image
/// est conservée pour que « champs consommés » établisse quels champs de <see cref="FrameView"/> l'hôte écrit.
/// </summary>
internal static class FrontiereClientScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "imola_2024";
    private const double Frame = 1d / 60d;
    private const int Frames = 600, ResetFrame = 480;

    private sealed record Played(ProbeClient Client, List<FrameView> Views, long TickAllocation, long ReadAllocation, float Settings);

    private static Played? _played;

    private static string ProbeSource => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SourcePath()))!, "..", "clients", "RacingGame.Client.Probe", "ProbeClient.cs");

    private static string SourcePath([CallerFilePath] string source = "") => source;

    public static void VerifyDummy()
    {
        Played played = Play();
        ProbeClient client = played.Client;
        Require(client.Frames == Frames, $"images appliquées : {client.Frames} sur {Frames}");
        Require(client.Resets >= 1, $"le reset doit changer l'essai vu par le client : {client.Resets}");
        Require(client.MaxSpeedMps > 10f, $"vitesse maximale lue {client.MaxSpeedMps:F1} m/s (attendu > 10)");
        Require(client.MaxRain01 > 0f, "la pluie progressive doit être lue dans Weather.Rain01");
        Require(client.MaxCrush > 0f && client.MaxWeight > 0f, $"la collision doit écraser une zone : {client.MaxCrush}, poids {client.MaxWeight}");
        Require(client.LastTick > 0 && !double.IsNaN(client.Checksum), "le client doit lire des images valides");
        Require(played.TickAllocation == 0, $"Tick : {played.TickAllocation} octets alloués sur 570 images (attendu 0)");
        Require(played.ReadAllocation == 0, $"lecture : {played.ReadAllocation} octets alloués par ProbeClient.Apply sur 570 images (attendu 0)");
        Require(played.Settings >= 0f, "HostSettings lisible");

        // Aucun jeton interdit dans la source du client factice : uniquement RacingGame.Host.
        string source = File.ReadAllText(ProbeSource);
        MatchCollection tokens = Regex.Matches(source, @"RacingGame\.(Physics|Session|Frontend|Controls|ForceFeedback|Audio)\b");
        Require(tokens.Count == 0, $"ProbeClient.cs contient un jeton interdit : {string.Join(", ", tokens.Select(t => t.Value).Distinct())}");
        foreach (string line in source.Split('\n').Where(l => l.StartsWith("using ", StringComparison.Ordinal)))
            Require(line.Trim() is "using System.Numerics;" or "using RacingGame.Host;", $"ProbeClient.cs : using hors RacingGame.Host : {line.Trim()}");
        Console.WriteLine($"    client factice : {client.Frames} images, {client.Resets} reset, vitesse max {client.MaxSpeedMps * 3.6f:F0} km/h, pluie {client.MaxRain01:F2}, écrasement {client.MaxCrush:F2}, 0 octet par Tick et par lecture");
    }

    /// <summary>Hôte avec 2 adversaires sans fabrique explicite : l'hôte câble l'<c>AiDriver</c> (capacité fournie par <c>OpponentCapability</c>) ; plus de 30 m depuis la grille en 5 s, 0 octet par <c>Tick</c>.</summary>
    public static void VerifyAiOpponents()
    {
        const int frames = 300, firstFrame = 10;
        const float minimumTravelMeters = 30f;
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-opponents-ai-"));
        Directory.CreateDirectory(userData);
        try
        {
            SteppedHost pace = new();
            HostOptions options = new()
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(Script()),
                Opponents = [VehicleId, VehicleId],
                OpponentCapability = (id, specs) => AiDriverScenarios.CapabilityOf(id, in specs),
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            using SteppedHost running = pace.Start(host);

            FrameView view = default;
            Vector3[] start = new Vector3[2];
            long tickBytes = 0;
            for (int i = 0; i < frames; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                host.Tick(Frame, ref view);
                long after = GC.GetAllocatedBytesForCurrentThread();
                if (i >= 30) tickBytes += after - before;
                if (i == firstFrame)
                    for (int k = 0; k < 2; k++) start[k] = view.Opponents[k].Body.Position;
                pace.Advance(Frame);
            }
            Require(view.OpponentCount == 2, $"OpponentCount = {view.OpponentCount} (attendu 2)");
            for (int k = 0; k < 2; k++)
            {
                Vector3 end = view.Opponents[k].Body.Position;
                Require(IsFinite(end), $"pose de l'adversaire {k} non finie");
                float travelled = Vector3.Distance(start[k], end);
                Console.WriteLine($"    adversaire {k} : {travelled:F0} m depuis la grille");
                Require(travelled > minimumTravelMeters, $"adversaire {k} : {travelled:F1} m parcourus en {(frames - firstFrame) / 60d:F1} s (plus de {minimumTravelMeters} m attendus : l'IA doit rouler)");
            }
            Require(tickBytes == 0, $"Tick : {tickBytes} octets alloués sur {frames - 30} images avec adversaires IA (attendu 0)");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Adversaires à la frontière : GameHost headless avec 3 adversaires (deux Porsche, une Mercedes) qui accélèrent ; <c>OpponentCount</c> = 3,
    /// <c>SessionInfo.Opponents</c> dans l'ordre, poses finies et distinctes, roues en rotation, 0 octet par <c>Tick</c> et par lecture de <see cref="ProbeClient"/>.
    /// </summary>
    public static void VerifyOpponents()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-opponents-"));
        Directory.CreateDirectory(userData);
        try
        {
            string[] ids = [VehicleId, "mercedes_amg_gt3", VehicleId];
            SteppedHost pace = new();
            HostOptions options = new()
            {
                LoopOptions = pace.LoopOptions,
                Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
                VehicleId = VehicleId,
                StageId = StageId,
                WindowHandle = 0,
                DriverOverride = new ScriptedDriver(Script()),
                Opponents = ids,
                OpponentDriverFactory = _ => new AdversairesScenarios.ConstantDriver(new DriverInputs { RequestedGear = 1, Throttle = .6f }),
                Conditions = new HostConditions(HostWeatherPreset.SettlingRain, 70f, 1, 120d, HostInitialWater.FromWeather, "wet"),
                Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            SessionInfo info = host.Info;
            Require(info.Opponents.Count == 3, $"SessionInfo.Opponents : {info.Opponents.Count} véhicule(s) au lieu de 3");
            for (int i = 0; i < ids.Length; i++)
                Require(info.Opponents[i].Id == ids[i] && info.Opponents[i].Dynamics.WheelRadiusMeters > 0f && info.Opponents[i].Visual.Model.Length > 0,
                    $"SessionInfo.Opponents[{i}] : « {info.Opponents[i].Id} » au lieu de « {ids[i]} » ou dimensions absentes");
            ProbeClient client = new(info);
            Require(client.OpponentInfoCount == 3, "ProbeClient doit lire SessionInfo.Opponents");
            using SteppedHost running = pace.Start(host);

            FrameView view = default;
            long tickBytes = 0;
            float surface = 0f;
            for (int i = 0; i < 600; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                host.Tick(Frame, ref view);
                for (int k = 0; k < 3; k++) surface = MathF.Max(surface, view.OpponentExtras[k].Spray + view.OpponentExtras[k].Wet);
                long after = GC.GetAllocatedBytesForCurrentThread();
                client.Apply(in view, host.Buffers, host.Events);
                if (i >= 30) tickBytes += after - before;
                pace.Advance(Frame);
            }
            Require(view.Version == FrameView.CurrentVersion, $"Version = {view.Version}");
            Require(view.OpponentCount == 3 && client.OpponentCount == 3, $"OpponentCount = {view.OpponentCount} (attendu 3)");
            Vector3 player = view.Body.Position;
            for (int i = 0; i < 3; i++)
            {
                OpponentView opponent = view.Opponents[i];
                Require(IsFinite(opponent.Body.Position) && float.IsFinite(opponent.Body.Rotation.W) && float.IsFinite(opponent.Body.Rotation.X)
                    && float.IsFinite(opponent.Body.Rotation.Y) && float.IsFinite(opponent.Body.Rotation.Z), $"pose de l'adversaire {i} non finie");
                Require(MathF.Abs(opponent.Body.Rotation.Length() - 1f) < 1e-3f, $"rotation de l'adversaire {i} non normalisée");
                Require(Vector3.Distance(opponent.Body.Position, player) > 2f, $"adversaire {i} confondu avec le joueur");
                for (int w = 0; w < 4; w++)
                    Require(float.IsFinite(opponent.Wheels[w].SpinRad) && float.IsFinite(opponent.Wheels[w].SteerRad) && float.IsFinite(opponent.Wheels[w].SuspensionMeters),
                        $"roue {w} de l'adversaire {i} non finie");
                for (int j = i + 1; j < 3; j++)
                    Require(Vector3.Distance(opponent.Body.Position, view.Opponents[j].Body.Position) > 1f, $"adversaires {i} et {j} confondus");
            }
            Require(client.MaxOpponentSpinRad > 0f && client.MaxOpponentSuspensionMeters > 0f, $"roues immobiles : rotation {client.MaxOpponentSpinRad}, débattement {client.MaxOpponentSuspensionMeters}");
            Require(surface > 0f, $"surface des adversaires après 10 s de pluie : {surface} (attendu non nulle)");
            Require(tickBytes == 0, $"Tick : {tickBytes} octets alloués sur 570 images avec adversaires (attendu 0)");
            Console.WriteLine($"    adversaires : 3 sur la frontière, rotation de roue max {client.MaxOpponentSpinRad:F2} rad, débattement max {client.MaxOpponentSuspensionMeters * 1000:F1} mm, 0 octet par Tick");
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    private static Played Play()
    {
        if (_played is not null) return _played;
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-probe-"));
        Directory.CreateDirectory(userData);
        try { return _played = Run(clientRoot, userData); }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static DriverInputs[] Script()
    {
        // Gaz et rapports montants, puis braquage contre le bord de la piste ; essuie-glaces et feu de pluie dès le départ.
        DriverInputs[] commands = new DriverInputs[60_000];
        for (int i = 0; i < commands.Length; i++)
        {
            double seconds = i / 1000d;
            commands[i] = new DriverInputs
            {
                RequestedGear = seconds < 1.5 ? 1 : seconds < 3 ? 2 : 3,
                Throttle = seconds < .2 || seconds is > 2.5 and < 2.8 ? 0f : 1f,
                AntiLagEnabled = true,
                SteeringWheelAngleRad = seconds < 5.5 ? 0f : seconds < 7 ? 1.2f : 0f,
                Brake = seconds is > 4 and < 4.5 ? .5f : 0f,
                Wipers = WiperMode.High,
                RainLight = true,
            };
        }
        return commands;
    }

    private static Played Run(string clientRoot, string userData)
    {
        SteppedHost pace = new();
        HostOptions options = new()
        {
            LoopOptions = pace.LoopOptions,
            Content = new DirectoryHostContent(clientRoot, userData, HostEngine.Godot),
            VehicleId = VehicleId,
            StageId = StageId,
            WindowHandle = 0,
            DriverOverride = new ScriptedDriver(Script()),
            // Pluie progressive : l'horloge météo est accélérée, 10 s de jeu parcourent 20 minutes de la chronologie.
            Conditions = new HostConditions(HostWeatherPreset.SettlingRain, 70f, 1, 120d, HostInitialWater.FromWeather, "wet") { Wind = new HostWind(HostWindMode.FromWeather, 45f, 1u, true) },
            WiperGeometryProvider = () => new WiperGeometry([new WiperBladeGeometry(Quaternion.Identity, new Vector3(.6f, 0f, .9f))], new Vector3(.6f, .3f, .9f)),
            HoodMountProvider = () => new Vector3(.6f, 0f, 1f),
            RubberLevel = .5f,
            Log = (level, message) => { if (level == HostLogLevel.Error) Console.Error.WriteLine("host : " + message); },
        };
        using GameHost host = GameHost.Create(options);
        host.Compose();
        ProbeClient client = new(host.Info);
        float settings = ProbeClient.ReadSettings(host.Settings);
        // Ce que le client envoie avant le départ : aspect sec de la scène, géométrie des pneus mesurée sur le modèle.
        host.SetWeatherBase(new WeatherBaseCommand(1.5f, .8f, 1f, .5f, new Vector4(.3f, .4f, .5f, 1f), new Vector4(.6f, .6f, .7f, 1f)));
        for (int wheel = 0; wheel < 4; wheel++) host.SetTireGeometry(wheel, .3475f, .22f, .15f);
        using SteppedHost running = pace.Start(host);
        List<FrameView> views = new(Frames);
        FrameView view = default;
        long tickBytes = 0, readBytes = 0;
        for (int i = 0; i < Frames; i++)
        {
            if (i == ResetFrame) host.Commands.Send(HostAction.ResetAttempt);
            if (i == 20) { host.Commands.Send(HostAction.DashboardPageNext); host.Commands.Send(HostAction.ToggleInputHud); host.Commands.Send(HostAction.ToggleSuspensionHub); host.Commands.Send(HostAction.NextCameraView); }
            if (i == 200) host.Commands.SetFreeCamera(new FreeCameraCommand(Op: FreeCameraOp.ToggleFree));
            if (i == 300) host.Commands.SetFreeCamera(new FreeCameraCommand(Op: FreeCameraOp.SetMode, A: 1f));
            long before = GC.GetAllocatedBytesForCurrentThread();
            host.Tick(Frame, ref view);
            long middle = GC.GetAllocatedBytesForCurrentThread();
            client.Apply(in view, host.Buffers, host.Events);
            long after = GC.GetAllocatedBytesForCurrentThread();
            if (i >= 30) { tickBytes += middle - before; readBytes += after - middle; }
            views.Add(view);
            pace.Advance(Frame);
        }
        return new Played(client, views, tickBytes, readBytes, settings);
    }

    /// <summary>Champs consommés : chaque champ feuille de FrameView est écrit par l'hôte et lu par un fichier du client.</summary>
    public static void VerifyFields()
    {
        Played played = Play();
        string clientDirectory = GameHostScenarios.FindClientSources();
        string[] files = Directory.GetFiles(clientDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/")).ToArray();
        string text = string.Join('\n', files.Select(File.ReadAllText));
        List<string> neverWritten = [], neverRead = [], staleExceptions = [];
        HashSet<string> seen = [];
        foreach (Leaf leaf in Leaves(typeof(FrameView)))
        {
            if (!seen.Add(leaf.Path)) continue;
            bool written = Leaves(typeof(FrameView)).Where(l => l.Path == leaf.Path).Any(l => played.Views.Any(v => NonZero(in v, l)));
            if (!written && !ZeroAllowed.ContainsKey(leaf.Path) && !Marginal.ContainsKey(leaf.Path)) neverWritten.Add(leaf.Path);
            if (written && ZeroAllowed.ContainsKey(leaf.Path)) staleExceptions.Add(leaf.Path + " (écrit : retirer l'exception d'écriture)");
            bool read = leaf.Segments.Length == 1 || IsRead(text, leaf) || (Accessors.TryGetValue(leaf.Path, out string[]? alternatives) && alternatives.Any(a => IsRead(text, leaf with { Segments = a.Split('.') })));
            if (!read && !ReadElsewhere.ContainsKey(leaf.Path)) neverRead.Add(leaf.Path);
        }
        Require(neverWritten.Count == 0, $"{neverWritten.Count} champ(s) jamais écrit(s) par l'hôte : {string.Join(", ", neverWritten)}");
        Require(neverRead.Count == 0, $"{neverRead.Count} champ(s) jamais lu(s) par le client : {string.Join(", ", neverRead)}");
        Require(staleExceptions.Count == 0, $"exceptions périmées : {string.Join(", ", staleExceptions)}");
        Console.WriteLine($"    champs consommés : {seen.Count} champs feuilles, {ReadElsewhere.Count} exceptions de lecture, {ZeroAllowed.Count} d'écriture");
    }

    // Exceptions transitoires (autorisées par l'utilisateur) : champs de la vue commune lus par Unreal seul, Godot n'y est pas encore
    // rebranché. Le plan 73 les supprime toutes.
    private const string TransitionReason = "transitoire : plan 73 (Godot à rebrancher sur la vue commune)";

    private const string PauseZeroReason = "la session factice ne met jamais en pause (Échap) ; couverte par « pause : échap » et « pause : reprise »";
    private const string SprayZeroReason = "gerbe nulle au sec ; couverte par « gerbe : publication des adversaires »";

    // Champs au seuil dans la session factice : écrits sur 0 à quelques images selon la charge, donc ni exigés ni exemptés
    // (pas de contrôle d'exception périmée). Réservé à un seuil physique que le script ne peut pas franchir nettement.
    private static readonly Dictionary<string, string> Marginal = new()
    {
        ["Ffb.LoopState"] = "mesure de la boucle (0 à 2), fenêtre complète après 1 s de simulation",
        ["Ffb.RequestedHz"] = "boucle de la session factice", ["Ffb.AchievedHz"] = "mesure de la boucle",
        ["Ffb.AchievedBatchHz"] = "mesure de la boucle", ["Ffb.AverageCalculationMs"] = "mesure de la boucle",
        ["Ffb.MaxCalculationMs"] = "mesure de la boucle", ["Ffb.AverageLatenessMs"] = "mesure de la boucle",
        ["Ffb.MaxLatenessMs"] = "mesure de la boucle", ["Ffb.PublishToSendAverageMs"] = "délai publication vers envoi, nul sans sortie FFB",
        ["Ffb.PublishToSendMaxMs"] = "délai publication vers envoi, nul sans sortie FFB",
        ["Ffb.OverBudgetBatches"] = "compteur, nul si la charge est tenue", ["Ffb.CatchUpBatches"] = "compteur, nul si la charge est tenue",
        ["Ffb.DroppedBatches"] = "compteur, nul si la charge est tenue",
        ["Transmission"] = "0 = automatique par défaut ; le scénario « contrôles : présentation » le compare au profil",
        ["SprayCars.Wheels.BowKgPerS"] = "vague d'étrave si profondeur × vitesse > drainage des rainures (0,05 m²/s), "
            + "0 à 1 image sur 600 même sur piste détrempée ; répartition couverte par « gerbe : répartition »",
    };
    private const string OpponentZeroReason = "adversaires : la session factice est solo ; couverts par « frontière : adversaires »";

    // Champs que le client lit par une propriété calculée de l'hôte (FrameView.Dashboard.cs, StageView) : le chemin lu à la place.
    private static readonly Dictionary<string, string[]> Accessors = new()
    {
        ["Stage.State"] = ["Stage.IsRunning", "Stage.IsFinished"], ["Stage.Flags"] = ["Stage.Delta", "Stage.Best"],
        ["Stage.DeltaSeconds"] = ["Stage.Delta"], ["Stage.BestSeconds"] = ["Stage.Best"],
    };

    private const string DamageReason = "bloc Damage pour un client natif : le client Godot ne lit que ZoneWeight01, SplitterDetached, WingDetached ; DamageView (100 octets) figé par « host : frameview »";

    /// <summary>Tables d'exceptions, lues par « contrat d'hôte : aucune exception sans plan » (plan 77).</summary>
    internal static IEnumerable<(string Table, IReadOnlyDictionary<string, string> Entries)> ExceptionTables() =>
        [(nameof(ReadElsewhere), ReadElsewhere), (nameof(ZeroAllowed), ZeroAllowed)];

    // Champs lus hors du client : chemin depuis le bloc, raison.
    private static readonly Dictionary<string, string> ReadElsewhere = new()
    {
        ["Tyres.Emissions.RubberSmokeKg"] = "lu par l'hôte (EffectsPublisher, plan 68 prompt 07) : le client lit les nombres de particules de Effects.Spawns", ["Tyres.Emissions.SteamKg"] = "idem",
        ["Tyres.Emissions.SoilDustKg"] = "idem", ["Tyres.Emissions.SoilDebrisKg"] = "idem",
        ["SprayCars.Wheels.BowKgPerS"] = "lu par l'hôte (EffectsPublisher) : le client lit Effects.SprayBowSpawns", ["SprayCars.Wheels.JetKgPerS"] = "idem : Effects.SprayJetSpawns",
        ["Effects.Styles.GrainKg"] = "style de sol publié pour les clients natifs : le client Godot lit les nombres de particules de Effects.Spawns", ["Effects.Styles.Drag"] = "sans emploi dans le client Godot (toujours 0)",
        ["Effects.Styles.Speed"] = "idem", ["Effects.Styles.Spread"] = "idem",
        ["Weather.WindVelocity"] = "vent publié (plan 63, prompt 04) : lu par les nuages des clients aux prompts suivants",
        ["Weather.WindMeanMps"] = "idem", ["Weather.WindScrollMeters"] = "idem",
        ["Weather.AirTemperatureC"] = "température de l'air : le mirage est calculé par l'hôte (WeatherFxPublisher), le client lit WeatherFx.HeatHaze01",
        ["Tyres.PressureBar"] = "lu par l'hôte (DashboardPublisher, plan 68 prompt 05) : le client lit les textes de DashScreen", ["Tyres.BrakeDiscTemperatureC"] = "idem",
        ["Stage.ElapsedSeconds"] = "idem", ["Stage.DeltaSeconds"] = "idem", ["Stage.BestSeconds"] = "idem", ["Stage.Progress01"] = "idem", ["Stage.CheckpointsPassed"] = "idem",
        ["Stage.CheckpointCount"] = "idem", ["Stage.State"] = "idem", ["Stage.Flags"] = "idem",
        ["Dynamics.Gear"] = "lu par l'hôte (HudPublisher, plan 68 prompt 04) : le client lit les textes de Hud", ["Tyres.Cells"] = "idem", ["Weather.HudVisible"] = "idem", ["Weather.HudTrend"] = "idem",
        ["Weather.HudWaterLevel"] = "idem", ["Weather.TireCompound"] = "idem",
        ["Version"] = "contrat : version de la disposition", ["AttemptId"] = "contrat : rejeu et client factice", ["Tick"] = "contrat : rejeu et client factice",
        ["SimulatedSeconds"] = "contrat : rejeu et client factice",
        ["Wheels.Hub"] = "client Unreal (VerifyUnrealReference) : Godot place les roues par les nœuds de son modèle",
        ["Dashboard.Values"] = "manifeste dashboardLights : n'importe lequel des 29 signaux peut être lu",
        ["Dashboard.AvailableMask"] = "manifeste dashboardLights",
        ["Camera.FreeDistanceMeters"] = "tools/godot/verify_free_camera.gd par ChaseCamera", ["Camera.FreeElevationDegrees"] = "tools/godot/verify_free_camera.gd par ChaseCamera",
        ["Camera.FreePivot"] = "tools/godot/verify_free_camera.gd par ChaseCamera", ["Camera.FreeFlying"] = "tools/godot/verify_free_camera.gd par ChaseCamera",
        ["Replay.Active"] = "le client sait déjà s'il rejoue ; le client factice le lit",
        ["Damage.EngineDamage01"] = DamageReason, ["Damage.CoolantFraction01"] = DamageReason, ["Damage.RackOffsetRad"] = DamageReason,
        ["Damage.BrokenWheelMask"] = DamageReason, ["Damage.EngineSeized"] = DamageReason, ["Damage.DamageWarning"] = DamageReason,
        ["Ground.SkidPointCount"] = "client natif : le client Godot lit la longueur de HostBuffers.SkidPoints ; GroundView (12 octets) figé par « host : frameview »",
        ["Tyres.Emissions.WaterSprayKg"] = "le client Godot lit les débits de SprayCars ; le cumul reste publié (disposition figée, client Unreal)",
        ["SprayPuffs.Car"] = "indice de la voiture émettrice, non lu : position, taille et opacité suffisent au rendu",
        ["Damage.CrushMeters"] = "client natif (écrasement absolu en mètres) ; la taille de DamageView (100 octets) est figée par « host : frameview »",
        ["View.Mirrors.YawDegrees"] = TransitionReason, ["View.Mirrors.PitchDegrees"] = TransitionReason, ["View.Mirrors.Custom"] = TransitionReason,
        ["Keychain.PositionMeters"] = TransitionReason, ["Keychain.VelocityMps"] = TransitionReason, ["Keychain.TwistRad"] = TransitionReason,
        ["Keychain.Squash"] = TransitionReason, ["OpponentExtras.Spray"] = TransitionReason, ["OpponentExtras.Front"] = TransitionReason,
        ["OpponentExtras.Top"] = TransitionReason, ["OpponentExtras.Wet"] = TransitionReason, ["OpponentExtras.Dust"] = TransitionReason,
    };

    // Champs qui valent 0 dans la session du client factice, avec la raison (état que le script ne provoque pas).
    private static readonly Dictionary<string, string> ZeroAllowed = new()
    {
        ["Surface.DiscGlow.R"] = "disques sous 450 °C en 10 s de roulage sous la pluie", ["Surface.DiscGlow.G"] = "idem", ["Surface.DiscGlow.B"] = "idem", ["Surface.DiscGlow.Energy"] = "idem",
        ["Surface.WaterFilm.AccelXMps2"] = "accélération latérale du film d'eau : 0 tant que la trame n'a pas de signal de lacet (comme le client)",
        ["Hud.ReplayStatus"] = "libellés du rejeu : la session factice n'est pas un rejeu", ["Hud.ReplayWarning"] = "idem", ["Hud.ReplayHelp"] = "idem", ["Hud.ReplayEnded"] = "idem",
        ["Camera.ReplayShot"] = "plan de rejeu : nul hors rejeu et sans ReplayCameras (session factice)",
        ["View.Mirrors.YawDegrees"] = TransitionReason, ["View.Mirrors.PitchDegrees"] = TransitionReason, ["View.Mirrors.Custom"] = TransitionReason,
        ["Keychain.Squash"] = TransitionReason, ["OpponentExtras.Spray"] = TransitionReason, ["OpponentExtras.Front"] = TransitionReason,
        ["OpponentExtras.Top"] = TransitionReason, ["OpponentExtras.Wet"] = TransitionReason, ["OpponentExtras.Dust"] = TransitionReason,
        ["Wipers.LiftRad"] = "essuie-glace : le ressort tient le balai sur la vitre dans toute la plage de roulage",
        ["Dynamics.BackfireActive"] = "postcombustion : le script ne lève pas les gaz à haut régime assez longtemps",
        ["Tyres.Emissions.RubberSmokeKg"] = "fumée de gomme : glissement sec prolongé, absent sous la pluie",
        ["Effects.Spawns.Smoke"] = "fumée de gomme : glissement sec prolongé, absent sous la pluie (formule couverte par « équivalence émissions »)",
        ["Effects.Spawns.Steam"] = "vapeur : surface mouillée très chaude, absente de la session factice", ["Effects.Spawns.Dust"] = "poussière de sol : roues hors du bitume, absente de la session factice",
        ["Effects.Styles.Drag"] = "sans emploi dans le client Godot : toujours 0", ["Effects.Styles.Speed"] = "idem", ["Effects.Styles.Spread"] = "idem",
        ["Tyres.AeroCount"] = "aucune voiture du dépôt n'a d'aérodynamique active", ["Tyres.AeroOpenings"] = "aucune voiture du dépôt n'a d'aérodynamique active",
        ["WeatherFx.HeatHaze01"] = "mirage : nul sous la pluie de la session factice (formule couverte par « équivalence météo de présentation »)",
        ["DashScreen.DeltaSeconds"] = "écart de l'écran de bord : demande un tour, plus de 10 s", ["DashScreen.DeltaPresent"] = "idem",
        ["DashScreen.Wheels.FlatSpot"] = "plat de pneu au-delà de 0,3 mm : demande un blocage de roue, absent d'une session de 10 s",
        ["Stage.DeltaSeconds"] = "écart et meilleur temps demandent un tour : plus de 10 s", ["Stage.BestSeconds"] = "demande un tour : plus de 10 s",
        ["Stage.CheckpointsPassed"] = "premier point de contrôle au-delà de la sortie de piste du script",
        ["Damage.EngineDamage01"] = "le choc du script écrase la caisse sans casser le moteur", ["Damage.RackOffsetRad"] = "choc de roue : non provoqué",
        ["Damage.WingDetached"] = "arrachement : énergie du choc insuffisante", ["Damage.EngineSeized"] = "moteur serré : non provoqué",
        ["Health.Faulted"] = "défaut de simulation : la session factice n'en provoque pas", ["Health.FaultTick"] = "idem",
        ["Camera.SeatForwardMeters"] ="réglage de siège du profil : 0 par défaut", ["Camera.SeatUpMeters"] = "réglage de siège du profil : 0 par défaut",
        ["Camera.LookingBack"] = "regard arrière : commande d'un périphérique",
        ["Replay.Active"] = "rejeu : la session factice n'en joue pas", ["Replay.UserPaused"] = "rejeu : la session factice n'en joue pas",
        ["Replay.Ended"] = "rejeu : la session factice n'en joue pas", ["Replay.AwaitingStart"] = "rejeu : la session factice n'en joue pas",
        ["Replay.TimeScale"] = "rejeu : la session factice n'en joue pas", ["Replay.LatestTick"] = "rejeu : la session factice n'en joue pas",
        ["Replay.SimulationSeconds"] = "rejeu : la session factice n'en joue pas", ["Replay.StageProgress"] = "rejeu : la session factice n'en joue pas",
        ["PauseState"] = PauseZeroReason, ["ResumeCountdown"] = PauseZeroReason,
        ["SprayPuffs.Car"] = SprayZeroReason, ["WindscreenSprayKgPerM2PerS"] = SprayZeroReason,

        ["Inputs.Steering01"] = "commandes lues par un périphérique : le pilote scripté les court-circuite", ["Inputs.Throttle01"] = "idem",
        ["Inputs.Brake01"] = "idem", ["Inputs.Clutch01"] = "idem", ["Inputs.Handbrake01"] = "idem",
        ["GearDiagnostic"] = "aucun rapport refusé : le pilote scripté court-circuite la boîte ; refus provoqué par « frontière : refus de rapport »",
        ["OpponentCount"] = OpponentZeroReason, ["Opponents.Body"] = OpponentZeroReason, ["Opponents.Wheels.SpinRad"] = OpponentZeroReason,
        ["Opponents.Wheels.SteerRad"] = OpponentZeroReason, ["Opponents.Wheels.SuspensionMeters"] = OpponentZeroReason,
    };

    private readonly record struct Leaf(string Path, string[] Segments, Type[] Types, int Offset, int Size);

    private static IEnumerable<Leaf> Leaves(Type root)
    {
        foreach (FieldInfo block in root.GetFields(BindingFlags.Public | BindingFlags.Instance))
            foreach (Leaf leaf in Expand(block.FieldType, [block.Name], [Element(block.FieldType)], Offset(root, block.Name), top: true))
                yield return leaf;
    }

    private static IEnumerable<Leaf> Expand(Type type, string[] segments, Type[] types, int offset, bool top)
    {
        if (IsLeaf(type, top))
        {
            yield return new Leaf(string.Join('.', segments), segments, types[..^1], offset, SizeOf(type));
            yield break;
        }
        if (type.GetCustomAttribute<InlineArrayAttribute>() is { } array)
        {
            Type element = type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType;
            int size = SizeOf(element);
            for (int i = 0; i < array.Length; i++)
                foreach (Leaf leaf in Expand(element, segments, types, offset + i * size, top: false))
                    yield return leaf;
            yield break;
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            foreach (Leaf leaf in Expand(field.FieldType, [.. segments, field.Name], [.. types, Element(field.FieldType)], offset + Offset(type, field.Name), top: false))
                yield return leaf;
    }

    // Type d'un niveau du chemin : l'élément pour un tableau en ligne.
    private static Type Element(Type type) =>
        type.GetCustomAttribute<InlineArrayAttribute>() is not null ? type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType : type;

    /// <summary>
    /// Lecture d'un champ par le code du client (variables et champs d'une classe partielle comptés sur l'ensemble des fichiers) : le chemin entier depuis le bloc (<c>view.Wheels[i].Hub</c>), ou, depuis un niveau du chemin,
    /// une variable de ce niveau (déclarée avec le type du niveau, ou initialisée par le chemin du niveau) suivie du reste du chemin. Jamais le nom seul.
    /// </summary>
    private static bool IsRead(string text, Leaf leaf)
    {
        if (Regex.IsMatch(text, Pattern(leaf.Segments))) return true;
        for (int level = 0; level < leaf.Types.Length; level++)
        {
            string[] prefix = leaf.Segments[..(level + 1)], rest = leaf.Segments[(level + 1)..];
            HashSet<string> aliases = [];
            foreach (Match m in Regex.Matches(text, $@"\b{Regex.Escape(leaf.Types[level].Name)}\s+(\w+)")) aliases.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, $@"\b(\w+)\s*=\s*(?:ref\s+)?(?:readonly\s+)?(?:in\s+)?[\w.\s\[\]]*?{Pattern(prefix)}(?:\s*\[[^\]]*\])?\s*[;,)]"))
                aliases.Add(m.Groups[1].Value);
            if (aliases.Count == 0) continue;
            string pattern = $@"\b(?:{string.Join('|', aliases.Select(Regex.Escape))})(?:\s*\[[^\]]*\])?\s*\.\s*" + Pattern(rest);
            if (Regex.IsMatch(text, pattern)) return true;
        }
        return false;
    }

    private static bool IsLeaf(Type type, bool top) =>
        type.IsPrimitive || type.IsEnum || type.Namespace == "System.Numerics" || type.Name == "Utf8Text32" ||
        (!top && type.Name == "EngineTransform") ||
        (type.GetCustomAttribute<InlineArrayAttribute>() is not null && type.GetFields(BindingFlags.NonPublic | BindingFlags.Instance)[0].FieldType.IsPrimitive);

    private static int Offset(Type type, string field) => (int)Marshal.OffsetOf(type, field);

    private static int SizeOf(Type type) => (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type).Invoke(null, null)!;

    private static bool NonZero(in FrameView view, Leaf leaf)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1));
        foreach (byte b in bytes.Slice(leaf.Offset, leaf.Size)) if (b != 0) return true;
        return false;
    }

    /// <summary>Chemin depuis le bloc : Bloc, puis champs à la suite, un indice éventuel entre deux noms (jamais le nom du champ seul).</summary>
    private static string Pattern(string[] segments) =>
        @"\b" + string.Join(@"(?:\s*\[[^\]]*\])?\s*\.\s*", segments.Select(Regex.Escape)) + @"\b";

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
