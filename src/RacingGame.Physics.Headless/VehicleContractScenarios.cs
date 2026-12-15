using System.Numerics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Vehicle contract: checks every vehicle package with generic thresholds (no figure specific to one car), and reports
/// which features a package provides (<c>--check-vehicle</c>).
/// </summary>
internal static partial class VehicleContractScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;

    /// <summary>Node names the game looks for in <c>model.tscn</c> (see <c>vehicles/README.md</c>).</summary>
    private static readonly string[] ModelMarkers =
    [
        "DriverEye", "SteeringWheel", "WiperPivot", "Keychain", "Exhaust", "HeadlightLeft", "HeadlightRight",
        "BrakeLightLeft", "BrakeLightRight", "WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"
    ];

    [GeneratedRegex(@"\[node name=""(\w+)""")]
    private static partial Regex NodeName();

    /// <summary>Package folders (those holding a <c>vehicle.json</c>) of a packages directory, sorted by name.</summary>
    public static string[] PackageFolders(string packagesDirectory) => Directory.Exists(packagesDirectory)
        ? Directory.GetDirectories(packagesDirectory).Where(folder => File.Exists(Path.Combine(folder, "vehicle.json")))
            .Order(StringComparer.Ordinal).ToArray()
        : [];

    /// <summary>Runs the contract on every package folder; throws one error listing all the failing vehicles.</summary>
    public static void Verify(string packagesDirectory)
    {
        string[] folders = PackageFolders(packagesDirectory);
        Require(folders.Length > 0, $"aucun package de véhicule sous {packagesDirectory}");
        List<string> failures = [];
        foreach (string folder in folders)
        {
            try { VerifyPackage(folder); }
            catch (Exception exception) when (exception is InvalidOperationException or InvalidDataException or IOException or System.Text.Json.JsonException or ArgumentException)
            {
                failures.Add($"{Path.GetFileName(folder)} : {exception.Message}");
            }
        }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join(" ; ", failures));
    }

    /// <summary>Checks that the IndyCar package loads metric wheel geometry consistently with its imported model.</summary>
    public static void VerifyIndyCarGeometry(string packagesDirectory)
    {
        string folder = Path.Combine(packagesDirectory, "indycar_2026_road");
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(Path.Combine(folder, "vehicle.json"));
        VehicleSpecs specs = package.Physics.ToVehicleSpecs();
        VerifyDoorMirrorGlasses(Path.Combine(folder, "assets", "model.glb"), package.Visual.Nodes?.SideMirrors);
        float importedRear = package.Visual.ImportedWheelRadiusMeters;
        float importedFront = package.Visual.ResolveImportedFrontWheelRadiusMeters();
        Require(MathF.Abs(importedRear - specs.WheelRadiusMeters) <= specs.WheelRadiusMeters * .05f,
            "rayon arrière GLB/physique incohérent (mètres ou échelle importée)");
        Require(MathF.Abs(importedFront - specs.FrontWheelRadiusMeters) <= specs.FrontWheelRadiusMeters * .05f,
            "rayon avant GLB/physique incohérent (mètres ou échelle importée)");
        Require(specs.WheelbaseMeters > 2f * MathF.Max(specs.WheelRadiusMeters, specs.FrontWheelRadiusMeters),
            "empattement incohérent avec le diamètre des roues");
        Require(specs.FrontTrackMeters > 2f * specs.FrontWheelRadiusMeters &&
                specs.RearTrackMeters > 2f * specs.WheelRadiusMeters,
            "voies incohérentes avec le diamètre des roues");
        PhysicsTelemetry telemetry = CalibrationScenarios.Create(specs).ReadTelemetry();
        Require(telemetry.FrontLeft.CamberAngleRadians < 0f && telemetry.FrontRight.CamberAngleRadians < 0f,
            "Les deux roues avant de l’IndyCar Road doivent être inclinées vers l’intérieur au repos.");
        Console.WriteLine($"  géométrie IndyCar : empattement {specs.WheelbaseMeters:F3} m, voies {specs.FrontTrackMeters:F3}/{specs.RearTrackMeters:F3} m, rayons {specs.FrontWheelRadiusMeters:F3}/{specs.WheelRadiusMeters:F3} m");
    }

    public static void VerifyIndyCarTires(string packagesDirectory)
    {
        string manifest = Path.Combine(packagesDirectory, "indycar_2026_road", "vehicle.json");
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(manifest).Physics;
        VehicleSpecs primary = configuration.ToVehicleSpecs();
        VehicleSpecs alternate = configuration.ToVehicleSpecs(tireCompound: "alternate");
        VehicleSpecs rain = configuration.ToVehicleSpecs(tireCompound: "wet");
        Require(primary.TireCompoundName == "slick", "Le Firestone primaire doit être la monte par défaut.");

        foreach (bool front in new[] { true, false })
        {
            TireLimitResult dryPrimary = HandlingBench.TireLimit(primary, front);
            TireLimitResult dryAlternate = HandlingBench.TireLimit(alternate, front);
            TireLimitResult wetPrimary = HandlingBench.TireLimit(primary, front, SurfaceType.TarmacWet);
            TireLimitResult wetRain = HandlingBench.TireLimit(rain, front, SurfaceType.TarmacWet);
            float primaryDryPeak = dryPrimary.FyNewtons.Max(MathF.Abs);
            float alternateDryPeak = dryAlternate.FyNewtons.Max(MathF.Abs);
            float primaryWetPeak = wetPrimary.FyNewtons.Max(MathF.Abs);
            float rainWetPeak = wetRain.FyNewtons.Max(MathF.Abs);
            Require(alternateDryPeak > primaryDryPeak && primaryDryPeak > 0f, "Le Firestone alterné doit dépasser le primaire au sec.");
            Require(rainWetPeak > primaryWetPeak && primaryWetPeak > 0f, "Le Firestone pluie doit dépasser le primaire sur asphalte mouillé.");
            Require(alternate.GetTireModel(front).WearRate > primary.GetTireModel(front).WearRate, "Le Firestone alterné doit s'user plus vite que le primaire.");
            string axle = front ? "AV" : "AR";
            Console.WriteLine(FormattableString.Invariant($"  Firestone {axle} : pic Fy primaire/alterné sec {primaryDryPeak:F0}/{alternateDryPeak:F0} N ; primaire/pluie mouillé {primaryWetPeak:F0}/{rainWetPeak:F0} N"));
        }

        const float waterDepthMeters = 0.0005f, speedKph = 150f;
        ThresholdBraking slickBraking = WetCalibrationBench.BrakingAtThreshold(primary, waterDepthMeters, speedKph);
        ThresholdBraking rainBraking = WetCalibrationBench.BrakingAtThreshold(rain, waterDepthMeters, speedKph);
        Console.WriteLine(FormattableString.Invariant($"  Freinage au seuil à {speedKph:F0} km/h sous {waterDepthMeters * 1000f:F1} mm : primaire {slickBraking.DecelG:F2} g, pluie {rainBraking.DecelG:F2} g"));
        // Slick NaN : il bloque dès 20 % de pédale (seuil introuvable), donc il freine moins bien que le pneu pluie.
        Require(rainBraking.DecelG > 0f && (float.IsNaN(slickBraking.DecelG) || rainBraking.DecelG > slickBraking.DecelG),
            "Sous eau imposée, le pneu pluie doit améliorer le freinage au seuil.");
    }

    private static void VerifyPackage(string folder)
    {
        string id = Path.GetFileName(folder);
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(Path.Combine(folder, "vehicle.json"));
        VehicleSpecs specs = package.Physics.ToVehicleSpecs();
        VerifyOptionalSections(folder, package);

        // 2. Idle on flat asphalt: finite, resting.
        Trial idle = new(specs);
        float heightAt5 = 0f;
        for (int i = 1; i <= 10 * Hz; i++)
        {
            idle.Step(new DriverInputs { RequestedGear = 0 });
            if (i == 5 * Hz) heightAt5 = idle.Position.Z;
        }
        Require(idle.AllFinite, $"{id} : valeur non finie au ralenti");
        Require(idle.Speed < .1f, $"{id} : au ralenti la voiture bouge ({idle.Speed:F3} m/s)");
        Require(MathF.Abs(idle.Position.Z - heightAt5) < .005f,
            $"{id} : la hauteur dérive au ralenti ({(idle.Position.Z - heightAt5) * 1000f:F1} mm entre 5 et 10 s)");

        // 3. Full throttle in first gear for 5 s: accelerates, stays under the red zone + 5 %.
        Trial launch = new(specs);
        float peakRpm = 0f;
        // Voiture du mode nouveau sans antipatinage (Cup, plan 109) : à gaz pleins en 1re la roue patine à 0,4 à 0,5, l'arrière perd tout effort latéral et la voiture part en tête-à-queue
        // (vitesse avant de -3 m/s après 5 s) ; consigne ouverte à 60 % pour ces voitures, sous la limite d'adhérence de l'essieu moteur.
        // Turbo à wastegate (IndyCar) : sous le régime de suralimentation, avec les pertes du moteur, il n'a pas de quoi patiner et s'engorge à 60 % : gaz pleins.
        float launchThrottle = specs.PhysicsModel is not null && specs.TractionControl is null && specs.Wastegate is null ? .6f : 1f;
        for (int i = 0; i < 5 * Hz; i++)
        {
            launch.Step(new DriverInputs { RequestedGear = 1, Throttle = launchThrottle });
            peakRpm = MathF.Max(peakRpm, launch.Frame.State.EngineRpm);
        }
        Require(launch.AllFinite, $"{id} : valeur non finie en accélération");
        Require(launch.ForwardSpeed > 5f, $"{id} : plein gaz en 1re, seulement {launch.ForwardSpeed:F1} m/s après 5 s (> 5 attendu)");
        Require(peakRpm <= specs.EngineRedlineRpm * 1.05f,
            $"{id} : régime {peakRpm:F0} tr/min au-delà de la zone rouge + 5 % ({specs.EngineRedlineRpm * 1.05f:F0})");

        // 4. Braking from 30 m/s: full stop within 10 s.
        Trial braking = new(specs);
        braking.Accelerate(30f);
        for (int i = 0; i < 10 * Hz && braking.Speed > .2f; i++)
            braking.Step(new DriverInputs { RequestedGear = braking.Frame.State.Gear, Brake = 1f });
        Require(braking.AllFinite && braking.Speed <= .2f,
            $"{id} : freinage depuis 30 m/s, encore {braking.Speed:F1} m/s après 10 s");

        // 5 and 6. Steering left at 15 m/s: yaw rate of the expected sign; FFB torque finite and bounded all along.
        Trial turn = new(specs);
        turn.Accelerate(15f);
        float maxTorque = turn.MaxTorque, yawSum = 0f;
        int samples = 0;
        for (int i = 0; i < 3 * Hz; i++)
        {
            DriverInputs hold = BumpScenarios.Drive(turn.ForwardSpeed, 15f);
            hold.SteeringWheelAngleRad = .05f * specs.SteeringRatio;
            turn.Step(hold);
            if (i >= 2 * Hz) { yawSum += turn.Frame.State.AngularVelocityRadPerSec.Z; samples++; }
        }
        float yaw = yawSum / samples;
        Require(turn.AllFinite && yaw > .02f, $"{id} : volant à gauche, vitesse de lacet {yaw:F3} rad/s (positive attendue)");
        float torque = MathF.Max(MathF.Max(maxTorque, turn.MaxTorque), MathF.Max(MathF.Max(idle.MaxTorque, launch.MaxTorque), braking.MaxTorque));
        Require(torque < 500f, $"{id} : couple FFB hors bornes ({torque:F1} N·m)");
        Console.WriteLine($"  contrat {id} : 1re {launch.ForwardSpeed:F1} m/s en 5 s ({peakRpm:F0} tr/min max), arrêt depuis 30 m/s, lacet {yaw:F2} rad/s, couple FFB max {torque:F1} N·m");
    }

    /// <summary>Validates the optional sections that exist: dashboard screens, LEDs, cockpit, cabin vibration, Studio bank files.</summary>
    private static void VerifyOptionalSections(string folder, VehiclePackageDefinition package)
    {
        // LoadPackage already validated displays, cockpit (inside Physics) and audio; build the LED engine to check the node map.
        if (package.DashboardLights is { } lights) _ = new RacingGame.Host.Presentation.DashboardLightsEngine(RacingGame.Host.Presentation.DashboardLightsConversion.From(lights)!);
        if (package.Audio is { } audio)
        {
            AudioProfile profile = AudioProfile.FromVehicle(audio);
            if (audio.CabinVibration is { ValueKind: System.Text.Json.JsonValueKind.Object } section &&
                !(section.TryGetProperty("enabled", out System.Text.Json.JsonElement enabled) && enabled.ValueKind == System.Text.Json.JsonValueKind.False))
                Require(profile.CabinVibration is not null, "audio.cabinVibration ne se charge pas");
            foreach (string file in (audio.Bank is { } bank ? [bank] : Array.Empty<string>()).Concat(audio.StudioMasterBanks ?? []))
                Require(File.Exists(Path.Combine(folder, file)), $"fichier audio introuvable : {file}");
        }
    }

    /// <summary>Both door mirrors are declared and each one names a mesh node of the imported GLB (paths start at <c>Asset</c>).</summary>
    private static void VerifyDoorMirrorGlasses(string glb, IReadOnlyList<string>? sideMirrors)
    {
        Require(sideMirrors is { Count: 2 }, "visual.nodes.sideMirrors doit déclarer les deux rétroviseurs");
        using BinaryReader reader = new(File.OpenRead(glb));
        reader.BaseStream.Position = 12;
        int length = reader.ReadInt32();
        reader.BaseStream.Position += 4;
        JsonNode document = JsonNode.Parse(reader.ReadBytes(length))!;
        JsonArray nodes = document["nodes"]!.AsArray();
        foreach (string path in sideMirrors!)
        {
            string[] names = path.Split('/');
            IEnumerable<int> level = document["scenes"]![0]!["nodes"]!.AsArray().Select(index => index!.GetValue<int>());
            JsonNode? found = null;
            foreach (string name in names.Skip(1))
            {
                found = level.Select(index => nodes[index]!).FirstOrDefault(node => node["name"]?.GetValue<string>() == name);
                level = found?["children"]?.AsArray().Select(index => index!.GetValue<int>()) ?? [];
            }
            Require(names[0] == "Asset" && found?["mesh"] is not null, $"glace de rétroviseur introuvable dans le GLB : {path}");
        }
    }

    /// <summary>
    /// <c>--check-vehicle</c>: prints the package validation and the features present or absent. Returns 0 when the package loads and validates.
    /// </summary>
    public static int Check(string packagesDirectory, string id)
    {
        string folder = Path.Combine(packagesDirectory, id);
        string manifest = Path.Combine(folder, "vehicle.json");
        if (!File.Exists(manifest))
        {
            Console.Error.WriteLine($"FAIL  {id} : {manifest} introuvable.");
            return 1;
        }

        VehiclePackageDefinition package;
        try
        {
            package = VehicleConfigLoader.LoadPackage(manifest);
            _ = package.Physics.ToVehicleSpecs();
            VerifyOptionalSections(folder, package);
        }
        catch (Exception exception) when (exception is InvalidOperationException or InvalidDataException or IOException or System.Text.Json.JsonException or ArgumentException)
        {
            Console.WriteLine($"FAIL  {id} : package invalide : {exception.Message}");
            return 1;
        }

        Console.WriteLine($"PASS  {id} ({package.DisplayName}) : manifeste valide");
        Console.WriteLine("Données (vehicle.json) :");
        Feature("carte aérodynamique", package.Physics.Aerodynamics?.AeroMap is not null);
        Feature("cockpit (aides, répartition, cartographies)", package.Physics.Cockpit is not null);
        Feature("écran de tableau de bord", package.DashboardDisplay is not null);
        Feature("afficheur de chrono", package.LapTimerDisplay is not null);
        Feature("LED du tableau de bord", package.DashboardLights is not null);
        Feature("banque FMOD Studio", package.Audio?.Bank is not null);
        Feature("vibrations des vibreurs", package.Audio?.CabinVibration is { ValueKind: System.Text.Json.JsonValueKind.Object });
        Feature("porte-clés (visual.keychain)", package.Visual.KeychainEnabled);
        Feature("essuie-glaces (visual.wipers) : " + (package.Visual.Wipers?.Blades.Count ?? 0) + " balai(s)", package.Visual.Wipers is not null);

        Console.WriteLine("Nœuds du modèle (visual.nodes) :");
        VehicleVisualNodes? declared = package.Visual.Nodes;
        Feature("harnais : " + (declared?.Harness ?? "—"), declared?.Harness is not null);
        Feature("filet de vitre : " + (declared?.WindowNet ?? "—"), declared?.WindowNet is not null);
        Feature("rétroviseur central : " + (declared?.CenterMirror ?? "—"), declared?.CenterMirror is not null);
        Feature("pare-brise : " + (declared?.Windshield ?? "—"), declared?.Windshield is not null);
        Feature("rétroviseurs latéraux : " + (declared?.SideMirrors is { Count: > 0 } sides ? string.Join(", ", sides) : "—"), declared?.SideMirrors is { Count: > 0 });
        Feature("peluche : " + (package.Visual.Keychain?.Model ?? "—"), package.Visual.KeychainEnabled);

        Console.WriteLine("Modèle (" + package.Visual.Scene + ") :");
        string scene = Path.Combine(folder, package.Visual.Scene);
        if (!File.Exists(scene))
        {
            Console.WriteLine($"  absent  fichier de scène introuvable : {package.Visual.Scene}");
            return 0;
        }

        HashSet<string> nodes = NodeName().Matches(File.ReadAllText(scene)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        foreach (string marker in ModelMarkers) Feature(marker, nodes.Contains(marker));
        return 0;
    }

    /// <summary><c>visual.centerMirrorMode</c>: "mirror" by default, "camera" is read, any other value is rejected, the reference vehicle declares "mirror".</summary>
    public static void CenterMirrorMode(string manifestPath, string expected = "mirror")
    {
        string text = File.ReadAllText(manifestPath);
        VehicleVisualConfiguration porsche = LoadText(text).Visual;
        Require(porsche.CenterMirrorMode == expected && porsche.CenterMirrorIsCamera == (expected == "camera"), $"le véhicule doit déclarer visual.centerMirrorMode = \"{expected}\"");
        Require(JsonNode.Parse(text)!["visual"]!["centerMirrorMode"]?.GetValue<string>() == expected, $"le vehicle.json doit contenir explicitement \"{expected}\"");

        JsonNode absent = JsonNode.Parse(text)!;
        absent["visual"]!.AsObject().Remove("centerMirrorMode");
        VehicleVisualConfiguration byDefault = LoadText(absent.ToJsonString()).Visual;
        Require(byDefault.CenterMirrorMode == "mirror" && !byDefault.CenterMirrorIsCamera, "sans visual.centerMirrorMode, le rétroviseur central est un vrai miroir");

        JsonNode camera = JsonNode.Parse(text)!;
        camera["visual"]!["centerMirrorMode"] = "camera";
        VehicleVisualConfiguration screen = LoadText(camera.ToJsonString()).Visual;
        Require(screen.CenterMirrorMode == "camera" && screen.CenterMirrorIsCamera, "\"camera\" doit être lu comme un écran de caméra de recul");

        foreach (string bad in new[] { "", "Mirror", "screen", "mirrors", "camera " })
        {
            JsonNode invalid = JsonNode.Parse(text)!;
            invalid["visual"]!["centerMirrorMode"] = bad;
            try
            {
                LoadText(invalid.ToJsonString());
            }
            catch (InvalidDataException exception)
            {
                Require(exception.Message.Contains("visual.centerMirrorMode"), $"message d’erreur peu clair pour \"{bad}\" : {exception.Message}");
                continue;
            }
            throw new InvalidOperationException($"visual.centerMirrorMode = \"{bad}\" doit être rejeté");
        }
    }

    /// <summary><c>visual.cabinLighting</c>: values read, defaults when partial, absent section = no probe, invalid values rejected.</summary>
    public static void CabinLighting(string manifestPath)
    {
        string text = File.ReadAllText(manifestPath);
        VehicleCabinLightingConfiguration cabin = LoadText(text).Visual.CabinLighting
            ?? throw new InvalidOperationException("la Porsche doit déclarer visual.cabinLighting");
        Require(cabin.Enabled && cabin.Size[0] > 0.3f && cabin.Size[2] > 0.3f && cabin.Center.Length == 3, "boîte de la Porsche incohérente");
        Require(cabin.AmbientEnergy is >= 0f and <= 4f && cabin.ReflectionIntensity is >= 0f and <= 2f, "énergie ou intensité hors bornes");
        (float r, float g, float b) = cabin.AmbientRgb();
        Require(Math.Abs(r - 0x8A / 255f) < 1e-4f && Math.Abs(g - 0x8E / 255f) < 1e-4f && Math.Abs(b - 0x96 / 255f) < 1e-4f, "ambientColor mal convertie");

        JsonNode absent = JsonNode.Parse(text)!;
        absent["visual"]!.AsObject().Remove("cabinLighting");
        Require(LoadText(absent.ToJsonString()).Visual.CabinLighting is null, "sans visual.cabinLighting, il ne doit pas y avoir de sonde");

        JsonNode partial = JsonNode.Parse(text)!;
        partial["visual"]!["cabinLighting"] = new JsonObject();
        VehicleCabinLightingConfiguration defaults = LoadText(partial.ToJsonString()).Visual.CabinLighting!;
        Require(defaults.Enabled && defaults.Size.SequenceEqual(new[] { 1.4f, 1.1f, 1.8f }) && defaults.Center.SequenceEqual(new[] { 0f, 0f, -.2f })
            && defaults.AmbientColor == "#303236" && defaults.AmbientEnergy == .45f && defaults.ReflectionIntensity == .35f, "défauts de visual.cabinLighting");

        foreach ((string field, JsonNode? bad) in new (string, JsonNode?)[]
                 {
                     ("sizeMeters", new JsonArray(1, 1)), ("sizeMeters", new JsonArray(1, 0.1, 1)), ("sizeMeters", new JsonArray(1, 1, 9)),
                     ("centerFromEyeMeters", new JsonArray(0, 0)), ("centerFromEyeMeters", new JsonArray(0, 5, 0)),
                     ("ambientColor", "red"), ("ambientColor", "#12345"), ("ambientColor", "#GG0000"),
                     ("ambientEnergy", -1), ("ambientEnergy", 9), ("reflectionIntensity", -0.1), ("reflectionIntensity", 3)
                 })
        {
            JsonNode invalid = JsonNode.Parse(text)!;
            invalid["visual"]!["cabinLighting"]![field] = bad;
            try
            {
                LoadText(invalid.ToJsonString());
            }
            catch (InvalidDataException exception)
            {
                Require(exception.Message.Contains("visual.cabinLighting"), $"message d’erreur peu clair pour {field} : {exception.Message}");
                continue;
            }
            throw new InvalidOperationException($"visual.cabinLighting.{field} = {bad} doit être rejeté");
        }

        JsonNode disabled = JsonNode.Parse(text)!;
        disabled["visual"]!["cabinLighting"]!["enabled"] = false;
        Require(LoadText(disabled.ToJsonString()).Visual.CabinLighting is { Enabled: false }, "enabled: false doit être lu");
    }

    /// <summary>The <c>visual.hoodCamera</c> block used as the reference case.</summary>
    private const string HoodCameraBlock = """
        {
          "pitchDownDegrees": 6, "fovDegrees": 72,
          "mount": { "pitchHz": 18, "rollHz": 22, "heaveHz": 30, "damping": 0.08, "armMeters": 0.12, "maxAngleDegrees": 2, "maxHeaveMeters": 0.02 }
        }
        """;

    /// <summary><c>visual.hoodCamera</c>: the full contract block is read with its values, a partial block takes the defaults, a missing mount is null,
    /// absent block is null, out-of-bounds values are rejected with their field name.</summary>
    public static void HoodCamera(string manifestPath)
    {
        string text = File.ReadAllText(manifestPath);
        // Les manifestes du dépôt portent le bloc : le cas « absent » le retire.
        JsonNode absent = JsonNode.Parse(text)!;
        absent["visual"]!.AsObject().Remove("hoodCamera");
        Require(LoadText(absent.ToJsonString()).Visual.ResolveHoodCamera() is null, "sans visual.hoodCamera, pas de bloc capot");

        JsonObject FullBlock() => JsonNode.Parse(HoodCameraBlock)!.AsObject();

        JsonNode full = JsonNode.Parse(text)!;
        full["visual"]!["hoodCamera"] = FullBlock();
        VehicleHoodCameraConfiguration hood = LoadText(full.ToJsonString()).Visual.ResolveHoodCamera()
            ?? throw new InvalidOperationException("le bloc complet de visual.hoodCamera doit être lu");
        Require(hood.PitchDownDegrees == 6f && hood.FovDegrees == 72f, "pitchDownDegrees ou fovDegrees du contrat mal lus");
        HoodMountSettings mount = hood.Mount ?? throw new InvalidOperationException("visual.hoodCamera.mount doit être lu");
        Require(mount.PitchHz == 18f && mount.RollHz == 22f && mount.HeaveHz == 30f && mount.Damping == .08f && mount.ArmMeters == .12f
            && mount.MaxAngleDegrees == 2f && mount.MaxHeaveMeters == .02f, "valeurs du mount du contrat mal lues");

        JsonNode partial = JsonNode.Parse(text)!;
        partial["visual"]!["hoodCamera"] = new JsonObject { ["mount"] = new JsonObject { ["pitchHz"] = 40 } };
        VehicleHoodCameraConfiguration defaults = LoadText(partial.ToJsonString()).Visual.ResolveHoodCamera()!;
        Require(defaults.PitchDownDegrees == 6f && defaults.FovDegrees == 72f && defaults.Mount is { PitchHz: 40f, RollHz: 22f, HeaveHz: 30f, Damping: .08f, ArmMeters: .12f, MaxAngleDegrees: 2f, MaxHeaveMeters: .02f },
            "défauts de visual.hoodCamera (mount partiel)");

        JsonNode noMount = JsonNode.Parse(text)!;
        JsonObject withoutMount = FullBlock();
        withoutMount.Remove("mount");
        noMount["visual"]!["hoodCamera"] = withoutMount;
        Require(LoadText(noMount.ToJsonString()).Visual.ResolveHoodCamera() is { Mount: null, PitchDownDegrees: 6f }, "sans mount : cadrage seul, pas de vibration");

        foreach ((string field, string key, double bad) in new[]
                 {
                     ("mount.pitchHz", "pitchHz", 200d), ("pitchDownDegrees", "pitchDownDegrees", 25d),
                     ("fovDegrees", "fovDegrees", 5d), ("mount.damping", "damping", 0d)
                 })
        {
            JsonObject block = FullBlock();
            JsonObject target = field.StartsWith("mount.", StringComparison.Ordinal) ? block["mount"]!.AsObject() : block;
            target[key] = bad;
            JsonNode invalid = JsonNode.Parse(text)!;
            invalid["visual"]!["hoodCamera"] = block;
            try
            {
                LoadText(invalid.ToJsonString());
            }
            catch (InvalidDataException exception)
            {
                Require(exception.Message.Contains($"visual.hoodCamera.{field} must be within [", StringComparison.Ordinal),
                    $"message d’erreur peu clair pour {field} : {exception.Message}");
                continue;
            }
            throw new InvalidOperationException($"visual.hoodCamera.{field} = {bad} doit être rejeté");
        }
    }

    private static VehiclePackageDefinition LoadText(string json)
    {
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(json));
        return VehicleConfigLoader.LoadPackage(stream);
    }

    private static void Feature(string name, bool present) => Console.WriteLine($"  {(present ? "présent" : "absent ")}  {name}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FlatAsphalt : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt };
            return true;
        }
    }

    /// <summary>Solver on flat asphalt at the contract step (400 Hz), with finiteness and FFB torque tracking.</summary>
    private sealed class Trial
    {
        private readonly VehicleSimulator _solver;

        public Trial(VehicleSpecs specs)
        {
            _solver = new VehicleSimulator(new SimulationSetup(specs, new FlatAsphalt()));
            float sag = float.Lerp(specs.EstimateStaticRideHeight(false).RideHeightLossMeters,
                specs.EstimateStaticRideHeight(true).RideHeightLossMeters, specs.FrontWeightDistribution);
            VehicleSpawn spawn = new(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - sag), Quaternion.Identity);
            Frame = _solver.Reset(in spawn);
        }

        public VehicleFrame Frame { get; private set; }
        public bool AllFinite { get; private set; } = true;
        public float MaxTorque { get; private set; }
        public Vector3 Position => Frame.State.PositionMeters;
        public float Speed => Frame.State.LinearVelocityMps.Length();
        public float ForwardSpeed => Vector3.Transform(Frame.State.LinearVelocityMps, Quaternion.Inverse(Frame.State.Orientation)).X;

        public void Step(in DriverInputs command)
        {
            Frame = _solver.Step(Dt, in command);
            VehicleState state = Frame.State;
            float torque = Frame.ForceFeedback.GetValueOrDefault().SteeringWheelTorqueNm;
            AllFinite &= float.IsFinite(state.PositionMeters.LengthSquared()) && float.IsFinite(state.LinearVelocityMps.LengthSquared()) &&
                float.IsFinite(state.AngularVelocityRadPerSec.LengthSquared()) && float.IsFinite(state.EngineRpm) && float.IsFinite(torque);
            if (float.IsFinite(torque)) MaxTorque = MathF.Max(MaxTorque, MathF.Abs(torque));
        }

        /// <summary>Accelerates in a straight line to <paramref name="target"/> (at most 60 s).</summary>
        public void Accelerate(float target)
        {
            for (int i = 0; i < 60 * Hz && ForwardSpeed < target; i++)
                Step(BumpScenarios.Drive(ForwardSpeed, target + 3f));
            for (int i = 0; i < Hz; i++) Step(BumpScenarios.Drive(ForwardSpeed, target));
        }
    }
}
