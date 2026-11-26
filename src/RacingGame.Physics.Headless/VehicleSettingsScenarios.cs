using System.Text.Json.Nodes;
using RacingGame.Controls;

/// <summary>Per-vehicle user settings: model, store guarantees, migration and independence from control profiles.</summary>
internal static class VehicleSettingsScenarios
{
    private static readonly SeatAdjustment SeatA = new(0.05f, -0.02f, 3f);
    private static readonly SeatAdjustment SeatB = new(-0.10f, 0.04f, -1.5f);

    public static void Verify()
    {
        RoundTripAndUnknownVehicle();
        Bounds();
        DefaultEntryRemoved();
        FileStates();
        UnknownFieldsKept();
        ProfileIndependence();
    }

    private static void WithDirectory(Action<string> test)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "vehicle-settings-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try { test(path); }
        finally { Directory.Delete(path, recursive: true); }
    }

    private static void RoundTripAndUnknownVehicle() => WithDirectory(dir =>
    {
        VehicleSettingsStore store = new(dir);
        VehicleSettingsLibrary library = new();
        library.Set("a", new() { InteriorFovDegrees = 37f, Seat = SeatA });
        library.Set("b", new() { InteriorFovDegrees = 62f, Seat = SeatB });
        store.Save(library);
        var loaded = new VehicleSettingsStore(dir).Load().Library ?? throw new InvalidOperationException("réglages absents");
        Require(loaded.Get("a") == library.Get("a") && loaded.Get("b") == library.Get("b") &&
            loaded.Get("a").InteriorFovDegrees == 37f && loaded.Get("b").Seat == SeatB,
            "FOV et siège de deux véhicules doivent survivre à l’aller-retour disque");
        Require(loaded.Get("inconnu") == new VehicleUserSettings() && loaded.Get("").IsDefault,
            "un véhicule inconnu ou un identifiant vide doit rendre les valeurs par défaut (49°, siège nul)");
    });

    private static void Bounds()
    {
        var low = new VehicleUserSettings { InteriorFovDegrees = 5f }.Normalized();
        var high = new VehicleUserSettings { InteriorFovDegrees = 150f }.Normalized();
        var nan = new VehicleUserSettings { InteriorFovDegrees = float.NaN }.Normalized();
        Require(low.InteriorFovDegrees == 10f && high.InteriorFovDegrees == 100f && nan.InteriorFovDegrees == 49f,
            "le FOV doit être borné à 10–100° et NaN remplacé par 49°");
        var seat = new VehicleUserSettings { Seat = new(5f, float.NaN, -99f) }.Normalized().Seat;
        Require(seat == new SeatAdjustment(0.20f, 0f, -10f), "le siège doit être borné à ±0,20 m / ±0,10 m / ±10° et NaN remplacé par 0");
        var up = new VehicleUserSettings { Seat = new(0f, 5f, 99f) }.Normalized().Seat;
        Require(up == new SeatAdjustment(0f, 0.10f, 10f), "hauteur ±0,10 m et tangage ±10°");
        Require(new VehicleUserSettings { ViewMotionPercent = 500f }.Normalized().ViewMotionPercent == 200f &&
            new VehicleUserSettings { ViewMotionPercent = -5f }.Normalized().ViewMotionPercent == 0f &&
            new VehicleUserSettings { ViewMotionPercent = float.NaN }.Normalized().ViewMotionPercent == 100f &&
            !new VehicleUserSettings { ViewMotionPercent = 0f }.IsDefault && new VehicleUserSettings { ViewMotionPercent = 100f }.IsDefault,
            "l’intensité des mouvements de vue doit être bornée à 0–200 %, 100 % par défaut (0 % est un réglage à conserver)");
        var mirrors = new VehicleUserSettings { MirrorLeft = new(40f, float.NaN), MirrorRight = new(-3f, -99f) }.Normalized();
        Require(mirrors.MirrorLeft == new MirrorAdjustment(15f, 0f) && mirrors.MirrorRight == new MirrorAdjustment(-3f, -15f) &&
            new VehicleUserSettings().IsDefault && !new VehicleUserSettings { MirrorRight = new(0f, 1f) }.IsDefault,
            "les rétroviseurs doivent être bornés à ±15°, NaN remplacé par 0, et un réglage non nul conservé");
        VehicleSettingsLibrary library = new();
        library.Set("a", new() { InteriorFovDegrees = 500f });
        Require(library.Get("a").InteriorFovDegrees == 100f, "Set doit normaliser");
    }

    private static void DefaultEntryRemoved() => WithDirectory(dir =>
    {
        VehicleSettingsStore store = new(dir);
        VehicleSettingsLibrary library = new();
        library.Set("a", new() { InteriorFovDegrees = 37f });
        library.Set("b", new() { Seat = SeatA });
        library.Set("a", new());
        Require(!library.Vehicles.ContainsKey("a") && library.Vehicles.ContainsKey("b"),
            "une entrée revenue aux valeurs par défaut doit être retirée");
        store.Save(library);
        var root = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, VehicleSettingsStore.FileName)))!.AsObject();
        Require(root["vehicles"]!.AsObject().ContainsKey("b") && !root["vehicles"]!.AsObject().ContainsKey("a"),
            "le fichier ne doit contenir que les voitures aux réglages non par défaut");
    });

    private static void FileStates() => WithDirectory(dir =>
    {
        VehicleSettingsStore store = new(dir);
        string file = Path.Combine(dir, VehicleSettingsStore.FileName);
        var missing = store.Load();
        Require(missing.Library is null && missing.Warning is null, "un fichier absent ne donne ni réglages ni avertissement");

        VehicleSettingsLibrary library = new();
        library.Set("a", new() { InteriorFovDegrees = 37f });
        store.Save(library);
        library.Set("a", new() { InteriorFovDegrees = 40f });
        store.Save(library); // the 37° file becomes the backup
        File.WriteAllText(file, "{ pas du json");
        var recovered = store.Load();
        Require(recovered.Library?.Get("a").InteriorFovDegrees == 37f && !string.IsNullOrEmpty(recovered.Warning),
            "un fichier corrompu doit revenir à la copie .bak avec un avertissement lisible");
        store.Save(recovered.Library!);
        Require(store.Load().Library?.Get("a").InteriorFovDegrees == 37f && store.Load().Warning is null,
            "réécrire après une récupération doit réparer le fichier principal");

        File.WriteAllText(file, "{ \"version\": 99, \"vehicles\": { \"a\": { \"interiorFovDegrees\": 20 } } }");
        string newer = File.ReadAllText(file);
        bool refused = false;
        try { store.Save(library); }
        catch (InvalidDataException) { refused = true; }
        Require(refused && File.ReadAllText(file) == newer, "un fichier de version plus récente ne doit pas être écrasé");
    });

    private static void UnknownFieldsKept() => WithDirectory(dir =>
    {
        string file = Path.Combine(dir, VehicleSettingsStore.FileName);
        File.WriteAllText(file, """
            { "version": 1, "futureRoot": 7,
              "vehicles": { "a": { "interiorFovDegrees": 37, "brakeBias": 0.58 }, "b": { "seat": { "forwardMeters": 0.05, "upMeters": 0, "pitchDegrees": 0 } } } }
            """);
        VehicleSettingsStore store = new(dir);
        var library = store.Load().Library ?? throw new InvalidOperationException("réglages absents");
        Require(library.Get("b").InteriorFovDegrees == 49f && library.Get("a").Seat.IsZero,
            "un champ absent du JSON doit prendre sa valeur par défaut");
        library.Set("a", library.Get("a") with { InteriorFovDegrees = 40f });
        store.Save(library);
        var root = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        Require(root["futureRoot"]?.GetValue<int>() == 7 &&
            root["vehicles"]!["a"]!["brakeBias"]?.GetValue<double>() == 0.58 &&
            root["vehicles"]!["a"]!["interiorFovDegrees"]!.GetValue<double>() == 40,
            "les champs inconnus doivent être conservés à la réécriture");
    });

    private static void ProfileIndependence()
    {
        VehicleSettingsLibrary library = new();
        library.Set("a", new() { InteriorFovDegrees = 37f, Seat = SeatA });
        ControlProfile first = ControlDefaults.Hardware("Un"), second = ControlDefaults.Hardware("Deux");
        ProfileLibrary profiles = new() { ActiveProfileId = first.Id, Profiles = [first, second] };
        profiles.ActiveProfileId = second.Id;
        Require(profiles.ActiveProfile.Id == second.Id && library.Get("a").InteriorFovDegrees == 37f && library.Get("a").Seat == SeatA,
            "changer de profil de commandes ne doit modifier ni le FOV ni le siège");
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }
}
