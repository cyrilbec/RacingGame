using System.Numerics;
using RacingGame.AI;
using RacingGame.Frontend;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Vent publié dans <see cref="WeatherView"/> et tenue de l'IA sous l'orage.</summary>
internal static partial class WindScenarios
{
    private static readonly WeatherBaseCommand PublicationBase = new(1.2f, 0.8f, 1.1f, 0.22f, new Vector4(0.4f, 0.5f, 0.6f, 1f), new Vector4(0.55f, 0.66f, 0.8f, 1f));

    /// <summary>Axes Godot et Unreal pour l'azimut 45, Calm et sans Wind nuls, ActsOnCar faux publié, défilement figé en pause et conforme à l'intégrale, 0 allocation.</summary>
    public static void VerifyPublished()
    {
        WeatherTimeline timeline = WeatherTimeline.Dry;
        WindSettings storm = new(WindMode.Storm, 45f, 0u, false);
        EngineCoordinates godot = new(EngineAxes.Godot), unreal = new(EngineAxes.Unreal);

        WeatherView view = Fill(timeline, storm, godot, 0d, new());
        float speed = view.WindVelocity.Length();
        Require(MathF.Abs(speed - 18f) < 1e-3f && MathF.Abs(view.WindMeanMps - 18f) < 1e-4f, $"vitesse publiée {speed:R}, moyenne {view.WindMeanMps:R} au lieu de 18");
        Require(MathF.Abs(view.WindVelocity.X - 18f * 0.70710678f) < 1e-3f && MathF.Abs(view.WindVelocity.Z + 18f * 0.70710678f) < 1e-3f && view.WindVelocity.Y == 0f,
            $"Godot 45° : {view.WindVelocity}, attendu (0,707 ; 0 ; -0,707) x 18 avec ActsOnCar faux");
        WeatherView unrealView = Fill(timeline, storm, unreal, 0d, new());
        Require(MathF.Abs(unrealView.WindVelocity.X - 18f * 0.70710678f) < 1e-3f && MathF.Abs(unrealView.WindVelocity.Y - 18f * 0.70710678f) < 1e-3f && unrealView.WindVelocity.Z == 0f,
            $"Unreal 45° : {unrealView.WindVelocity}, attendu (0,707 ; 0,707 ; 0) x 18");

        foreach (WindSettings? none in new WindSettings?[] { new WindSettings(WindMode.Calm, 45f, 0u, true), null })
        {
            WeatherView calm = Fill(timeline, none, godot, 30d, new());
            Require(calm.WindVelocity == Vector3.Zero && calm.WindMeanMps == 0f && calm.WindScrollMeters == Vector3.Zero, $"vent nul attendu : {calm.WindVelocity}, {calm.WindMeanMps}, {calm.WindScrollMeters}");
        }

        WindModel model = new(timeline, storm);
        Vector3 reference = Vector3.Zero;
        const double dt = 0.001;
        for (double t = 0; t < 20d; t += dt) reference += model.Evaluate(t + dt / 2).VelocityMps * (float)dt;
        WeatherPublisher publisher = new();
        publisher.SetBase(in PublicationBase);
        WeatherView run = default;
        for (double t = 0; t <= 20d + 1e-9; t += 1d / 60d) FillInto(publisher, ref run, timeline, storm, godot, t);
        FillInto(publisher, ref run, timeline, storm, godot, 20d);
        Vector3 expected = godot.Direction(reference);
        float error = (run.WindScrollMeters - expected).Length();
        Require(error < 0.01f * expected.Length(), $"défilement {run.WindScrollMeters} contre l'intégrale {expected} (écart {error:F2} m)");
        Require(run.WindScrollMeters.Length() > 100f, $"défilement trop court : {run.WindScrollMeters}");

        Vector3 frozen = run.WindScrollMeters;
        for (int i = 0; i < 120; i++) FillInto(publisher, ref run, timeline, storm, godot, 20d);
        Require(run.WindScrollMeters == frozen, $"défilement en pause : {frozen} puis {run.WindScrollMeters}");

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++) FillInto(publisher, ref run, timeline, storm, godot, 20d + i / 60d);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"{allocated} octets alloués par la publication du vent");
        Console.WriteLine($"  vent publié : Godot {view.WindVelocity}, Unreal {unrealView.WindVelocity}, défilement à 20 s {frozen.Length():F1} m (écart {error:F3} m), 0 octet");
    }

    private static WeatherView Fill(WeatherTimeline timeline, WindSettings? wind, EngineCoordinates coordinates, double t, WeatherView view)
    {
        WeatherPublisher publisher = new();
        publisher.SetBase(in PublicationBase);
        FillInto(publisher, ref view, timeline, wind, coordinates, t);
        return view;
    }

    private static void FillInto(WeatherPublisher publisher, ref WeatherView view, WeatherTimeline timeline, WindSettings? wind, EngineCoordinates coordinates, double t) =>
        publisher.Fill(ref view, timeline, false, null, null, 0.00015f, default, t, null, wind, coordinates);

    /// <summary>Un tour complet d'un adversaire sur la spéciale, orage de travers sur la voiture : ni sortie ni abandon.</summary>
    public static void VerifyAiStorm(StageSetup stage, string id, in VehicleSpecs specs)
    {
        (bool doneCalm, double secondsCalm, float offCalm, int gatesCalm) = Lap(stage, id, in specs, null);
        Console.WriteLine($"  IA sans vent : fini {doneCalm}, {secondsCalm:F1} s, écart {offCalm:F2} m, {gatesCalm} portes");
        (bool done, double seconds, float off, int gates) = Lap(stage, id, in specs, new WindModel(WeatherTimeline.Dry, new(WindMode.Storm, 90f, 1u, true)));
        Require(done, $"l'IA n'a pas fini le tour sous l'orage (écart max {off:F1} m, {gates} portes ; sans vent : fini {doneCalm}, {gatesCalm} portes)");
        Require(off < 8f, $"l'IA est sortie de sa ligne de {off:F1} m sous l'orage");
        Console.WriteLine($"  IA sous l'orage : tour en {seconds:F1} s, écart maximal {off:F2} m, {gates} portes");
    }

    private static (bool Done, double Seconds, float Off, int Gates) Lap(StageSetup stage, string id, in VehicleSpecs specs, WindModel? wind)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        DrivableCorridor corridor = new(stage);
        AiDriver driver = new(in specs, RacingLine.Constant(corridor, 0f), capability, .8f);
        VehicleSimulator simulator = new(new SimulationSetup(specs, stage.Terrain, stage.Terrain));
        PhysicsSession session = new(simulator, driver, stage.Course, stage.Terrain);
        if (wind is not null) session.ConfigureWind(wind);
        VehicleSpawn spawn = stage.GetSpawn(in specs, out _);
        session.Reset(in spawn);
        PublishedStep step = default;
        float maxOffLine = 0f;
        int steps = 0, limit = 900 * PhysicsSession.ReferenceFrequencyHz;
        while (steps < limit && !step.Stage.IsFinished)
        {
            step = session.Advance();
            steps++;
            maxOffLine = MathF.Max(maxOffLine, MathF.Abs(driver.OffLineMeters));
        }
        return (step.Stage.IsFinished, step.Stage.ElapsedSeconds, maxOffLine, step.Stage.CheckpointsPassed);
    }
}
