using RacingGame.Physics;
using System.Reflection;
using RacingGame.Controls;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Settings;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session.Replay;

namespace RacingGame.Host.Tests;

/// <summary>
/// Équivalence des réglages et menus : lecture et écriture par <see cref="HostSettings"/> égalent l'état des magasins
/// JSON (<c>WeatherSettings</c>, <c>RubberLevelSettingsStore</c>, <c>SimulationSettings</c>, <c>VehicleSettingsStore</c>) et celui de
/// <c>VehicleSettingsSession</c> ; <see cref="HostConditions"/> donne les mêmes <see cref="ReplayConditions"/> ; jumelles par réflexion.
/// </summary>
internal static class FrontiereReglagesScenarios
{
    private const string VehicleId = "2024_porsche_992_gt3_r";
    private const string StageId = "sebring";

    public static void Verify()
    {
        VerifyTwins();
        string root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-frontiere-reglages-"));
        Directory.CreateDirectory(root);
        try
        {
            VerifyStores(Path.Combine(root, "magasins"));
            VerifyVehicle(root);
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static void VerifyTwins()
    {
        Twin(typeof(VehicleUserSettings), typeof(UserSettingsView), ["Unknown", "IsDefault"]);
        Twin(typeof(ReplayConditions), typeof(HostConditions), ["Weather", "IsDefault", "TireBlanketC"], "Preset", "Intensity", "Seed", "TimeScale", "AirTemperatureC", "TireBlanketC");
        Twin(typeof(WeatherSettings), typeof(WeatherSettingsView), []);
        Twin(typeof(SimulationSettings), typeof(SimulationSettingsView), []);
        Twin(typeof(MirrorAdjustment), typeof(MirrorView), ["IsZero"]);
        Twin(typeof(SeatAdjustment), typeof(SeatView), ["IsZero"]);
        Twin(typeof(WindSettings), typeof(HostWind), []);
        EnumTwin(typeof(WindMode), typeof(HostWindMode));
        EnumTwin(typeof(WeatherPreset), typeof(HostWeatherPreset));
        EnumTwin(typeof(InitialTrackWater), typeof(HostInitialWater));
        EnumTwin(typeof(DamageMode), typeof(HostDamageMode));
        EnumTwin(typeof(MirrorId), typeof(HostMirror));
    }

    private static Type Mapped(Type type) =>
        type == typeof(InitialTrackWater) ? typeof(HostInitialWater)
        : type == typeof(DamageMode) ? typeof(HostDamageMode)
        : type == typeof(MirrorAdjustment) ? typeof(MirrorView)
        : type == typeof(SeatAdjustment) ? typeof(SeatView)
        : type == typeof(WindSettings) ? typeof(HostWind)
        : type == typeof(WindMode) ? typeof(HostWindMode)
        : type;

    private static void Twin(Type original, Type twin, string[] skipped, params string[] extras)
    {
        static Dictionary<string, Type> Members(Type type) => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && p.Name != "EqualityContract").ToDictionary(p => p.Name, p => p.PropertyType);
        Dictionary<string, Type> o = Members(original), t = Members(twin);
        foreach ((string name, Type type) in o)
        {
            if (skipped.Contains(name)) continue;
            Type expected = Mapped(Nullable.GetUnderlyingType(type) ?? type);
            if (Nullable.GetUnderlyingType(type) is not null) expected = typeof(Nullable<>).MakeGenericType(expected);
            Require(t.TryGetValue(name, out Type? found) && found == expected, $"{twin.Name} : membre {name} ({type.Name}) absent ou de type différent");
        }
        string[] added = t.Keys.Where(name => !o.ContainsKey(name) || skipped.Contains(name)).Order(StringComparer.Ordinal).ToArray();
        Require(added.SequenceEqual(extras.Order(StringComparer.Ordinal)), $"{twin.Name} : membres en plus [{string.Join(", ", added)}], attendu [{string.Join(", ", extras)}]");
    }

    private static void EnumTwin(Type original, Type twin)
    {
        string[] names = Enum.GetNames(original);
        Require(names.SequenceEqual(Enum.GetNames(twin)), $"{twin.Name} : noms différents de {original.Name}");
        foreach (string name in names)
            Require(Convert.ToInt64(Enum.Parse(original, name)) == Convert.ToInt64(Enum.Parse(twin, name)), $"{twin.Name}.{name} : valeur différente");
    }

    private static void VerifyStores(string directory)
    {
        Directory.CreateDirectory(directory);
        HostSettings settings = HostSettings.Open(directory);
        Require(settings.Weather == HostSettings.DefaultWeather && HostSettings.DefaultWeather == ViewOf(WeatherSettings.Default), "météo : défaut");
        Require(HostSettings.DefaultSimulation == ViewOf(SimulationSettings.Default), "simulation : défaut");
        Require(HostSettings.WeatherScales.SequenceEqual(WeatherSettings.Scales) && HostSettings.InitialWaterCount == WeatherSettings.InitialWaters.Length, "météo : accélérations et eau initiale");
        Require(!settings.HasWeatherFile && !settings.HasRubberFile && !settings.HasSimulationFile, "fichiers absents au départ");

        // Écriture par la façade, relecture directe du magasin (valeurs hors bornes ramenées par la même règle).
        foreach (WeatherSettingsView view in new[]
        {
            new WeatherSettingsView(3, 77, 4242, 2, 4, "intermediate"),
            new WeatherSettingsView(9, 0, -5, 7, -1, "slick"),
            new WeatherSettingsView(1, 30, 0, 1, 2, "wet"),
        })
        {
            Require(settings.SetWeather(view), "météo : écriture");
            WeatherSettings stored = WeatherSettings.Load(directory);
            Require(settings.Weather == ViewOf(stored), $"météo : lecture {settings.Weather} contre magasin {ViewOf(stored)}");
            Require(ViewOf(new WeatherSettings { Preset = view.Preset, Intensity = view.Intensity, Seed = view.Seed, ScaleIndex = view.ScaleIndex,
                InitialIndex = view.InitialIndex, Compound = view.Compound }.Normalized()) == settings.Weather, "météo : bornes");
            Require(HostSettings.Open(directory).Weather == settings.Weather, "météo : relecture par une nouvelle façade");

            // Conditions de session : celles que le menu fabriquait avant la migration.
            foreach (string? compound in new[] { null, "slick", "wet" })
            {
                ReplayConditions direct = new(WeatherPresets.Create((WeatherPreset)stored.Preset, stored.Intensity, (uint)stored.Seed,
                    WeatherSettings.Scales[stored.ScaleIndex], stored.Temperature), WeatherSettings.InitialWaters[stored.InitialIndex], compound);
                SameConditions(settings.Conditions(compound).ToReplay(), direct, $"conditions préréglage {stored.Preset}");
            }
        }
        Require(settings.HasWeatherFile, "météo : fichier écrit");

        // Heure : défaut (Actuel, 21 juin 2026, 14 h 00), aller-retour de persistance et bornes.
        Require(settings.Time == HostSettings.DefaultTime && settings.Time == new TimeSettings(HostTimeMode.Current, new DateOnly(2026, 6, 21).DayNumber, 840), "heure : défaut");
        TimeSettings chosen = new(HostTimeMode.Date, new DateOnly(2031, 3, 30).DayNumber, 125);
        Require(settings.SetTime(chosen), "heure : écriture");
        Require(settings.Time == chosen with { LocalMinutes = 125 } && HostSettings.Open(directory).Time == settings.Time, "heure : aller-retour");
        Require(settings.SetTime(new TimeSettings(HostTimeMode.Date, int.MaxValue, 5000)), "heure : écriture hors bornes");
        Require(settings.Time == new TimeSettings(HostTimeMode.Date, new DateOnly(2099, 12, 31).DayNumber, 1435) && HostSettings.Open(directory).Time == settings.Time, "heure : bornes");

        // Gomme : par spéciale, bornée à 0-1.
        Require(settings.RubberLevel("stage-a") == 0f && settings.Rubber.Levels.Count == 0, "gomme : défaut");
        Require(settings.SetRubberLevel("stage-a", .5f) && settings.SetRubberLevel("stage-b", 3f) && settings.SetRubberLevel("stage-c", -1f), "gomme : écriture");
        RubberLevelSettingsStore rubber = RubberLevelSettingsStore.Load(directory);
        Require(rubber.Levels.Count == 3 && settings.Rubber.Levels.Count == 3, "gomme : trois spéciales");
        foreach (string id in new[] { "stage-a", "stage-b", "stage-c", "autre" })
            Require(settings.RubberLevel(id) == rubber.Get(id) && settings.Rubber.Get(id) == rubber.Get(id), $"gomme : {id}");
        Require(settings.RubberLevel("stage-b") == 1f && settings.RubberLevel("stage-c") == 0f, "gomme : bornes");

        // Importation : la façade écrit ce que le magasin écrirait.
        string imported = Path.Combine(directory, "import");
        string direct2 = Path.Combine(directory, "direct");
        Directory.CreateDirectory(imported);
        Directory.CreateDirectory(direct2);
        HostSettings import = HostSettings.Open(imported);
        import.ImportSimulation(new SimulationSettingsView(2000, 1000, false, 3, 99));
        new SimulationSettings { FrequencyHz = 2000, ForceFeedbackHz = 1000, HighPriority = false, AffinityCore = 3, MaxCatchUpBatches = 99 }.Normalized().Save(direct2);
        import.ImportWeather(new WeatherSettingsView(2, 55, 12, 1, 3, "wet"));
        new WeatherSettings { Preset = 2, Intensity = 55, Seed = 12, ScaleIndex = 1, InitialIndex = 3, Compound = "wet" }.Normalized().Save(direct2);
        Dictionary<string, float> levels = new() { ["x"] = .5f, ["y"] = 1f };
        import.ImportRubber(levels);
        new RubberLevelSettingsStore { Levels = levels }.Save(direct2);
        Require(import.HasSimulationFile && import.HasWeatherFile && import.HasRubberFile, "importation : fichiers écrits");
        foreach (string name in new[] { SimulationSettings.FileName, WeatherSettings.FileName, RubberLevelSettingsStore.FileName })
            Require(File.ReadAllText(Path.Combine(imported, name)) == File.ReadAllText(Path.Combine(direct2, name)), $"importation : {name} identique");
        Require(import.RubberLevel("x") == .5f && import.Weather.Preset == 2, "importation : relue par la façade");
    }

    private static void SameConditions(ReplayConditions a, ReplayConditions b, string label)
    {
        Require(a.TireCompound == b.TireCompound && a.InitialWater == b.InitialWater && a.IsDefault == b.IsDefault, $"{label} : composé, eau initiale");
        Require(a.Weather.TimeScale == b.Weather.TimeScale && a.Weather.Keys.Count == b.Weather.Keys.Count && a.Weather.IsDry == b.Weather.IsDry, $"{label} : chronologie");
        for (int i = 0; i < a.Weather.Keys.Count; i++) Require(a.Weather.Keys[i] == b.Weather.Keys[i], $"{label} : clé {i}");
    }

    private static void VerifyVehicle(string root)
    {
        Require(HostConditions.Dry.ToReplay().IsDefault, "HostConditions.Dry : conditions par défaut");
        SameConditions(HostConditions.Dry.ToReplay(), ReplayConditions.Dry, "HostConditions.Dry");

        string dirA = Path.Combine(root, "a"), dirB = Path.Combine(root, "b");
        using GameHost a = NewHost(dirA), b = NewHost(dirB);
        a.Compose();
        b.Compose();
        HostSettings facade = a.Settings;
        VehicleSettingsSession direct = b.Controls.Cockpit;
        // Un dossier neuf pose un avis de profil, et ControlsService ne charge alors pas le magasin du véhicule (préexistant) : relecture explicite.
        facade.ReloadVehicleSettings();
        direct.Reload(dirB);
        int changes = 0;
        facade.VehicleChanged += () => changes++;
        Require(ReferenceEquals(a.Settings, facade), "GameHost.Settings : même instance");
        Require(facade.Vehicle == ViewOf(a.Controls.Cockpit.Current), "véhicule : défauts");

        void Step(string label, Action<HostSettings> viaFacade, Action<VehicleSettingsSession> viaSession)
        {
            int before = changes;
            viaFacade(facade);
            viaSession(direct);
            Require(facade.Vehicle == ViewOf(direct.Current) && facade.Vehicle == ViewOf(a.Controls.Cockpit.Current), $"{label} : état {facade.Vehicle}");
            Require(changes > before, $"{label} : VehicleChanged levé");
        }

        Step("FOV", f => f.SetInteriorFov(70f), s => s.SetInteriorFov(70f));
        Step("FOV hors bornes", f => f.SetInteriorFov(500f), s => s.SetInteriorFov(500f));
        Step("FOV défaut", f => f.ResetFov(), s => s.ResetFov());
        Step("mouvement de vue", f => f.SetViewMotion(150f), s => s.SetViewMotion(150f));
        Step("dégâts", f => f.SetDamageMode(HostDamageMode.VisualOnly), s => s.SetDamageMode(DamageMode.VisualOnly));
        Step("rétroviseur gauche", f => f.SetMirror(HostMirror.Left, 4f, -3f), s => s.SetMirror(MirrorId.Left, 4f, -3f));
        Step("rétroviseur droit", f => f.SetMirror(HostMirror.Right, 40f, 3f), s => s.SetMirror(MirrorId.Right, 40f, 3f));
        Step("rétroviseur central", f => f.SetMirror(HostMirror.Center, -2f, 1f), s => s.SetMirror(MirrorId.Center, -2f, 1f));
        Step("rétroviseur gauche réglé", f => f.SetMirrorCustom(HostMirror.Left, true), s => s.SetMirrorCustom(MirrorId.Left, true));
        Step("siège avancé", _ => a.Controls.Cockpit.AdjustSeat(ControlActionKind.SeatForward), s => s.AdjustSeat(ControlActionKind.SeatForward));
        Require(facade.Vehicle.Seat != default, "siège avancé : décalage non nul");
        Step("siège remis", f => f.ResetSeat(), s => s.ResetSeat());
        Step("rétroviseurs remis", f => f.ResetMirrors(), s => s.ResetMirrors());
        Step("réglages finaux", f => { f.SetInteriorFov(60f); f.SetDamageMode(HostDamageMode.Off); f.SetMirror(HostMirror.Left, 5f, 5f); f.SetMirrorCustom(HostMirror.Left, true); },
            s => { s.SetInteriorFov(60f); s.SetDamageMode(DamageMode.Off); s.SetMirror(MirrorId.Left, 5f, 5f); s.SetMirrorCustom(MirrorId.Left, true); });

        facade.CenterMirrorAdjustable = true;
        Require(a.Controls.Cockpit.CenterMirrorAdjustable && facade.CenterMirrorAdjustable, "rétroviseur central réglable : écriture");
        facade.CenterMirrorAdjustable = false;
        Require(!a.Controls.Cockpit.CenterMirrorAdjustable, "rétroviseur central réglable : retrait");

        // Magasin JSON : ce que la façade a écrit est ce que la session directe a écrit, et la relecture donne la même vue.
        a.Controls.Cockpit.Flush();
        b.Controls.Cockpit.Flush();
        VehicleUserSettings storedA = new VehicleSettingsStore(dirA).Load().Library!.Get(VehicleId);
        VehicleUserSettings storedB = new VehicleSettingsStore(dirB).Load().Library!.Get(VehicleId);
        Require(ViewOf(storedA) == ViewOf(storedB) && ViewOf(storedA) == facade.Vehicle, "magasin : contenu égal à la vue de la façade");
        Require(Math.Abs(storedA.InteriorFovDegrees - 60f) < 1e-6f && storedA.DamageMode == DamageMode.Off && storedA.MirrorLeftCustom == true, "magasin : valeurs finales");

        // Rechargement : après une écriture directe du fichier, la façade relit comme la session.
        VehicleSettingsLibrary library = new VehicleSettingsStore(dirA).Load().Library!;
        library.Set(VehicleId, storedA with { InteriorFovDegrees = 33f, ViewMotionPercent = 20f });
        new VehicleSettingsStore(dirA).Save(library);
        new VehicleSettingsStore(dirB).Save(library);
        int before = changes;
        facade.ReloadVehicleSettings();
        direct.Reload(dirB);
        Require(facade.Vehicle == ViewOf(direct.Current) && facade.Vehicle.InteriorFovDegrees == 33f && facade.Vehicle.ViewMotionPercent == 20f, "rechargement : état");
        Require(changes == before + 1, "rechargement : VehicleChanged levé une fois");

        // FOV capot : les actions suivent la vue active, et le réglage capot reste après un changement de vue.
        bool hoodView = false;
        direct.HoodViewActive = () => hoodView;
        float interior = direct.Current.InteriorFovDegrees;
        direct.AdjustFov(1f);
        Require(direct.Current.InteriorFovDegrees == interior + 1f && direct.Current.HoodFovDegrees is null,
            "vue intérieure : l'action règle le FOV intérieur seul");
        hoodView = true;
        direct.AdjustFov(-3f);
        Require(direct.Current.HoodFovDegrees == direct.DefaultHoodFovDegrees - 3f && direct.Current.InteriorFovDegrees == interior + 1f,
            "vue capot : l'action règle le FOV capot depuis le défaut du manifeste");
        direct.SetHoodFov(80f);
        hoodView = false;
        direct.AdjustFov(2f);
        hoodView = true;
        Require(direct.Current.HoodFovDegrees == 80f, "réglage capot gardé après changement de vue");
        direct.ResetFov();
        Require(direct.Current.HoodFovDegrees is null && direct.Current.InteriorFovDegrees == interior + 3f,
            "réinitialisation en vue capot : FOV capot seul, retour au défaut du manifeste");

        // Sans hôte, seuls les magasins JSON sont disponibles.
        bool refused = false;
        try { _ = HostSettings.Open(root).Vehicle; }
        catch (InvalidOperationException) { refused = true; }
        Require(refused, "Open : les réglages du véhicule exigent un hôte");
    }

    private static GameHost NewHost(string userData) => GameHost.Create(new HostOptions
    {
        Content = new DirectoryHostContent(GameHostScenarios.FindClientRoot(), userData, HostEngine.Godot),
        VehicleId = VehicleId,
        StageId = StageId,
    });

    private static WeatherSettingsView ViewOf(WeatherSettings s) => new(s.Preset, s.Intensity, s.Seed, s.ScaleIndex, s.InitialIndex, s.Compound,
        s.Wind, s.WindDirection, s.WindCar, s.Temperature, s.ClimateProposal, s.TireBlanketC);

    private static SimulationSettingsView ViewOf(SimulationSettings s) => new(s.FrequencyHz, s.ForceFeedbackHz, s.HighPriority, s.AffinityCore, s.MaxCatchUpBatches);

    private static MirrorView ViewOf(MirrorAdjustment m) => new(m.YawDegrees, m.PitchDegrees);

    private static UserSettingsView ViewOf(VehicleUserSettings s) => new()
    {
        InteriorFovDegrees = s.InteriorFovDegrees,
        HoodFovDegrees = s.HoodFovDegrees,
        ViewMotionPercent = s.ViewMotionPercent,
        Seat = new SeatView(s.Seat.ForwardMeters, s.Seat.UpMeters, s.Seat.PitchDegrees),
        AbsLevel = s.AbsLevel,
        TcLevel = s.TcLevel,
        BrakeBiasOffsetPercent = s.BrakeBiasOffsetPercent,
        ThrottleLevel = s.ThrottleLevel,
        EngineMap = s.EngineMap,
        SteeringWeight = s.SteeringWeight,
        MirrorLeft = ViewOf(s.MirrorLeft),
        MirrorRight = ViewOf(s.MirrorRight),
        MirrorCenter = ViewOf(s.MirrorCenter),
        MirrorLeftCustom = s.MirrorLeftCustom,
        MirrorRightCustom = s.MirrorRightCustom,
        MirrorCenterCustom = s.MirrorCenterCustom,
        DamageMode = (HostDamageMode)s.DamageMode,
    };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
