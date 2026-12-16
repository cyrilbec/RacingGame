using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>
/// Météo, état initial de la piste et composé dans l'en-tête d'un replay : une session de 2 min sous averse x20 est enregistrée
/// puis rejouée (états du solveur et empreinte de l'eau identiques), un replay sans ces champs se relit sec, un composé inconnu
/// du véhicule est refusé avec un message clair.
/// </summary>
public static class WeatherReplayScenarios
{
    private const int Hz = 400, Steps = 2 * 60 * Hz;

    public static void Verify(string manifest)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(manifest).Physics;
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        VehicleSpecs wetSpecs = configuration.ToVehicleSpecs(tireCompound: "wet");
        StageSetup dry = SyntheticStage.Oval();
        SimulationRate rate = new(Hz);

        // Session de 2 minutes sous averse x20 : la montée et le palier tombent dans les 2 minutes simulées.
        WeatherTimeline shower = WeatherPresets.Create(WeatherPreset.PassingShower, 0f, 0, 20);
        ReplayConditions rain = new(shower, InitialTrackWater.Damp, "wet");
        StageSetup rainy = dry.WithConditions(rain.Weather, rain.InitialWater, rain.TireCompound);
        Require(rainy.CreateWater() is not null && dry.CreateWater() is null, "l'eau n'existe que sous la pluie ou sur une piste humide");
        Require(dry.WithConditions(WeatherTimeline.Dry, InitialTrackWater.Wet, null).CreateWater() is not null &&
                dry.WithConditions(WeatherTimeline.Dry, InitialTrackWater.Dry, null).CreateWater() is null &&
                dry.WithConditions(WeatherTimeline.Dry, InitialTrackWater.FromWeather, null).CreateWater() is null,
            "temps sec : eau créée seulement si l'état initial n'est pas sec");

        DriverInputs[] script = Script(Steps);
        TrackWaterState? recordedWater = null;
        ReplayRecorder recorder = new(new ScriptedDriver(script), Steps);
        ComposedSession recording = SessionComposer.Compose(new(configuration, wetSpecs, rainy, rate, DriverOverride: recorder,
            SimulationFactory: setup => { recordedWater = setup.Water; return new VehicleSimulator(setup); }));
        VehicleSpawn spawn = recording.Spawn;
        recording.Session.Reset(in spawn);
        ulong recordedHash = Hash(recording.Session, Steps, out PublishedStep lastRecorded);
        Require(recordedWater is not null, "l'enregistrement a un état d'eau");
        byte[] recordedWaterHash = recordedWater!.ContentHash();
        ReplayHeader header = new ReplayHeader
        {
            VehicleId = "porsche", StageId = "oval", PhysicsHz = Hz, Integrity = ReplayIntegrity.FromStep(in lastRecorded)
        }.With(in rain);
        ReplayFile file = recorder.ToFile(header, spawn);

        using MemoryStream stream = new();
        file.Write(stream);
        stream.Position = 0;
        ReplayFile read = ReplayFile.Read(stream);
        ReplayConditions back = ReplayConditionsCodec.Read(read.Header);
        Require(back.InitialWater == InitialTrackWater.Damp && back.TireCompound == "wet" && back.Weather.TimeScale == 20 &&
                back.Weather.Keys.Count == shower.Keys.Count && back.Weather.Keys.Zip(shower.Keys).All(p => p.First == p.Second),
            "clés, accélération, état initial et composé survivent à l'écriture et à la lecture");

        // Couverture chauffante : relue à l'identique ; absente des paramètres quand elle vaut 0.
        ReplayHeader blanketHeader = new ReplayHeader { VehicleId = "porsche", StageId = "oval", PhysicsHz = Hz }.With(rain with { TireBlanketC = 80f });
        Require(ReplayConditionsCodec.Read(blanketHeader).TireBlanketC == 80f && ReplayConditionsCodec.Read(blanketHeader).TireCompound == "wet",
            "couverture 80 relue à 80");
        Require(!header.DriverParameters.ContainsKey(ReplayConditionsCodec.BlanketKey) && ReplayConditionsCodec.Read(header).TireBlanketC == 0f,
            "couverture 0 absente des paramètres du rejeu");

        // Rejeu : la session ne reçoit que le fichier ; le circuit fourni est sec.
        TrackWaterState? replayedWater = null;
        ComposedSession replay = SessionComposer.Compose(new(configuration, wetSpecs, dry, rate, Replay: read,
            SimulationFactory: setup => { replayedWater = setup.Water; return new VehicleSimulator(setup); }));
        VehicleSpawn replaySpawn = read.Spawn;
        replay.Session.Reset(in replaySpawn);
        ulong replayedHash = Hash(replay.Session, Steps, out _);
        Require(replayedWater is not null && replayedHash == recordedHash, "états du solveur identiques au rejeu");
        Require(replayedWater!.ContentHash().AsSpan().SequenceEqual(recordedWaterHash), "TrackWaterState.ContentHash identique au rejeu");
        Console.WriteLine($"  {Steps} pas sous averse x20, composé wet : empreinte du solveur {recordedHash:X16}, eau {Convert.ToHexString(recordedWaterHash)[..12]}");

        // Rejeu sans champ météo : sec, même si le circuit fourni est mouillé.
        ReplayHeader plain = new() { VehicleId = "porsche", StageId = "oval", PhysicsHz = Hz };
        Require(ReferenceEquals(plain.With(ReplayConditions.Dry), plain) && plain.DriverParameters.Count == 0,
            "sans condition, l'en-tête reste inchangé");
        ReplayFile old = new(plain, spawn, script[..200]);
        bool water = true;
        ComposedSession older = SessionComposer.Compose(new(configuration, specs, rainy, rate, Replay: old,
            SimulationFactory: setup => { water = setup.Water is not null; return new VehicleSimulator(setup); }));
        Require(!water && older.ReplaySource is not null, "un replay sans champ météo se relit sec, sans erreur");
        ReplayConditions none = ReplayConditionsCodec.Read(plain);
        Require(none.Weather.IsDry && none.InitialWater == InitialTrackWater.FromWeather && none.TireCompound is null, "conditions par défaut");

        // Composé inconnu du véhicule, et incohérences d'en-tête.
        ReplayHeader unknown = plain.With(new(shower, InitialTrackWater.Wet, "intermediate"));
        string? message = null;
        try { ReplayConditionsCodec.ResolveCompound(configuration, ReplayConditionsCodec.Read(unknown).TireCompound); }
        catch (InvalidDataException ex) { message = ex.Message; }
        Require(message is not null && message.Contains("intermediate") && message.Contains("disponibles") && message.Contains("slick"),
            $"composé inconnu : erreur claire ({message})");
        Require(ReplayConditionsCodec.ResolveCompound(configuration, "wet") == "wet" && ReplayConditionsCodec.ResolveCompound(configuration, null) is null,
            "composés connus acceptés");
        message = null;
        try { SessionComposer.Compose(new(configuration, specs, dry, rate, Replay: new ReplayFile(header, spawn, script[..10]))); }
        catch (InvalidDataException ex) { message = ex.Message; }
        Require(message is not null && message.Contains("wet"), $"véhicule sur un autre composé que le replay : refus ({message})");
        foreach ((string key, string value) in new[] { (ReplayConditionsCodec.WaterKey, "Mouillé"), (ReplayConditionsCodec.ScaleKey, "-3"),
                     (ReplayConditionsCodec.KeyPrefix + "000", "1;2;3") })
        {
            Dictionary<string, string> parameters = new(header.DriverParameters) { [key] = value };
            bool refused = false;
            try { ReplayConditionsCodec.Read(header with { DriverParameters = parameters }); } catch (InvalidDataException) { refused = true; }
            Require(refused, $"champ {key} = « {value} » refusé");
        }
    }

    private static ulong Hash(PhysicsSession session, int steps, out PublishedStep last)
    {
        ulong hash = 14695981039346656037UL;
        last = default;
        for (int i = 0; i < steps; i++)
        {
            last = session.Advance();
            var state = last.Vehicle.State;
            hash = Mix(hash, state.PositionMeters.X, state.PositionMeters.Y, state.PositionMeters.Z);
            hash = Mix(hash, state.Orientation.X, state.Orientation.Y, state.Orientation.Z);
            hash = Mix(hash, state.Orientation.W);
            if (last.Vehicle.Presentation.WheelSpeedsRadPerSec is { } wheels) hash = Mix(hash, wheels.X, wheels.Y, wheels.Z, wheels.W);
        }
        return hash;
    }

    private static ulong Mix(ulong hash, params float[] values)
    {
        foreach (float value in values) hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL;
        return hash;
    }

    /// <summary>Accélération puis un léger slalom : les roues traversent des zones d'eau différentes.</summary>
    public static DriverInputs[] Script(int steps, int hz = Hz)
    {
        DriverInputs[] script = new DriverInputs[steps];
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)hz;
            script[i] = new DriverInputs
            {
                Throttle = t < 4f ? .8f : .35f, RequestedGear = t < 3f ? 1 : t < 8f ? 2 : 3,
                SteeringWheelAngleRad = t < 10f ? 0f : .25f * MathF.Sin(t * .7f)
            };
        }
        return script;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Météo et rejeu : {message}.");
    }
}
