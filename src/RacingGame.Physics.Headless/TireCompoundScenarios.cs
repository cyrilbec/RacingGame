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

        // Values of the surfaces before the migration (absolute coefficients on each surface).
        SurfacePhysicsProfile legacyDry = new(1.85f, 2.20f, 8f * (MathF.PI / 180f), 0.014f, 0f, 0f, 0f, 0f)
        {
            LoadSensitivity = 0.15f, LateralRelaxationLengthMeters = 0.27f, StaticGripMultiplier = 1.1f,
            LongitudinalSlipStiffness = 25f, LateralSlidingGripFraction = 0.72f, SlidingVelocityScaleMps = 5f,
            TractionSlip = new(0.15f, 0.80f), BrakeSlip = new(0.16f, 0.73f),
            // Plan 07, Prompt 04: the shipped values follow the racing-slick Mz(alpha) curve (peak angle growing with the load, trail decay exponent 3).
            PeakSlipAngleLoadExponent = 0.3f, PneumaticTrail = new(0.034f, 0.2f, 3f, -0.12f)
        };
        // Plan 20 (calage mouillé) : grips longitudinal et latéral mouillés recalés ; la migration doit reproduire ces valeurs.
        SurfacePhysicsProfile legacyWet = new(0.555f, 0.682f, 6f * (MathF.PI / 180f), 0.02f, 0.002f, 23f, 0f, 0f)
        {
            LateralRelaxationLengthMeters = 0.27f, LongitudinalSlipStiffness = 25f,
            LateralSlidingGripFraction = 0.82f, SlidingVelocityScaleMps = 4f,
            TractionSlip = new(0.15f, 0.70f), BrakeSlip = new(0.15f, 0.65f),
            PneumaticTrail = new(0.034f, 0.2f, 3f, -0.12f)
        };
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
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacWet, false).LateralGrip, 1.5f * 0.31f), "grip latéral arrière mouillé = composé × multiplicateur");
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacWet, false).RollingResistance, 0.02f * 1.428571f), "traînée arrière mouillée = composé × multiplicateur");
        Require(Near(split.GetSurfaceProfile(SurfaceType.TarmacDry, true).LateralGrip, 2.20f), "le compound arrière ne doit pas toucher l’avant");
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
