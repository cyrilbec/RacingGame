using RacingGame.Harness;
using System.Numerics;
using System.Text.Json;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Pure FMOD Studio mapping (state to parameters and one-shots) and the Porsche manifest block; no FMOD involved.</summary>
internal static class StudioAudioScenarios
{
    /// <summary>Studio mapping on the vehicle's own profile; <paramref name="shared"/> adds the vehicle-independent checks (default parameters, all packages).</summary>
    public static void Verify(string porscheManifestPath, string expectedBank = "audio/lm_911_992_gt3r.bank", bool shared = true)
    {
        AudioProfile profile = ManifestProfile(porscheManifestPath);
        Bounds(profile);
        LimiterTriggers(profile);
        SingleGearTrigger(profile);
        SkidThreshold(profile);
        CameraSwitchChangesVariant(profile);
        Manifest(profile, expectedBank);
        if (!shared) return;
        PorscheLimiterWithinBankSamples(porscheManifestPath);
        ParametersFromManifest();
        VerifyPackages(Path.GetDirectoryName(Path.GetDirectoryName(porscheManifestPath)!)!);
    }

    /// <summary>Wheel at the reference load of the default profile, on a paved patch without water.</summary>
    private static AudioWheelState Wheel(float saturation, float slideSpeedMps = 0f, bool contact = true) =>
        new(true, contact, Vector3.Zero, saturation, slideSpeedMps, 3000f, SurfaceType.TarmacWet);

    private static AudioVehicleState Vehicle(float rpm = 5000f, float speedMps = 30f, bool limiter = false, AudioWheelState? wheel = null)
    {
        AudioWheelState w = wheel ?? Wheel(0f);
        return new(1, 1, true, true, true, rpm, 9250f, .7f, 0f, limiter, Vector3.Zero, new Vector3(speedMps, 0f, 0f), w, w, w, w);
    }

    private static ConditionedAudioState Conditioned(in AudioVehicleState v) => new AudioConditioner().Process(in v, .02f);

    private static StudioFrame Frame(StudioAudioMapper m, AudioVehicleState v, float interior = 0f, int steps = 1)
    {
        ConditionedAudioState c = Conditioned(in v);
        StudioFrame f = default;
        for (int i = 0; i < steps; i++) m.Update(in v, in c, interior, .016f, out f);
        return f;
    }

    private static void Bounds(AudioProfile profile)
    {
        StudioAudioMapper m = new(profile);
        StudioFrame f = Frame(m, Vehicle(rpm: 99999f, speedMps: 900f));
        Require(f.EngineRpmExt <= 20000f && f.EngineRpmInt <= 15000f, "rpms must stay within the bank bounds (20000 ext, 15000 int).");
        Require(f.TransmissionKmh <= 350f && f.WindKmh <= 500f, "drivetrain_speed and wind speed must stay within 0-350 and 0-500 km/h.");
        f = Frame(m, Vehicle(rpm: float.NaN, speedMps: float.PositiveInfinity));
        Require(f.EngineRpmExt == 0f && f.WindKmh == 0f, "Non-finite inputs must map to zero.");
        f = Frame(m, Vehicle(rpm: -500f, speedMps: 0f));
        Require(f.EngineRpmExt == 0f && f.EngineThrottle01 is >= 0f and <= 1f, "Negative rpm clamps to 0 and throttle stays in [0, 1].");
        f = Frame(m, Vehicle(speedMps: 50f));
        Require(MathF.Abs(f.WindKmh - 180f) < 1e-3f, "Wind speed is the vehicle speed in km/h.");
    }

    private static void LimiterTriggers(AudioProfile profile)
    {
        StudioAudioMapper m = new(profile);
        Require(!Frame(m, Vehicle(limiter: false)).Limiter, "No limiter event below the rev limiter.");
        Require(Frame(m, Vehicle(limiter: true)).Limiter, "The simulation limiter must trigger the limiter event.");
        AudioVehicleState stalled = Vehicle(limiter: true) with { EngineRunning = false };
        Require(!Frame(m, stalled).Limiter, "A stopped engine does not play the limiter.");
        StudioAudioMapper c = new(profile);
        float min = 1f, max = 0f;
        for (int i = 0; i < 120; i++)
        {
            StudioFrame lf = Frame(c, Vehicle(limiter: true));
            if (i > 20) { min = MathF.Min(min, lf.LimiterChop); max = MathF.Max(max, lf.LimiterChop); }
        }
        Require(min < .95f && max > .97f && min >= .8f && max <= 1f, "The limiter only flutters the engine volume within [0.8, 1] and never mutes it.");
        Require(Frame(c, Vehicle(limiter: false), steps: 60).LimiterChop > .99f, "The chop releases once the limiter stops.");
    }

    private static void SingleGearTrigger(AudioProfile profile)
    {
        StudioAudioMapper m = new(profile);
        Frame(m, Vehicle());
        AudioDiscreteEvent shift = new(1, 1, AudioEventKind.GearShift, 1f);
        Require(m.TryMap(in shift, out StudioOneShot a) && a.Role == StudioRole.GearExt, "A gear shift triggers exactly one exterior gear one-shot.");
        Require(!m.TryMap(new AudioDiscreteEvent(1, 2, AudioEventKind.Impact, 1f), out _), "Impacts have no Studio event.");
        StudioFrame inside = Frame(m, Vehicle(), 1f, 40);
        Require(m.TryMap(in shift, out StudioOneShot b) && b.Role == StudioRole.GearInt, "In the interior view the shift triggers the interior variant only.");
        Require(inside.Interior01 > .99f, "Interior fade must settle at 1.");
        m.TryMap(new AudioDiscreteEvent(1, 3, AudioEventKind.Backfire, 1f), out StudioOneShot bf);
        Require(bf.Role == StudioRole.BackfireInt && bf.Throttle01 is >= 0f and <= 1f, "Backfire follows the view and carries the throttle in [0, 1].");
    }

    private static void SkidThreshold(AudioProfile profile)
    {
        StudioAudioMapper m = new(profile);
        // Holding tyre: half its saturation, tread creeping at 3 m/s. Sliding tyre: three times its saturation at 10 m/s.
        StudioFrame f = Frame(m, Vehicle(wheel: Wheel(.5f, 3f)), steps: 20);
        Require(!f.SkidActive0 && !f.SkidActive3, "A tyre that holds must not start the skid loop.");
        AudioVehicleState sliding = Vehicle(wheel: Wheel(3f, 10f)) with { RearLeft = Wheel(.5f, 3f) };
        f = Frame(m, sliding, steps: 20);
        Require(f.SkidActive0 && f.SkidActive1 && f.Skid0 > .5f, "Front wheels sliding above the threshold start their skid loops.");
        Require(!f.SkidActive2 && f.SkidActive3, "Skid is per wheel: the gripping rear-left stays silent.");
        f = Frame(m, Vehicle(wheel: Wheel(3f, 10f, contact: false)), steps: 40);
        Require(!f.SkidActive0, "A wheel without contact must not skid.");
        f = Frame(m, Vehicle(speedMps: .1f, wheel: Wheel(3f, .1f)), steps: 40);
        Require(!f.SkidActive0, "A tread that barely moves over the road must not skid.");
    }

    private static void CameraSwitchChangesVariant(AudioProfile profile)
    {
        StudioAudioMapper m = new(profile);
        StudioFrame ext = Frame(m, Vehicle(), 0f, 30);
        Require(ext.VolumeExt > .99f && ext.VolumeInt < .01f, "Exterior view plays the exterior variants.");
        StudioFrame mid = Frame(m, Vehicle(), 1f, 2);
        Require(mid.VolumeInt > 0f && mid.VolumeExt > 0f && mid.Interior01 < 1f, "The switch crossfades; the loops are never restarted.");
        StudioFrame inside = Frame(m, Vehicle(), 1f, 40);
        Require(inside.VolumeInt > .99f && inside.VolumeExt < .01f, "Interior view plays the interior variants.");
        Require(MathF.Abs(inside.VolumeInt * inside.VolumeInt + inside.VolumeExt * inside.VolumeExt - 1f) < 1e-3f, "Equal-power crossfade.");
    }

    private static AudioProfile ManifestProfile(string path)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        VehicleAudioConfiguration audio = JsonSerializer.Deserialize<VehicleAudioConfiguration>(
            doc.RootElement.GetProperty("audio").GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        return AudioProfile.FromVehicle(audio);
    }

    /// <summary>Every package that declares a Studio bank declares both Master banks, the eleven roles and a real bank file (not a Git LFS pointer).</summary>
    public static void VerifyPackages(string packagesDirectory)
    {
        // Les rôles au-delà du vent dépendent de la voiture (turbo) et sont contrôlés par StudioEngineSoundScenarios.
        string[] roles = Enum.GetNames<StudioRole>().Take((int)StudioRole.Wind + 1).Select(r => char.ToLowerInvariant(r[0]) + r[1..]).ToArray();
        int banks = 0;
        foreach (string folder in VehiclePackages.PackageFolders(packagesDirectory))
        {
            string id = Path.GetFileName(folder);
            VehicleAudioConfiguration? audio = VehicleConfigLoader.LoadPackage(Path.Combine(folder, "vehicle.json")).Audio;
            if (audio?.Bank is not { } bank) continue;
            banks++;
            Require(audio.StudioMasterBanks is { } masters && masters.Any(m => m.EndsWith("/Master.bank", StringComparison.Ordinal)) &&
                    masters.Any(m => m.EndsWith("/Master.strings.bank", StringComparison.Ordinal)),
                $"{id} : studioMasterBanks must list Master.strings.bank and Master.bank");
            Require(audio.StudioEvents is { } map && roles.All(map.ContainsKey), $"{id} : studioEvents must declare the eleven Studio roles");
            FileInfo file = new(Path.Combine(folder, bank));
            Require(file.Exists && file.Length > 1_000_000, $"{id} : bank {bank} is missing or is an unfetched Git LFS pointer");
            Console.WriteLine($"  {id} : bank {bank} ({file.Length / 1_000_000} MB), 11 roles, Master banks present");
        }
        Require(banks > 0, "no vehicle package declares a Studio bank");
    }

    private static void Manifest(AudioProfile profile, string expectedBank)
    {
        Require(profile.BankPath == expectedBank, $"The manifest declares its Studio bank {expectedBank}.");
        Require(profile.CabinVibration is { Resonances.Count: 3 }, "The manifest declares audio.cabinVibration.");
        Require(profile.StudioCabinVibrationGain == 6f, "The manifest boosts the interior vibration by 6 under Studio.");
        Require(profile.StudioEvents is { } map && Enum.GetNames<StudioRole>().Take((int)StudioRole.Wind + 1).All(r => map.ContainsKey(char.ToLowerInvariant(r[0]) + r[1..])),
            "Every wired role has a Studio event id in the manifest.");
        AudioProfile other = AudioProfile.FromVehicle(null);
        Require(other.StudioCabinVibrationGain == 1f, "Interior vibration boost is neutral by default.");
        Require(other.BankPath is null && other.StudioEvents is null, "Vehicles without an audio block have no Studio bank (no engine sound).");
    }

    /// <summary>The Porsche bank's engine loops are silent above 9000 rpm (fmod_bank_inspect, engine_ext and engine_int at full throttle):
    /// the rpm sent at the simulated cut must stay inside the recorded range, and the limiter bounce down to the resume rpm must remain audible.</summary>
    private static void PorscheLimiterWithinBankSamples(string porscheManifestPath)
    {
        const float LastRecordedRpm = 9000f;
        VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(porscheManifestPath);
        EngineLimiterSpecs limiter = package.Physics.Engine.Limiter ?? throw new InvalidOperationException("The Porsche declares an engine limiter.");
        AudioProfile profile = AudioProfile.FromVehicle(package.Audio);
        StudioFrame cut = Frame(new StudioAudioMapper(profile), Vehicle(rpm: limiter.CutRpm));
        StudioFrame resume = Frame(new StudioAudioMapper(profile), Vehicle(rpm: limiter.ResumeRpm));
        Require(cut.EngineRpmExt <= LastRecordedRpm && cut.EngineRpmInt <= LastRecordedRpm,
            $"Porsche : the rpm sent at the cut ({limiter.CutRpm}) must stay within the bank's recorded range (<= {LastRecordedRpm}), got {cut.EngineRpmExt:F0}.");
        Require(cut.EngineRpmInt - resume.EngineRpmInt >= 0.9f * (limiter.CutRpm - limiter.ResumeRpm) && cut.EngineRpmExt == cut.EngineRpmInt,
            "Porsche : the limiter bounce must keep its amplitude in the rpm sent to the bank (scaled, not clamped).");
        Console.WriteLine($"  Porsche : rupteur {limiter.CutRpm:F0} -> {cut.EngineRpmInt:F0} tr/min envoyés, reprise {limiter.ResumeRpm:F0} -> {resume.EngineRpmInt:F0}");
    }

    private static void ParametersFromManifest()
    {
        StudioParameterSet d = AudioProfile.FromVehicle(null).StudioParameters;
        Require(d.Rpm == "rpms" && d.Throttle == "throttle" && d.State == "state" && d.WindSpeed == "speed" && d.DrivetrainSpeed == "drivetrain_speed" &&
                d.AirPressure == "air_pressure" && d.Decay == "decay", "Default Studio parameter names are those of the Porsche bank.");
        Require(d.EngineExtMaxRpm == 20000f && d.EngineIntMaxRpm == 15000f && d.TransmissionMaxKmh == 350f && d.WindMaxKmh == 500f,
            "Default Studio parameter bounds are those of the Porsche bank.");
        VehicleAudioConfiguration audio = JsonSerializer.Deserialize<VehicleAudioConfiguration>(
            "{\"studioParameters\":{\"rpm\":\"engine_rpm\",\"engineExtMaxRpm\":9000,\"windMaxKmh\":300}}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        AudioProfile custom = AudioProfile.FromVehicle(audio);
        Require(custom.StudioParameters.Rpm == "engine_rpm" && custom.StudioParameters.Throttle == "throttle", "An overridden name is used, the others keep their default.");
        StudioFrame f = Frame(new StudioAudioMapper(custom), Vehicle(rpm: 99999f, speedMps: 900f));
        Require(f.EngineRpmExt == 9000f && f.EngineRpmInt == 15000f && f.WindKmh == 300f && f.TransmissionKmh == 350f,
            "An overridden bound is applied, the others keep their default.");
        Require(d.EngineRpmScale == 1f && Frame(new StudioAudioMapper(AudioProfile.FromVehicle(null)), Vehicle(rpm: 8000f)).EngineRpmInt == 8000f,
            "Without engineRpmScale the rpm is sent as is.");
        AudioProfile scaled = AudioProfile.FromVehicle(JsonSerializer.Deserialize<VehicleAudioConfiguration>(
            "{\"studioParameters\":{\"engineRpmScale\":0.5,\"engineIntMaxRpm\":3000}}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
        f = Frame(new StudioAudioMapper(scaled), Vehicle(rpm: 8000f));
        Require(f.EngineRpmExt == 4000f && f.EngineRpmInt == 3000f, "engineRpmScale is applied before the engine bounds.");
        foreach (string bad in new[] { "0", "-1", "2.5" })
        {
            string? message = null;
            try { JsonSerializer.Deserialize<VehicleStudioParametersConfiguration>($"{{\"engineRpmScale\":{bad}}}", new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Validate(); }
            catch (InvalidDataException ex) { message = ex.Message; }
            Require(message?.Contains("engineRpmScale", StringComparison.Ordinal) == true, $"engineRpmScale {bad} must be refused.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
