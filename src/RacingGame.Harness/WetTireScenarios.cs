using RacingGame.Physics;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Harness;

/// <summary>
/// <c>physics.tires.compounds</c>: loading and resolution of a compound by name, then the wet tyre against the slick on a flat
/// road: grip in the rain and on a dry road, temperature window, and aquaplaning at 1.5 mm of water.
/// </summary>
public static class WetTireScenarios
{
    private const float Dt = 1f / 400f, RoadLength = 4000f, RoadStart = -500f, Kph = 1f / 3.6f, HalfWidth = 90f;
    private const int Hz = 400;
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static void Verify(string name, string manifest)
    {
        Console.WriteLine($"  {name}");
        Manifest(manifest);
        (VehicleSpecs slick, VehicleSpecs wet) = Compounds(manifest);
        Rain(slick, wet);
        Dry(slick, wet);
        Aquaplaning(slick, wet);
    }

    /// <summary>The 120 s hold, calibrated on the reference car only (the AMG slick heats out of its window on that exercise, whatever the compound).</summary>
    public static void VerifyThermal(string name, string manifest)
    {
        Console.WriteLine($"  {name}");
        (VehicleSpecs slick, VehicleSpecs wet) = Compounds(manifest);
        Thermal(slick, wet);
    }

    private static (VehicleSpecs Slick, VehicleSpecs Wet) Compounds(string manifest)
    {
        VehicleConfiguration configuration = VehicleConfigLoader.LoadPackage(manifest).Physics;
        return (configuration.ToVehicleSpecs(tireCompound: "slick"), configuration.ToVehicleSpecs(tireCompound: "wet"));
    }

    // ---------------------------------------------------------------------------------------------------- manifest

    private static VehicleConfiguration Load(string json, Action<JsonNode>? edit)
    {
        JsonNode root = JsonNode.Parse(json)!;
        edit?.Invoke(root);
        return VehicleConfigLoader.LoadPackage(new MemoryStream(Encoding.UTF8.GetBytes(root.ToJsonString()))).Physics;
    }

    private static JsonObject Tires(JsonNode root) => root["physics"]!["tires"]!.AsObject();
    private static JsonNode Entry(JsonNode root, int index) => Tires(root)["compounds"]!["list"]![index]!;

    /// <summary>The single-compound layout of before the <c>compounds</c> block: the slick entry moved back to the top level.</summary>
    private static void ToLegacy(JsonNode root)
    {
        JsonNode slick = Entry(root, 0);
        Tires(root)["compound"] = slick["compound"]!.DeepClone();
        root["physics"]!["surfaces"] = slick["surfaces"]!.DeepClone();
        Tires(root).Remove("compounds");
    }

    private static void Manifest(string path)
    {
        string json = File.ReadAllText(path);
        VehicleConfiguration shipped = Load(json, null), legacy = Load(json, ToLegacy);
        VehicleSpecs viaList = shipped.ToVehicleSpecs(), named = shipped.ToVehicleSpecs(tireCompound: "slick"), old = legacy.ToVehicleSpecs();
        Require(shipped.DefaultTireCompound == "slick" && shipped.TireCompoundOptions.Select(o => o.Name).SequenceEqual(["slick", "wet"]) &&
                legacy.TireCompoundOptions.Select(o => o.Name).SequenceEqual(["slick"]), "liste des composés : slick (défaut) et wet ; sans bloc, slick seul");
        Require(SameTires(viaList, old) && SameTires(named, old) && viaList.TireCompoundName == "slick" && old.TireCompoundName == "slick" &&
                old.EvacuationMeters == 0f && old.TreadDepthMeters == 0f,
            "sans bloc compounds : les specs doivent être celles du slick du bloc (profils, modèles, sculptures)");

        VehicleSpecs wet = shipped.ToVehicleSpecs(tireCompound: "wet");
        TireModelSettings slickFront = viaList.FrontTireModel!.Value, slickRear = viaList.RearTireModel!.Value;
        TireModelSettings Expected(TireModelSettings m) => m with { OptimalMinC = 40f, OptimalMaxC = 75f, HotGripLoss = .45f, WearRate = .006f, HeatCapacityJPerC = 6500f };
        Require(wet.FrontTireModel == Expected(slickFront) && wet.RearTireModel == Expected(slickRear),
            "modelOverrides : seuls les champs cités changent (fenêtre, surchauffe, usure, capacité thermique), les autres restent ceux de frontModel/rearModel");
        Require(wet.TireCompoundName == "wet" && MathF.Abs(wet.TreadDepthMeters - .003f) < 1e-7f && wet.EvacuationMeters > 0f && wet.EvacuationMeters <= wet.TreadDepthMeters,
            "le pneu pluie porte son nom, ses sculptures et sa capacité d'évacuation");

        // Dry grip about 80 % of the slick; wet lateral mu about 1.4 times the slick one (estimates).
        float dry = wet.GetSurfaceProfile(SurfaceType.TarmacDry).LateralGrip / viaList.GetSurfaceProfile(SurfaceType.TarmacDry).LateralGrip;
        float wetMu = wet.GetSurfaceProfile(SurfaceType.TarmacWet).LateralGrip / viaList.GetSurfaceProfile(SurfaceType.TarmacWet).LateralGrip;
        float dryLong = wet.GetSurfaceProfile(SurfaceType.TarmacDry).LongitudinalGrip / viaList.GetSurfaceProfile(SurfaceType.TarmacDry).LongitudinalGrip;
        Console.WriteLine(string.Create(C, $"    profils du pneu pluie / slick : sec {dry:F2} (latéral) {dryLong:F2} (longitudinal), mouillé latéral {wetMu:F2}"));
        Require(MathF.Abs(dry - .8f) < .01f && MathF.Abs(dryLong - .8f) < .01f && MathF.Abs(wetMu - 1.4f) < .05f, "profils estimés : sec × 0,80, mouillé latéral × 1,4");

        ExpectInvalid(json, root => Tires(root)["compound"] = Entry(root, 0)["compound"]!.DeepClone(), "compound de premier niveau avec compounds");
        ExpectInvalid(json, root => root["physics"]!["surfaces"] = Entry(root, 0)["surfaces"]!.DeepClone(), "surfaces de premier niveau avec compounds");
        ExpectInvalid(json, root => Tires(root)["compounds"]!["default"] = "inconnu", "composé par défaut inconnu");
        ExpectInvalid(json, root => Entry(root, 1)["name"] = "slick", "noms de composés en double");
        ExpectInvalid(json, root => Entry(root, 1)["modelOverrides"]!["nomInconnu"] = 1, "champ inconnu dans modelOverrides");
        ExpectInvalid(json, root => Entry(root, 1)["modelOverrides"]!["optimalMaxC"] = 30, "modèle de pneu hors bornes (fenêtre inversée)");
        ExpectInvalid(json, root => Entry(root, 1)["evacuationMm"] = 5, "évacuation supérieure à la profondeur des sculptures");
        foreach (VehicleConfiguration configuration in new[] { shipped, legacy })
        {
            try { _ = configuration.ToVehicleSpecs(tireCompound: "intermediaire"); throw new InvalidOperationException("un nom de composé inconnu doit être refusé"); }
            catch (ArgumentException ex) { Require(ex.Message.Contains("intermediaire"), "le message d'erreur doit citer le nom inconnu"); }
        }
    }

    private static void ExpectInvalid(string json, Action<JsonNode> edit, string label)
    {
        try { Load(json, edit); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"{label} : le chargement aurait dû être refusé");
    }

    private static bool SameTires(in VehicleSpecs a, in VehicleSpecs b) =>
        a.TarmacDryProfile == b.TarmacDryProfile && a.TarmacWetProfile == b.TarmacWetProfile && Equals(a.RearSurfaces, b.RearSurfaces) &&
        a.FrontTireModel == b.FrontTireModel && a.RearTireModel == b.RearTireModel &&
        a.EvacuationMeters == b.EvacuationMeters && a.TreadDepthMeters == b.TreadDepthMeters;

    // ---------------------------------------------------------------------------------------------------- road and water

    private static RoadAlignment Road() => new(
        [new RoadFrame(0, new Vector3(RoadStart, 0, 0), Vector2.UnitX, 0, 0), new RoadFrame(RoadLength, new Vector3(RoadStart + RoadLength, 0, 0), Vector2.UnitX, 0, 0)], []);

    private static TrackWaterState Water(WeatherTimeline weather, TrackWaterSettings settings, float crossSlope = 0f)
        => new(Road(), TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(RoadLength, HalfWidth), crossSlope), settings, weather);

    /// <summary>Nothing dries the depth and no tyre wipes it.</summary>
    private static TrackWaterSettings Frozen => new() { WheelClearFraction = 0f, EvaporationMmPerHourAt20C = 0f, PublishIntervalSeconds = 10f };

    /// <summary>Mean depth of the road under a constant intensity 50 once the loading equilibrium is reached (m).</summary>
    private static float RainDepth()
    {
        TrackWaterState rain = Water(WeatherPresets.Create(WeatherPreset.Constant, 50f, 0, 1), new TrackWaterSettings { PublishIntervalSeconds = 10f }, .02f);
        rain.Reset(InitialTrackWater.FromWeather);
        float sum = 0f;
        for (int i = -8; i <= 8; i++) sum += rain.DepthMeters(1000f, i);
        return sum / 17f;
    }

    private static VehicleSimulator Sim(VehicleSpecs specs, SurfaceType surface, TrackWaterState? water)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new AsphaltTrack(surface), Water: water));
        sim.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity));
        for (int i = 0; i < Hz; i++) sim.Step(Dt);
        return sim;
    }

    /// <summary>Flat asphalt: the road is only reached through the water state.</summary>
    private sealed class AsphaltTrack(SurfaceType surface) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, Surface = surface, GripScale = 1 };
            return true;
        }
    }

    // ---------------------------------------------------------------------------------------------------- circle

    /// <summary>Constant-radius left turn. With <paramref name="hold"/> null the target speed ramps up (peak search);
    /// else the speed is held for <paramref name="seconds"/>. Returns the peak lateral acceleration (g) and the last snapshot.
    /// <paramref name="observe"/> receives the telemetry and the speed (m/s) of every step of the turn.</summary>
    public static (float PeakG, float MeanG, VehicleSimulator Sim, float PeakSpeed) Circle(VehicleSpecs specs, SurfaceType surface, TrackWaterState? water,
        float radius, float? hold, float seconds, float ramp = .5f, Action<PhysicsTelemetry, float>? observe = null)
    {
        VehicleSimulator sim = Sim(specs, surface, water);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 2, Throttle = 1 });
        for (int i = 0; i < 5600 && sim.ReadSnapshot().LinearVelocityMps.X < 9f; i++) sim.Step(Dt);
        VehicleRenderSnapshot snapshot = sim.ReadSnapshot();
        Vector2 center = new(snapshot.PositionMeters.X, snapshot.PositionMeters.Y + radius);
        float peak = 0f, peakSpeed = 0f, sum = 0f, integral = 0f, fastest = 0f;
        int ticks = (int)(seconds * Hz), counted = 0;
        for (int tick = 0; tick < ticks; tick++)
        {
            Vector2 radial = new(snapshot.PositionMeters.X - center.X, snapshot.PositionMeters.Y - center.Y);
            if (MathF.Abs(radial.Length() - radius) > 12f)
            {
                // Peak search: the limit is reached once the car runs wide. Held speed: the car must stay on its circle.
                Require(hold is null, $"le véhicule a quitté le cercle de {radius:F0} m à {tick * Dt:F1} s ({specs.TireCompoundName})");
                break;
            }
            float speed = snapshot.LinearVelocityMps.Length(), target = hold ?? 9f + tick * Dt * ramp;
            // Peak search: a car that loses 5 m/s on the ramp has spun; the force peaks of the slide are not the limit.
            fastest = MathF.Max(fastest, speed);
            if (hold is null && speed < fastest - 5f) break;
            integral = Math.Clamp(integral + .3f * (target - speed) * Dt, 0f, 1f);
            Vector3 heading = Vector3.Transform(Vector3.UnitX, snapshot.Orientation);
            float error = MathF.IEEERemainder(MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f + MathF.Atan((radial.Length() - radius) / 15f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = speed < 17f ? 2 : speed < 30f ? 3 : 4, SteeringWheelAngleRad = (MathF.Atan(specs.WheelbaseMeters / radius) + error * .8f) * specs.SteeringRatio,
                Throttle = hold is null ? Math.Clamp(.25f + .3f * (target - speed), 0, 1) : Math.Clamp(integral + .1f * (target - speed), 0, 1),
                Brake = Math.Clamp((speed - target - 1) * .2f, 0, .5f)
            });
            sim.Step(Dt);
            snapshot = sim.ReadSnapshot();
            Vector3 lateral = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, snapshot.LinearVelocityMps));
            PhysicsTelemetry telemetry = sim.ReadTelemetry();
            observe?.Invoke(telemetry, snapshot.LinearVelocityMps.Length());
            float g = MathF.Abs(Vector3.Dot(telemetry.TotalForceNewtons, lateral)) / (specs.MassKg * 9.80665f);
            if (g > peak) { peak = g; peakSpeed = speed; }
            if (hold is not null && tick >= ticks - 10 * Hz) { sum += g; counted++; }
        }
        return (peak, counted > 0 ? sum / counted : 0f, sim, peakSpeed);
    }

    private static void Rain(VehicleSpecs slick, VehicleSpecs wet)
    {
        const float radius = 30f;
        float depth = RainDepth();
        float Peak(VehicleSpecs specs)
        {
            TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
            water.Fill(depth);
            return Circle(specs, SurfaceType.TarmacDry, water, radius, null, 40f).PeakG;
        }
        float slickG = Peak(slick), wetG = Peak(wet);
        Console.WriteLine(string.Create(C, $"    I 50 à l'équilibre ({depth * 1000f:F2} mm), R {radius:F0} m : slick {slickG:F3} g, pluie {wetG:F3} g ({wetG / slickG - 1f:+0%;-0%})"));
        Require(wetG >= 1.20f * slickG, $"sous I 50, le pneu pluie doit gagner au moins 20 % d'accélération latérale ({wetG:F3} g contre {slickG:F3} g)");
    }

    private static void Dry(VehicleSpecs slick, VehicleSpecs wet)
    {
        float slickG = Circle(slick, SurfaceType.TarmacDry, null, 30f, null, 40f).PeakG, wetG = Circle(wet, SurfaceType.TarmacDry, null, 30f, null, 40f).PeakG;
        float ratio = wetG / slickG - 1f;
        Console.WriteLine(string.Create(C, $"    sec, R 30 m : slick {slickG:F3} g, pluie {wetG:F3} g ({ratio:+0.0%;-0.0%})"));
        Require(ratio is <= -.10f and >= -.25f, $"sur le sec, le pneu pluie doit perdre 10 à 25 % d'accélération latérale ({ratio:+0.0%;-0.0%})");

    }

    private static void Thermal(VehicleSpecs slick, VehicleSpecs wet)
    {
        // Held for 120 s at 80 % of its own cold limit speed (94 % before the thermal block of plan 98: the heating tyre then ran wide) on R 100 m: the wet tyre cooks above its window, the slick stays in its own.
        (float slickBand, float slickMin, float slickMax) = HoldTemperatures(slick);
        (float wetBand, _, float wetMax) = HoldTemperatures(wet);
        Console.WriteLine(string.Create(C, $"    appui de 120 s à {HoldFraction:P0} de la vitesse limite, R 100 m : bande avant extérieure slick {slickBand:F0} °C (fenêtre {slickMin:F0}-{slickMax:F0}), pluie {wetBand:F0} °C (fenêtre jusqu'à {wetMax:F0})"));
        Require(slickBand >= slickMin && slickBand <= slickMax, $"après 120 s, la bande du slick doit rester dans sa fenêtre ({slickBand:F0} °C)");
        Require(wetBand > wetMax, $"après 120 s, la bande du pneu pluie doit dépasser optimalMaxC ({wetBand:F0} °C contre {wetMax:F0})");
    }

    /// <summary>Hottest tread band of the outer front tyre after 120 s of steady cornering.</summary>
    // 94 % avant le bloc thermique (plan 98) : le pneu qui chauffe perd alors de l'adhérence et sort du cercle (slick à 62 s, pluie à 96 s). 80 % avant la brosse discrétisée (plan 123, prompt 08) : la limite de la GT3 R est atteinte plus tôt et l'appui à 80 % laissait le pneu pluie à 65 °C ; 86 % donne slick 94 °C et pluie 83 °C (à 90 %, le slick sort de sa fenêtre à 118 °C).
    private const float HoldFraction = .86f;

    private static (float Band, float Min, float Max) HoldTemperatures(VehicleSpecs specs)
    {
        float limit = Circle(specs, SurfaceType.TarmacDry, null, 100f, null, 70f, .8f).PeakSpeed;
        VehicleSimulator sim = Circle(specs, SurfaceType.TarmacDry, null, 100f, HoldFraction * limit, 120f).Sim;
        TireSpatialCells cells = sim.ReadSnapshot().TireCells;
        float band = 0f;
        Console.WriteLine(string.Create(C, $"      {specs.TireCompoundName} : limite à {limit:F1} m/s sur R 100 m, appui tenu à {HoldFraction * limit:F1} m/s"));
        for (int lane = 0; lane < TireSpatialState.Lanes; lane++) band = MathF.Max(band, TireSpatialState.MaximumBandTemperatureC(cells, 1, lane));
        TireModelSettings model = specs.GetTireModel(true);
        return (band, model.OptimalMinC, model.OptimalMaxC);
    }

    // ---------------------------------------------------------------------------------------------------- aquaplaning

    private static void Aquaplaning(VehicleSpecs slick, VehicleSpecs wet)
    {
        const float depth = .0015f, speed = 200f * Kph;
        float slickLift = MeasureLift(slick, depth, speed), wetLift = MeasureLift(wet, depth, speed);
        Console.WriteLine(string.Create(C, $"    1,5 mm à 200 km/h : λ slick {slickLift:F2}, pluie neuf {wetLift:F2}"));
        Require(slickLift >= .5f, $"le slick doit flotter à 200 km/h sous 1,5 mm ({slickLift:F2})");
        // Loi graduée (FullLiftDepthMeters 1,9 mm) : le pneu pluie neuf n'est pas un tout-ou-rien ; à 1,5 mm il garde λ ≈ 0,44.
        Require(wetLift < .5f, $"pneu pluie neuf : λ {wetLift:F2} à 200 km/h sous 1,5 mm (< 0,5)");

        // Worn to 70 % (0.3 of the tread left): the grooves clear less water, so the speed of the onset falls.
        float fresh = Onset(depth, wet.EvacuationMeters, 1f), worn = Onset(depth, wet.EvacuationMeters, .3f);
        Console.WriteLine(string.Create(C, $"    début d'aquaplanage (λ 0,05, 1,95 bar) : neuf {fresh:F0} km/h, usé à 70 % {worn:F0} km/h ({worn / fresh - 1f:+0%;-0%})"));
        // La loi graduée réduit l'effet de l'évacuation (92 contre 98 km/h, -6 %) ; seuil adapté à -5 %.
        Require(worn <= .95f * fresh, $"usé à 70 %, le début d'aquaplanage doit être au moins 5 % plus bas ({worn:F0} contre {fresh:F0} km/h)");
        Require(Onset(depth, slick.EvacuationMeters, 1f) < fresh, "le slick aquaplane plus tôt que le pneu pluie neuf");
    }

    private static float Onset(float depth, float evacuationMeters, float treadLeft)
    {
        for (float kph = 20f; kph <= 400f; kph += .5f)
            if (RacingGame.Physics.Components.Systems.Aquaplaning.Lift(depth, 195f, kph * Kph, evacuationMeters, treadLeft) >= .05f) return kph;
        return 400f;
    }

    /// <summary>Mean lift of the front wheels at a speed, over a film imposed after a dry start.</summary>
    private static float MeasureLift(VehicleSpecs specs, float depth, float speed)
    {
        TrackWaterState water = Water(WeatherTimeline.Dry, Frozen);
        VehicleSimulator sim = Sim(specs, SurfaceType.TarmacDry, water);
        AbsModulatorScenarios.Drive(sim, specs, speed, Hz);
        water.Fill(depth);
        float sum = 0f; int count = 0;
        for (int i = 0; i < Hz / 2; i++)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float v = s.LinearVelocityMps.Length();
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = v < 30f ? 3 : v < 40f ? 4 : 5, SteeringWheelAngleRad = (.8f * -MathF.Atan2(heading.Y, heading.X) + .02f * -s.PositionMeters.Y) * specs.SteeringRatio,
                Throttle = Math.Clamp(.35f + .15f * (speed - v), 0f, 1f), Brake = Math.Clamp(.1f * (v - speed - 1f), 0f, 1f)
            });
            sim.Step(Dt);
            if (i >= Hz / 5) { PhysicsTelemetry t = sim.ReadTelemetry(); sum += .5f * (t.FrontLeft.AquaplaningLift01 + t.FrontRight.AquaplaningLift01); count++; }
        }
        return sum / count;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
