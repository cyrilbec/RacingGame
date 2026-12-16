
namespace RacingGame.Controls.Tests;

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
        MirrorModes();
        ProfileIndependence();
    }

    private static void WithDirectory(Action<string> test)
    {
        string path = Path.Combine(AppContext.BaseDirectory, HeadlessEnvironment.UniqueName("vehicle-settings-test-"));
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
        library.Set("c", new() { HoodFovDegrees = 65f });
        store.Save(library);
        var loaded = new VehicleSettingsStore(dir).Load().Library ?? throw new InvalidOperationException("réglages absents");
        Require(loaded.Get("a") == library.Get("a") && loaded.Get("b") == library.Get("b") &&
            loaded.Get("a").InteriorFovDegrees == 37f && loaded.Get("b").Seat == SeatB,
            "FOV et siège de deux véhicules doivent survivre à l’aller-retour disque");
        // FOV capot : une valeur réglée survit au redémarrage ; sans valeur stockée, null (défaut du manifeste).
        Require(loaded.Get("c").HoodFovDegrees == 65f && loaded.Get("a").HoodFovDegrees is null,
            "FOV capot réglé doit survivre au disque ; sans valeur, null");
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
        // FOV capot : null = défaut du manifeste (aucune valeur forcée) ; bornes 10–100° ; NaN ramené à null.
        Require(new VehicleUserSettings().Normalized().HoodFovDegrees is null && new VehicleUserSettings().IsDefault,
            "FOV capot absent : null, réglage par défaut");
        Require(new VehicleUserSettings { HoodFovDegrees = 5f }.Normalized().HoodFovDegrees == 10f
            && new VehicleUserSettings { HoodFovDegrees = 150f }.Normalized().HoodFovDegrees == 100f
            && new VehicleUserSettings { HoodFovDegrees = float.NaN }.Normalized().HoodFovDegrees is null
            && new VehicleUserSettings { HoodFovDegrees = 60f }.Normalized().HoodFovDegrees == 60f,
            "FOV capot : bornes 10–100°, NaN ramené à null");
        Require(!new VehicleUserSettings { HoodFovDegrees = 60f }.IsDefault, "FOV capot réglé : réglage non par défaut");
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

    private static bool Custom(VehicleUserSettings s, MirrorId id) =>
        (id == MirrorId.Left ? s.MirrorLeftCustom : id == MirrorId.Right ? s.MirrorRightCustom : s.MirrorCenterCustom) == true;

    private static void MirrorModes() => WithDirectory(dir =>
    {
        var fresh = new VehicleUserSettings().Normalized();
        Require(!Custom(fresh, MirrorId.Left) && !Custom(fresh, MirrorId.Right) && !Custom(fresh, MirrorId.Center) &&
            fresh.MirrorCenter.IsZero && fresh.IsDefault, "les trois rétroviseurs doivent être « Par défaut » à zéro par défaut");

        var bounded = new VehicleUserSettings { MirrorCenter = new(40f, float.NaN), MirrorCenterCustom = true }.Normalized();
        Require(bounded.MirrorCenter == new MirrorAdjustment(15f, 0f) && Custom(bounded, MirrorId.Center),
            "le réglage du rétroviseur central doit être borné à ±15° et NaN remplacé par 0");

        // Default mode keeps the stored turn, and returning to the set mode brings it back.
        var set = new VehicleUserSettings { MirrorLeft = new(4f, -2.5f), MirrorLeftCustom = true, MirrorCenter = new(1f, 2f), MirrorCenterCustom = true }.Normalized();
        var off = (set with { MirrorLeftCustom = false, MirrorCenterCustom = false }).Normalized();
        var back = (off with { MirrorLeftCustom = true, MirrorCenterCustom = true }).Normalized();
        Require(!Custom(off, MirrorId.Left) && off.MirrorLeft == new MirrorAdjustment(4f, -2.5f) && off.MirrorCenter == new MirrorAdjustment(1f, 2f) &&
            !off.IsDefault && back == set, "repasser en « Par défaut » doit conserver les valeurs, et « Réglé » les rétablir");

        // Serialization round trip, with a mirror left in default mode while keeping its values.
        VehicleSettingsStore store = new(dir);
        VehicleSettingsLibrary library = new();
        library.Set("a", off with { MirrorRight = new(-3f, 1f), MirrorRightCustom = true });
        store.Save(library);
        var loaded = new VehicleSettingsStore(dir).Load().Library!.Get("a");
        Require(loaded == library.Get("a") && !Custom(loaded, MirrorId.Left) && loaded.MirrorLeft == new MirrorAdjustment(4f, -2.5f) &&
            Custom(loaded, MirrorId.Right) && loaded.MirrorCenter == new MirrorAdjustment(1f, 2f),
            "modes et valeurs des rétroviseurs doivent survivre à l’aller-retour disque");

        // Reset: default mode and zero turns, entry removed.
        library.Set("a", loaded with
        {
            MirrorLeft = default, MirrorRight = default, MirrorCenter = default,
            MirrorLeftCustom = false, MirrorRightCustom = false, MirrorCenterCustom = false
        });
        Require(!library.Vehicles.ContainsKey("a"), "la remise à zéro des rétroviseurs doit ramener l’entrée aux valeurs par défaut");

        // Files written before the modes existed.
        File.WriteAllText(Path.Combine(dir, VehicleSettingsStore.FileName), """
            { "version": 1, "vehicles": {
              "vieux": { "mirrorLeft": { "yawDegrees": 3, "pitchDegrees": 0 }, "mirrorRight": { "yawDegrees": 0, "pitchDegrees": 0 } },
              "sans": { "interiorFovDegrees": 37 } } }
            """);
        var old = new VehicleSettingsStore(dir).Load().Library!;
        Require(Custom(old.Get("vieux"), MirrorId.Left) && old.Get("vieux").MirrorLeft == new MirrorAdjustment(3f, 0f) &&
            !Custom(old.Get("vieux"), MirrorId.Right) && !Custom(old.Get("vieux"), MirrorId.Center),
            "un ancien fichier avec un rétroviseur non nul doit le lire en « Réglé »");
        Require(!Custom(old.Get("sans"), MirrorId.Left) && !Custom(old.Get("sans"), MirrorId.Right) && !Custom(old.Get("sans"), MirrorId.Center),
            "un ancien fichier sans les champs doit se charger en « Par défaut »");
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
