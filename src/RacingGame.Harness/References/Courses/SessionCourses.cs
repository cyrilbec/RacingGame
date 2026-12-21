using RacingGame.Race.Server;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness.References.Courses;

/// <summary>Pilote d'IA sur la ligne constante du circuit, session à 400 Hz (même assemblage que <c>ReplayLapRecorder.RecordLap</c>).</summary>
internal static class CourseDrivers
{
    public const int Hz = 400;

    /// <summary>
    /// Capacité mesurée sur ces spécifications, sans le cache par identifiant de <see cref="AiCapabilities"/> : une variante (pneus pluie,
    /// perturbation) ou l'ordre des courses dans le processus ne doit pas changer le résultat.
    /// </summary>
    public static DriverCapability Capability(in VehicleSpecs specs)
    {
        CalibrationEnvelope.Envelope e = CalibrationEnvelope.MeasureEnvelope(specs);
        return new DriverCapability(e.AccelerationMps2, e.DecelerationMps2, e.LateralBaseG, e.LateralPerSpeedSqG, e.MaxSpeedMps);
    }

    public static AiDriver Ai(StageSetup stage, string vehicleId, in VehicleSpecs specs, float pace, WetGripField? wetGrip = null)
    {
        DriverCapability capability = Capability(in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        return new AiDriver(in specs, line, capability, pace, wetGrip: wetGrip);
    }

    public static PhysicsSession Session(StageSetup stage, in VehicleSpecs specs, IDriverCommandSource driver, SimulationSetup? setup = null)
    {
        VehicleSimulator simulator = new(setup ?? new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        return new PhysicsSession(simulator, driver, stage.Course, stage.Terrain);
    }

    public static SessionPlan Plan(PhysicsSession session, StageSetup stage, in VehicleSpecs specs, float seconds) =>
        new(session, stage.GetSpawn(in specs, out _), Hz, (int)(seconds * Hz));
}

/// <summary>Tour de Sebring de la GT3 R piloté par l'IA, départ lancé (60 s) : vibreurs, bosses, passages, dynamique.</summary>
public sealed class BSebringIaGt3r() : SessionCourse("b-sebring-ia-gt3r",
    "Porsche 992 GT3 R, Sebring, AiDriver à l'allure 0,85 (60 s)", "2024_porsche_992_gt3_r")
{
    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring;
        return CourseDrivers.Plan(CourseDrivers.Session(stage, in specs, CourseDrivers.Ai(stage, VehicleId, in specs, .85f)), stage, in specs, 60f);
    }

    protected override void Extras(ReferenceRecorder recorder, in PublishedStep step) =>
        recorder.Extra("checkpoints", "-", 0, 0, step.Stage.CheckpointsPassed);
}

/// <summary>GT3 R sur Sebring sous une pluie de 50 mm/h, pneus pluie, IA avec le champ d'adhérence mouillée (60 s).</summary>
public sealed class BSebringPluieGt3r() : SessionCourse("b-sebring-pluie-gt3r",
    "Porsche 992 GT3 R, Sebring, pluie I 50, pneus pluie, AiDriver à l'allure 0,7 (60 s)", "2024_porsche_992_gt3_r")
{
    protected override VehicleSpecs LoadSpecs() => HarnessLoader.LoadConfiguration(
        HarnessLoader.VehicleManifest(Path.Combine(FrameViewLeaves.Repository(), "content", "vehicles"), VehicleId)).ToVehicleSpecs(tireCompound: "wet");

    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        TrackWaterState water = stage.CreateWater()!;
        WetGripField field = new(line, water, in specs);
        AiDriver driver = CourseDrivers.Ai(stage, VehicleId, in specs, .7f, field);
        PhysicsSession session = CourseDrivers.Session(stage, in specs, driver, new SimulationSetup(specs, stage.Terrain, stage.Terrain, Water: water));
        return CourseDrivers.Plan(session, stage, in specs, 60f);
    }
}

/// <summary>Mercedes-AMG GT3, dégâts complets : 40 s de tour de Sebring puis choc frontal à 60 km/h contre une barrière droite (5 s).</summary>
public sealed class BSebringDegatsMercedes() : SessionCourse("b-sebring-degats-mercedes",
    "Mercedes-AMG GT3, Sebring, AiDriver à l'allure 0,8 (40 s), dégâts complets, puis choc frontal à 60 km/h (5 s)", "mercedes_amg_gt3")
{
    private const float LapSeconds = 40f, CrashSeconds = 5f;

    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring;
        PhysicsSession session = CourseDrivers.Session(stage, in specs, CourseDrivers.Ai(stage, VehicleId, in specs, .8f),
            new SimulationSetup(specs, stage.Terrain, stage.Terrain, Damage: DamageMode.Full));
        return CourseDrivers.Plan(session, stage, in specs, LapSeconds);
    }

    protected override void Extras(ReferenceRecorder recorder, in PublishedStep step) =>
        recorder.Extra("damage_energy_j", "J", 5, 0.01, step.Vehicle.Presentation.Damage?.TotalAbsorbedEnergyJ ?? 0f);

    public override ReferenceTrace Run(Func<VehicleSpecs, VehicleSpecs>? perturb = null)
    {
        VehicleSpecs specs = LoadSpecs();
        if (perturb is not null) specs = perturb(specs);
        const int hz = CourseDrivers.Hz, every = hz / 20;
        ReferenceRecorder recorder = new(Id, "Mercedes-AMG GT3, Sebring, AiDriver à l'allure 0,8 (40 s), dégâts complets, puis choc frontal à 60 km/h (5 s)", hz, 20);
        SessionPlan plan = Build(specs);
        VehicleSpawn spawn = plan.Spawn;
        PublishedStep step = plan.Session.Reset(in spawn);
        Sample(recorder, in step);
        for (int i = 0; i < plan.Steps; i++)
        {
            step = plan.Session.Advance();
            if ((i + 1) % every == 0) Sample(recorder, in step);
        }
        VehicleSimulator crash = DamageImpacts.Launch(specs, DamageMode.Full, DamageImpacts.Frontal(60f), out VehicleFrame frame);
        for (int i = 0; i < (int)(CrashSeconds * hz); i++)
        {
            frame = crash.Step(1f / hz, new DriverInputs());
            if ((i + 1) % every == 0)
            {
                recorder.Sample(frame.State, crash.ReadTelemetry(), frame.Presentation.RoadWheelAngleRad ?? 0f);
                recorder.Extra("damage_energy_j", "J", 5, 0.01, frame.Presentation.Damage?.TotalAbsorbedEnergyJ ?? 0f);
            }
        }
        return recorder.Build();
    }
}

/// <summary>Départ à froid de la GT3 R sur Sebring avec de la gomme déposée sur la piste (60 s) : température moyenne des pneus.</summary>
public sealed class BSebringEchauffementGt3r() : SessionCourse("b-sebring-echauffement-gt3r",
    "Porsche 992 GT3 R, Sebring, départ à froid, gomme déposée, AiDriver à l'allure 0,8 (60 s)", "2024_porsche_992_gt3_r")
{
    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring;
        RubberGrid initial = new(stage.Course.Road.Length, 10);
        initial.Rubber.Fill(.25f);
        TrackRubberState rubber = new(stage.Course.Road, initial, new RubberSettings { DepositPerJoule = 1e-9f, MarblesPerJoule = 1e-9f });
        PhysicsSession session = CourseDrivers.Session(stage, in specs, CourseDrivers.Ai(stage, VehicleId, in specs, .8f),
            new SimulationSetup(specs, stage.Terrain, stage.Terrain, Rubber: rubber));
        session.ConfigureTrackRubber(rubber);
        return CourseDrivers.Plan(session, stage, in specs, 60f);
    }

    protected override void Extras(ReferenceRecorder recorder, in PublishedStep step) =>
        recorder.Extra("tire_temp_mean_c", "°C", 0.5, 0.01,
            step.Vehicle.Presentation.TireTemperatureC is Vector4 t ? (t.X + t.Y + t.Z + t.W) / 4.0 : 0.0);
}

/// <summary>Joueur et cinq adversaires d'IA derrière lui sur Sebring (60 s) : position de deux adversaires.</summary>
public sealed class BSebringAdversairesGt3r() : SessionCourse("b-sebring-adversaires-gt3r",
    "Porsche 992 GT3 R, Sebring, joueur et 5 adversaires AiDriver à l'allure 0,8 derrière lui (60 s)", "2024_porsche_992_gt3_r")
{
    private const int Count = 5;

    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring;
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(
            HarnessLoader.VehicleManifest(Path.Combine(FrameViewLeaves.Repository(), "content", "vehicles"), VehicleId));
        DriverCapability capability = CourseDrivers.Capability(in specs);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        VehicleSpecs captured = specs;
        IDriverCommandSource NewDriver() => new AiDriver(in captured, line, capability, .8f);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        VehicleSpawn[] grid = GridSpawns.Behind(stage, player, Count);
        OpponentRequest[] opponents = new OpponentRequest[Count];
        for (int i = 0; i < Count; i++) opponents[i] = new OpponentRequest(configuration, specs, grid[i], null);
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(CourseDrivers.Hz),
            DriverOverride: NewDriver(), Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: _ => NewDriver()));
        return new SessionPlan(composed.Session, composed.Spawn, CourseDrivers.Hz, 60 * CourseDrivers.Hz);
    }

    protected override void Extras(ReferenceRecorder recorder, in PublishedStep step)
    {
        recorder.Extra("opp0_x", "m", 0.05, 0, step.Opponents[0].PositionMeters.X);
        recorder.Extra("opp0_y", "m", 0.05, 0, step.Opponents[0].PositionMeters.Y);
        recorder.Extra("opp4_x", "m", 0.05, 0, step.Opponents[Count - 1].PositionMeters.X);
        recorder.Extra("opp4_y", "m", 0.05, 0, step.Opponents[Count - 1].PositionMeters.Y);
    }
}

/// <summary>Rejeu du joueur de l'IndyCar au virage 6 de Long Beach (commandes enregistrées rejouées sur le manifeste livré).</summary>
public sealed class BLongBeachVirage6Indycar() : SessionCourse("b-long-beach-virage6-indycar",
    "IndyCar 2026, Long Beach, rejeu du joueur au virage 6 (commandes enregistrées)", "indycar_2026_road")
{
    private const string ReplayFileName = "indycar-long-beach-virage6-retournement.rgreplay";

    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.LongBeach;
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(
            HarnessLoader.VehicleManifest(Path.Combine(FrameViewLeaves.Repository(), "content", "vehicles"), VehicleId));
        ReplayFile file = ReplayFile.Load(Path.Combine(FrameViewLeaves.Repository(), "src", "RacingGame.Harness", "replays", ReplayFileName));
        ComposedSession composed = SessionComposer.Compose(new(configuration, specs, stage, new SimulationRate(file.Header.PhysicsHz), Replay: file));
        return new SessionPlan(composed.Session, composed.Spawn, file.Header.PhysicsHz, Math.Min(file.StepCount, 40 * file.Header.PhysicsHz));
    }
}

/// <summary>GT3 R sur Sebring sous l'orage de travers (60 s) : le vent publié agit sur la trajectoire de l'IA.</summary>
public sealed class BSebringVentOrageGt3r() : SessionCourse("b-sebring-vent-orage-gt3r",
    "Porsche 992 GT3 R, Sebring, orage de travers (Storm 90 degrés), AiDriver à l'allure 0,8 (60 s)", "2024_porsche_992_gt3_r")
{
    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring;
        PhysicsSession session = CourseDrivers.Session(stage, in specs, CourseDrivers.Ai(stage, VehicleId, in specs, .8f));
        session.ConfigureWind(new WindModel(WeatherTimeline.Dry, new(WindMode.Storm, 90f, 1u, true)));
        return CourseDrivers.Plan(session, stage, in specs, 60f);
    }
}

/// <summary>Porsche 992 GT3 Cup sur Sebring (60 s) : franchissements des points de passage et chrono de la spéciale.</summary>
public sealed class BSebringPassagesCup() : SessionCourse("b-sebring-passages-cup",
    "Porsche 992 GT3 Cup, Sebring, AiDriver à l'allure 0,8, points de passage (60 s)", "porsche_992_gt3_cup")
{
    protected override SessionPlan Build(VehicleSpecs specs)
    {
        StageSetup stage = CourseStages.Sebring;
        return CourseDrivers.Plan(CourseDrivers.Session(stage, in specs, CourseDrivers.Ai(stage, VehicleId, in specs, .8f)), stage, in specs, 60f);
    }

    protected override void Extras(ReferenceRecorder recorder, in PublishedStep step)
    {
        recorder.Extra("checkpoints", "-", 0, 0, step.Stage.CheckpointsPassed);
        recorder.Extra("stage_elapsed_s", "s", 0.01, 0, step.Stage.ElapsedSeconds);
    }
}
