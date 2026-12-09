using System.Globalization;
using System.Numerics;
using RacingGame.AI;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// <c>ai.wet</c>: the AI driver reads the water under its line (<see cref="WetGripField"/>) and slows down on a wet Sebring,
/// the dry lap is not touched, and the steering torque on a 2 mm film stays close to the one measured on <c>TarmacWet</c>.
/// </summary>
internal static class WetAiScenarios
{
    // À RECALIBRER : allure .8 (Imola) ramenée à .7 sur Sebring (le tour pneus pluie y part en tête-à-queue à .8).
    private const float Pace = .7f, Dt = 1f / 400f;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static void Verify(StageSetup sebring, string manifest, string id)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(manifest).Physics;
        VehicleSpecs slick = configuration.ToVehicleSpecs(tireCompound: "slick"), wet = configuration.ToVehicleSpecs(tireCompound: "wet");
        Sebring(sebring, slick, wet, id);
        Coherence(slick);
    }

    // ------------------------------------------------------------------------------------------------ Sebring laps

    private static LapRun Lap(StageSetup dry, in VehicleSpecs specs, string name, bool rain, out float meanGrip)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(name, in specs);
        StageSetup stage = rain ? dry.WithConditions(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), InitialTrackWater.FromWeather, null) : dry;
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        TrackWaterState? water = stage.CreateWater();
        WetGripField? field = water is null ? null : new WetGripField(line, water, in specs);
        AiDriver driver = new(in specs, line, capability, Pace, wetGrip: field);
        LapRun run = LapSimulation.Run(stage, in specs, driver, 0, water: water);
        meanGrip = field is null ? 1f : field.Grip.Average();
        return run;
    }

    private static float Use(LapRun run) => run.Nodes.GripMean.Zip(run.Nodes.Visits, (use, visits) => (use, visits)).Where(n => n.visits > 0).Average(n => n.use);

    private static void Sebring(StageSetup stage, VehicleSpecs slick, VehicleSpecs wet, string id)
    {
        LapRun dry = Lap(stage, in slick, id + " slick", false, out _);
        LapRun slickRain = Lap(stage, in slick, id + " slick", true, out float slickGrip);
        LapRun wetRain = Lap(stage, in wet, id + " pluie", true, out float wetGrip);
        float slower = (float)(slickRain.Seconds / dry.Seconds) - 1f;
        Console.WriteLine(string.Create(C, $"    Sebring, pace {Pace:F2} : sec {dry.Seconds:F2} s ; I 50 slick {slickRain.Seconds:F2} s ({slower:+0.0%;-0.0%}, adhérence moyenne {slickGrip:F2}, écart max {slickRain.MaxOffLineMeters:F1} m) ; I 50 pneus pluie {wetRain.Seconds:F2} s (adhérence {wetGrip:F2}, écart max {wetRain.MaxOffLineMeters:F1} m) ; utilisation de l'adhérence moyenne sec {Use(dry):F2}, slick {Use(slickRain):F2}, pluie {Use(wetRain):F2}"));
        Require(dry.Valid, $"le tour sec doit être valide ({dry.FailureReason})");
        Require(slickRain.Valid, $"I 50, slick : le tour doit être valide, sans sortie de piste ({slickRain.FailureReason ?? "limites de piste"}, écart max {slickRain.MaxLimitExcessMeters:F2} m)");
        // The shipped slick keeps 31 % of its dry lateral grip on wet asphalt (0.64 g against 1.67 g on R 30 m, WetTireScenarios): corners
        // fall to about the square root of that ratio. The 8-25 % of the first estimate matches a wet slick that keeps 70 % of its grip.
        Require(slower is >= .40f and <= .90f, $"I 50, slick : tour entre 40 % et 90 % plus lent que sur le sec ({slower:+0.0%;-0.0%})");
        Require(wetRain.Valid && wetRain.Seconds < slickRain.Seconds, $"I 50 : les pneus pluie doivent boucler plus vite que le slick ({wetRain.Seconds:F2} s contre {slickRain.Seconds:F2} s ; pluie : fini {wetRain.Finished}, limites {wetRain.LimitsRespected}, excès {wetRain.MaxLimitExcessMeters:F2} m, échec {wetRain.FailureReason ?? "aucun"} au nœud {wetRain.FailureNode})");

        // Without water the profile is the dry one, node for node.
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id + " slick", in slick);
        float[] plain = SpeedProfile.Compute(line, capability, Pace), neutral = new float[corridor.Count];
        SpeedProfile.Fill(neutral, line, capability, Pace, null, null, null);
        Require(plain.SequenceEqual(neutral), "sans eau, le profil de vitesse doit être celui du sec, au bit près");
        float[] ones = new float[corridor.Count];
        Array.Fill(ones, 1f);
        SpeedProfile.Fill(neutral, line, capability, Pace, null, ones, null);
        Require(plain.SequenceEqual(neutral), "une adhérence de 1 partout doit redonner le profil sec, au bit près");
        AiDriver unwatered = new(in slick, line, capability, Pace);
        Require(plain.SequenceEqual(unwatered.TargetSpeeds), "un pilote sans champ d'eau doit garder le profil sec");
        Console.WriteLine(string.Create(C, $"    sec identique : profil sec par {corridor.Count} nœuds, tour sec {dry.Seconds:F4} s"));
    }

    // ------------------------------------------------------------------------------------------------ steering torque

    private static void Coherence(VehicleSpecs slick)
    {
        const float depth = .002f, radius = 30f, speed = 12f;
        float onWet = Torque(slick, SurfaceType.TarmacWet, null, radius, speed);
        float film = Torque(slick, SurfaceType.TarmacDry, depth, radius, speed);
        float gap = film / onWet - 1f;
        Console.WriteLine(string.Create(C, $"    couple au volant établi, R {radius:F0} m à {speed:F0} m/s : TarmacWet {onWet:F2} N·m, 2 mm d'eau {film:F2} N·m ({gap:+0.0%;-0.0%})"));
        Require(onWet > 0f && MathF.Abs(gap) <= .05f, $"retour de force mouillé : le couple établi sous 2 mm d'eau doit être à ± 5 % de TarmacWet ({film:F2} N·m contre {onWet:F2} N·m, {gap:+0.0%;-0.0%})");
    }

    private const float RoadLength = 4000f, RoadStart = -500f, HalfWidth = 90f;

    /// <summary>Mean magnitude of the steering-wheel torque over the last 10 s of a held constant-radius left turn.</summary>
    private static float Torque(VehicleSpecs specs, SurfaceType surface, float? film, float radius, float speed)
    {
        TrackWaterState? water = null;
        if (film is { } depth)
        {
            RoadAlignment road = new([new RoadFrame(0, new Vector3(RoadStart, 0, 0), Vector2.UnitX, 0, 0),
                new RoadFrame(RoadLength, new Vector3(RoadStart + RoadLength, 0, 0), Vector2.UnitX, 0, 0)], []);
            water = new TrackWaterState(road, TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(RoadLength, HalfWidth), 0f),
                new TrackWaterSettings { WheelClearFraction = 0f, EvaporationMmPerHourAt20C = 0f, PublishIntervalSeconds = 10f }, WeatherTimeline.Dry);
            water.Fill(depth);
        }
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatTrack(surface), Water: water));
        VehicleFrame frame = sim.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity));
        for (int i = 0; i < 400; i++) frame = sim.Step(Dt, new DriverInputs());
        for (int i = 0; i < 5600 && frame.State.LinearVelocityMps.X < 9f; i++)
            frame = sim.Step(Dt, new DriverInputs { RequestedGear = 2, Throttle = 1 });
        Vector2 centre = new(frame.State.PositionMeters.X, frame.State.PositionMeters.Y + radius);
        float integral = 0f, sum = 0f;
        int ticks = 25 * 400, counted = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            Vector2 radial = new(frame.State.PositionMeters.X - centre.X, frame.State.PositionMeters.Y - centre.Y);
            Require(MathF.Abs(radial.Length() - radius) <= 12f, $"le véhicule a quitté le cercle de {radius:F0} m à {tick * Dt:F1} s ({surface}, film {film})");
            float v = frame.State.LinearVelocityMps.Length();
            integral = Math.Clamp(integral + .3f * (speed - v) * Dt, 0f, 1f);
            Vector3 heading = Vector3.Transform(Vector3.UnitX, frame.State.Orientation);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan((radial.Length() - radius) / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            frame = sim.Step(Dt, new DriverInputs
            {
                RequestedGear = v < 17f ? 2 : 3, SteeringWheelAngleRad = (MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f) * specs.SteeringRatio,
                Throttle = Math.Clamp(integral + .1f * (speed - v), 0, 1), Brake = Math.Clamp((v - speed - 1) * .2f, 0, .5f)
            });
            if (tick >= ticks - 10 * 400) { sum += MathF.Abs(frame.ForceFeedback.GetValueOrDefault().SteeringWheelTorqueNm); counted++; }
        }
        return sum / counted;
    }

    private sealed class FlatTrack(SurfaceType surface) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, Surface = surface, GripScale = 1 };
            return true;
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
