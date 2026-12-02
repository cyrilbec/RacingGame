using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics.Headless;

/// <summary>physics.tires.compounds[slick].compound: the compound carries the rubber (grip, slip response, drag) per axle and the surfaces
/// only scale it. The migrated Porsche must resolve to the profiles it had when the surfaces carried absolute values.</summary>
internal static class TireCompoundScenarios
{
    private const float Tolerance = 1e-5f;

    public static void Verify(string manifestPath)
    {
        string manifest = File.ReadAllText(manifestPath);
        VehicleSpecs shipped = Load(manifest, null);

        // Plan 31, prompt 19 : le profil attendu se déduit du composé slick du manifeste (valeurs de l'avant) et des surfaces qu'il déclare,
        // plus de valeurs littérales d'un réglage ; la migration reste vérifiée (le profil résolu égale composé × surface).
        JsonNode slick = JsonNode.Parse(manifest)!["physics"]!["tires"]!["compounds"]!["list"]![0]!;
        SurfacePhysicsProfile legacyDry = Expected(slick, "tarmacDry");
        SurfacePhysicsProfile legacyWet = Expected(slick, "tarmacWet");
        Require(shipped.RearSurfaces is null, "sans compound arrière, l’arrière doit partager les profils avant");
        foreach (bool front in new[] { true, false })
        {
            Same(shipped.GetSurfaceProfile(SurfaceType.TarmacDry, front), legacyDry, $"sec ({(front ? "avant" : "arrière")})");
            Same(shipped.GetSurfaceProfile(SurfaceType.TarmacWet, front), legacyWet, $"mouillé ({(front ? "avant" : "arrière")})");
        }
        Require(SurfaceCatalog.Default.Get(SurfaceType.Gravel).PeakFriction == .60f,
            "le gravier utilise le catalogue au lieu du repli sur le véhicule");

        // A rear compound of its own reaches the rear profiles only, with the surface multipliers applied to it.
        VehicleSpecs split = Load(manifest, root =>
            SlickCompound(root)["rear"] = JsonNode.Parse(
                """{ "longitudinalGrip": 2.0, "lateralGrip": 1.5, "peakSlipAngleDegrees": 9, "rollingResistance": 0.02 }"""));
        Require(split.RearSurfaces is not null, "un compound arrière explicite doit produire des profils arrière");
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacDry, false).LateralGrip, 1.5f), "grip latéral arrière sec");
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacWet, false).LateralGrip, 1.5f * (float)slick["surfaces"]!["tarmacWet"]!["lateralGripMultiplier"]!), "grip latéral arrière mouillé = composé × multiplicateur");
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacWet, false).RollingResistance, 0.02f * (float)slick["surfaces"]!["tarmacWet"]!["rollingResistanceMultiplier"]!), "traînée arrière mouillée = composé × multiplicateur");
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacDry, true).LateralGrip, legacyDry.LateralGrip), "le compound arrière ne doit pas toucher l’avant");
        Require(TireConstantsScenarios.Launch(shipped, SurfaceType.TarmacDry) != TireConstantsScenarios.Launch(split, SurfaceType.TarmacDry),
            "le composé arrière n’est pas pris en compte par le solveur");

        foreach (string bad in new[] { """{ "lateralGrip": 1.5, "peakSlipAngleDegrees": 9 }""", """{ "longitudinalGrip": 2, "lateralGrip": 1.5 }""" })
        {
            try
            {
                Load(manifest, root => SlickCompound(root)["rear"] = JsonNode.Parse(bad));
                throw new InvalidOperationException("un compound sans grip ou sans angle de glisse doit être refusé");
            }
            catch (InvalidDataException) { }
        }
    }

    /// <summary>Profil attendu sur une surface : champ de la surface s'il y est déclaré, sinon champ du composé avant ; multiplicateurs appliqués aux grips et à la traînée.</summary>
    private static SurfacePhysicsProfile Expected(JsonNode slick, string surfaceName)
    {
        JsonNode front = slick["compound"]!["front"]!, surface = slick["surfaces"]![surfaceName]!;
        float Of(string key) => (float?)surface[key] ?? (float?)front[key] ?? 0f;
        float Mult(string key) => (float?)surface[key] ?? 1f;
        JsonNode traction = surface["tractionSlip"] ?? front["tractionSlip"]!, brake = surface["brakeSlip"] ?? front["brakeSlip"]!, trail = front["pneumaticTrail"]!;
        return new SurfacePhysicsProfile(
            (float)front["longitudinalGrip"]! * Mult("longitudinalGripMultiplier"), (float)front["lateralGrip"]! * Mult("lateralGripMultiplier"),
            Of("peakSlipAngleDegrees") * (MathF.PI / 180f), (float)front["rollingResistance"]! * Mult("rollingResistanceMultiplier"),
            (float?)surface["waterDepthMeters"] ?? 0f, (float?)surface["aquaplaningSpeedMps"] ?? 0f, 0f, 0f)
        {
            LoadSensitivity = Of("loadSensitivity"), LateralRelaxationLengthMeters = Of("lateralRelaxationLengthMeters"),
            StaticGripMultiplier = Of("staticGripMultiplier"), LongitudinalSlipStiffness = Of("longitudinalSlipStiffness"),
            LateralSlidingGripFraction = Of("lateralSlidingGripFraction"), SlidingVelocityScaleMps = Of("slidingVelocityScaleMps"),
            PeakSlipAngleLoadExponent = Of("peakSlipAngleLoadExponent"),
            TractionSlip = new((float)traction["peakSlipRatio"]!, (float)traction["spinningGripFraction"]!),
            BrakeSlip = new((float)brake["peakSlipRatio"]!, (float)brake["lockedGripFraction"]!),
            PneumaticTrail = new((float)trail["nominalMeters"]!, (float)trail["loadExponent"]!, (float)trail["decayExponent"]!, (float)trail["slidingTrailFraction"]!)
        };
    }

    private static void Same(in SurfacePhysicsProfile actual, in SurfacePhysicsProfile expected, string label)
    {
        Require(Near(actual.LongitudinalGrip, expected.LongitudinalGrip) && Near(actual.LateralGrip, expected.LateralGrip) &&
                Near(actual.PeakSlipAngleRadians, expected.PeakSlipAngleRadians) && Near(actual.RollingResistance, expected.RollingResistance) &&
                Near(actual.WaterDepthMeters, expected.WaterDepthMeters) && Near(actual.AquaplaningSpeedMps, expected.AquaplaningSpeedMps) &&
                Near(actual.LoadSensitivity, expected.LoadSensitivity) && Near(actual.LateralRelaxationLengthMeters, expected.LateralRelaxationLengthMeters) &&
                Near(actual.StaticGripMultiplier, expected.StaticGripMultiplier) && Near(actual.LongitudinalSlipStiffness, expected.LongitudinalSlipStiffness) &&
                Near(actual.LateralSlidingGripFraction, expected.LateralSlidingGripFraction) && Near(actual.SlidingVelocityScaleMps, expected.SlidingVelocityScaleMps) &&
                Near(actual.PeakSlipAngleLoadExponent, expected.PeakSlipAngleLoadExponent) &&
                actual.TractionSlip == expected.TractionSlip && actual.BrakeSlip == expected.BrakeSlip && actual.PneumaticTrail == expected.PneumaticTrail,
            $"le profil {label} migré diffère de celui d’avant le composé : attendu {Dump(expected)}, observé {Dump(actual)}");
    }

    private static string Dump(in SurfacePhysicsProfile p) =>
        $"[long {p.LongitudinalGrip:G9}, lat {p.LateralGrip:G9}, pk {p.PeakSlipAngleRadians:G5}, rr {p.RollingResistance:G5}, eau {p.WaterDepthMeters:G5}, aqua {p.AquaplaningSpeedMps:G5}, load {p.LoadSensitivity:G5}, relax {p.LateralRelaxationLengthMeters:G5}, static {p.StaticGripMultiplier:G5}, lslip {p.LongitudinalSlipStiffness:G5}, slide {p.LateralSlidingGripFraction:G5}, vslide {p.SlidingVelocityScaleMps:G5}, pkexp {p.PeakSlipAngleLoadExponent:G5}, trac {p.TractionSlip}, brake {p.BrakeSlip}, trail {p.PneumaticTrail}]";

    /// <summary>The <c>compound</c> object of the slick entry of <c>physics.tires.compounds</c>.</summary>
    private static JsonNode SlickCompound(JsonNode root) => root["physics"]!["tires"]!["compounds"]!["list"]![0]!["compound"]!;

    private static bool Near(float a, float b) => MathF.Abs(a - b) <= Tolerance * MathF.Max(1f, MathF.Abs(b));

    private static VehicleSpecs Load(string manifest, Action<JsonNode>? edit)
    {
        JsonNode root = JsonNode.Parse(manifest)!;
        edit?.Invoke(root);
        return VehicleConfigLoader.LoadPackage(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString())))
            .Physics.ToVehicleSpecs();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
