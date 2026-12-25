using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Race.Protocol;
using RacingGame.Session.Driving;
using RacingGame.Session.Replay;

namespace RacingGame.Session.Hosting;

public sealed record SessionCompositionRequest(
    VehicleConfiguration Configuration, VehicleSpecs Specs, StageSetup Stage, SimulationRate Rate,
    ReplayFile? Replay = null, IDriverCommandSource? DriverOverride = null,
    Func<SimulationSetup, IVehicleSimulation>? SimulationFactory = null, float? CabinVibrationHighPassHz = null,
    float RubberLevel = 0f, DamageMode Damage = DamageMode.Off, bool RecordPlayer = false,
    IReadOnlyList<OpponentRequest>? Opponents = null,
    Func<int, IDriverCommandSource>? OpponentDriverFactory = null, WindSettings? Wind = null,
    Func<RaceCompositionContext, RaceAttachment>? Race = null, int RaceLaps = 0, NetworkConditions Network = default, bool AiPipeline = false,
    bool HapticVibration = false, bool Driveline = false, bool ContactSamples = false);

/// <summary>An opponent car of the session. A null <c>Driver</c> asks <see cref="SessionCompositionRequest.OpponentDriverFactory"/>
/// (given by the caller, which references the AI module) for the virtual driver.</summary>
public sealed record OpponentRequest(VehicleConfiguration Configuration, VehicleSpecs Specs, VehicleSpawn Spawn, IDriverCommandSource? Driver);

public sealed record ComposedSession(
    PhysicsSession Session, IVehicleSimulation Solver, VehicleSpawn Spawn, float StaticSagMeters,
    ConfiguredDriver? Driver, ReplaySource? ReplaySource, TrackRubberState? Rubber, TrackWaterState? Water = null,
    ReplayRecorder? Recorder = null, RaceAttachment? Race = null);

public static class SessionComposer
{
    public static ComposedSession Compose(SessionCompositionRequest request)
    {
        VehicleSpecs specs = request.Specs;
        StageSetup stage = request.Stage;
        WindSettings? wind = request.Wind;
        if (request.Replay is { } recorded)
        {
            // Le rejeu fait foi : météo, état initial de la piste et composé viennent de l'en-tête (sec s'il n'en a pas).
            ReplayConditions conditions = ReplayConditionsCodec.Read(recorded.Header);
            if (conditions.TireCompound is { } wanted && specs.TireCompoundName is not null && !string.Equals(wanted, specs.TireCompoundName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Rejeu impossible : le replay demande le composé « {wanted} », le véhicule est équipé de « {specs.TireCompoundName} ».");
            stage = stage.WithConditions(conditions.Weather, conditions.InitialWater, conditions.TireCompound, conditions.TireBlanketC);
            wind = conditions.Wind;
        }
        VehicleSpawn spawn = stage.GetSpawn(in specs, out float staticSagMeters);
        if (request.Replay is { } replay) spawn = replay.Spawn;
        RubberGrid? initial = request.Replay is { } playback ? playback.RubberStart : stage.RubberBaseline?.Clone();
        if (initial is not null && request.Replay is null) initial.Scale(Math.Clamp(request.RubberLevel, 0f, 1f));
        TrackRubberState? rubber = initial is not null ? new(stage.Course.Road, initial, stage.RubberSettings) : null;
        TrackWaterState? water = stage.CreateWater();
        TireStartConditions tires = new(stage.Weather.Evaluate(0).AirTemperatureC, stage.TireBlanketC, stage.TireBlanketC);
        SimulationSetup setup = new(specs, stage.Terrain, stage.Terrain, PitLimitKph: stage.PitLimitKph, Rubber: rubber, Water: water,
            Damage: request.Replay?.Header.Damage ?? request.Damage, Tires: tires);
        IVehicleSimulation solver = request.SimulationFactory is { } factory
            ? factory(setup) ?? throw new InvalidOperationException("The simulation factory returned no solver.")
            : new VehicleSimulator(setup);
        ReplaySource? replaySource = request.Replay is { } file ? new(file) : null;
        ConfiguredDriver? driver = request.DriverOverride is null && replaySource is null ? new(request.Configuration) : null;
        // Le joueur seul est enregistré : un pilote injecté ou un rejeu ne produit pas de tour du joueur.
        ReplayRecorder? recorder = request.RecordPlayer && driver is not null ? new(driver, growOnDemand: false) : null;
        IDriverCommandSource source = replaySource ?? request.DriverOverride ?? (IDriverCommandSource?)recorder ?? driver!;
        PhysicsSession session = new(solver, source, stage.Course, stage.Terrain, request.Rate);
        if (stage.TireBarriers.Length > 0) session.ConfigureTireBarriers(stage.TireBarriers);
        if (stage.MobileObjects.Length > 0) session.ConfigureMobileObjects(stage.MobileObjects, stage.Terrain);
        if (recorder is not null) recorder.RubberStartProvider = () => session.AttemptRubber;
        if (rubber is not null) session.ConfigureTrackRubber(rubber, request.Replay?.RubberStart);
        if (water is not null) session.ConfigureTrackWater(water);
        if (request.CabinVibrationHighPassHz is { } highPassHz) session.ConfigureCabinVibration(highPassHz);
        else if (request.HapticVibration) session.ConfigureCabinVibration();
        if (request.HapticVibration) session.ConfigureHapticVibration();
        if (request.Driveline) session.ConfigureDriveline();
        if (request.ContactSamples) session.ConfigureContactSamples();
        ConfigureWheelImpacts(session, in specs);
        if (specs.Steering is { } steering) session.ConfigureSteeringSystem(steering.System);
        IReadOnlyList<OpponentRequest> opponents = request.Opponents ?? [];
        RaceAttachment? race = null;
        if (request.Replay?.Hybrid is { IsEmpty: false } hybrid)
        {
            // Rejeu d'une course contre d'autres voitures : les états enregistrés remplacent le serveur ; ni serveur ni IA ne sont composés.
            ReplayRaceConnection connection = new(hybrid);
            session.ConfigureRace(connection, null);
            session.ConfigureHybridReplay(hybrid);
            race = new RaceAttachment(connection, null, null);
        }
        else if (request.Race is null && opponents.Count > 0)
            throw new InvalidOperationException("Opponents need a race composition: give SessionCompositionRequest.Race (LocalRaceComposer.Attach).");
        else if (request.Race is { } attach)
        {
            race = attach(new RaceCompositionContext(request.Rate, stage, rubber, water, tires, setup.Damage, opponents,
                request.OpponentDriverFactory, request.SimulationFactory, PhysicsSession.DefaultOpponentWorkers(opponents.Count), RaceLaps: request.RaceLaps, Network: request.Network, AiPipeline: request.AiPipeline));
            session.ConfigureRace(race.Connection, race.LocalServer, race.PredictsRemoteCars);
        }
        session.ConfigureTireAmbient(stage.Weather);
        // Conditions réseau : l'historique du joueur et sa copie fantôme (rien en solo, bits inchangés).
        if (!request.Network.IsNone && request.Replay is null && solver is VehicleSimulator)
            session.ConfigureRollback(new VehicleSimulator(setup with { AdvancesTrackState = false }));
        if (wind is { ActsOnCar: true } windSettings) session.ConfigureWind(new WindModel(stage.Weather, windSettings));
        return new(session, solver, spawn, staticSagMeters, driver, replaySource, rubber, water, recorder, race);
    }

    private static void ConfigureWheelImpacts(PhysicsSession session, in VehicleSpecs specs)
    {
        Span<float> travel = stackalloc float[4], engagement = stackalloc float[4];
        for (int wheel = 0; wheel < 4; wheel++)
        {
            AxleSuspensionSpecs axle = specs.GetSuspension(wheel < 2);
            HydraulicDamperSpecs damper = axle.HydraulicDampers;
            travel[wheel] = axle.TravelMeters;
            engagement[wheel] = damper.BumpStopForceN > 0f
                ? Math.Clamp(damper.BumpStopEngagementTravelFraction, 0f, .95f) * axle.TravelMeters : 0f;
        }
        session.ConfigureWheelImpacts(travel, engagement);
    }
}
