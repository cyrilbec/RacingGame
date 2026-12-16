using RacingGame.Physics;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>
/// Behavioural target sheet of the car (steady lateral g, braking, lap time). The TARGETS are public-source ESTIMATES for a GT3
/// car on slicks, not measurements: the scenario prints the gap to them and never asserts them.
/// What it asserts are regression GUARDS around the values measured on the Porsche 992 when the sheet was introduced, so that
/// tyre work cannot move the behaviour unnoticed; a guard is tightened or moved only deliberately, together
/// with the sheet. Set RACINGGAME_TIRE_TARGET_REPORT=1 to print the measures without asserting (report mode).
/// </summary>
public static class TireTargetSheetScenarios
{
    private const float G = 9.80665f;

    /// <summary>Per speed: estimated GT3 target band of the held lateral acceleration (g) and the guard around the current measure.</summary>
    internal static readonly (float Kph, float TargetMin, float TargetMax, float GuardMin, float GuardMax)[] Lateral =
        [(80f, 1.6f, 2.2f, 1.35f, 1.65f), (150f, 2.0f, 2.7f, 1.50f, 1.80f), (220f, 2.4f, 3.3f, 1.63f, 1.93f)];
    /// <summary>Full-pedal ABS stop from 250 to 80 km/h: estimated target (m, s) and guard (m, s) around the current measure.</summary>
    internal static readonly (float TargetMinM, float TargetMaxM, float TargetMinS, float TargetMaxS, float GuardMinM, float GuardMaxM, float GuardMinS, float GuardMaxS) Braking =
        (85f, 135f, 2.0f, 3.2f, 105f, 131f, 2.35f, 2.9f);
    /// <summary>Sebring lap (s, 5.84 km, dry): estimated target band for an optimised GT3 lap, guard on the quasi-static reference (deterministic). À RECALIBRER : bandes héritées de l'ancien circuit (4.909 km) ; la garde vaut pour le quasi-statique mesuré de Sebring (120.9 s) et la cible n'est qu'indicative.</summary>
    internal static readonly (float TargetMin, float TargetMax, float GuardMin, float GuardMax) Sebring = (95f, 112f, 117f, 126f);

    private static bool ReportMode => Environment.GetEnvironmentVariable("RACINGGAME_TIRE_TARGET_REPORT") == "1";

    private static VehicleSpecs Smooth(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        return specs;
    }

    private static void Conclude(string name, string part) =>
        Console.WriteLine(ReportMode ? $"INFO  fiche cible {name}, {part} (mode rapport)" : $"PASS  fiche cible {name}, {part} dans les gardes (écarts aux cibles estimées affichés)");

    public static void VerifyGripAndBraking(string name, VehicleSpecs specs)
    {
        bool report = ReportMode;
        specs = Smooth(specs);

        float previousG = 0f;
        foreach ((float kph, float tMin, float tMax, float gMin, float gMax) in Lateral)
        {
            float g = SteadyLateralG(specs, kph / 3.6f, out float radius);
            Console.WriteLine($"  {name} : {kph:F0} km/h, g latéral établi {g:F2} (rayon {radius:F0} m), cible estimée {tMin:F1} à {tMax:F1} ({Gap(g, tMin, tMax)}), garde {gMin:F2} à {gMax:F2}");
            Require(report || (g >= gMin && g <= gMax), $"{kph:F0} km/h : g latéral établi {g:F2} hors de la garde {gMin:F2} à {gMax:F2}");
            Require(report || g > previousG, $"{kph:F0} km/h : le g latéral établi ({g:F2}) doit croître avec la vitesse (appui aéro), précédent {previousG:F2}");
            previousG = g;
        }

        (float meters, float seconds) = CalibrationScenarios.BrakingBetween(specs, 250f / 3.6f, 80f / 3.6f);
        Console.WriteLine($"  {name} : freinage 250 à 80 km/h {meters:F0} m en {seconds:F2} s (décélération moyenne {(250f - 80f) / 3.6f / seconds / G:F2} g), " +
            $"cible estimée {Braking.TargetMinM:F0} à {Braking.TargetMaxM:F0} m ({Gap(meters, Braking.TargetMinM, Braking.TargetMaxM)}) et {Braking.TargetMinS:F1} à {Braking.TargetMaxS:F1} s ({Gap(seconds, Braking.TargetMinS, Braking.TargetMaxS)})");
        Require(report || (meters >= Braking.GuardMinM && meters <= Braking.GuardMaxM && seconds >= Braking.GuardMinS && seconds <= Braking.GuardMaxS),
            $"freinage 250 à 80 km/h : {meters:F0} m en {seconds:F2} s hors de la garde ({Braking.GuardMinM:F0} à {Braking.GuardMaxM:F0} m, {Braking.GuardMinS:F2} à {Braking.GuardMaxS:F2} s)");
        Conclude(name, "appui et freinage");
    }

    public static void VerifySebringLap(string name, VehicleSpecs specs, StageSetup sebring, string id)
    {
        bool report = ReportMode;
        specs = Smooth(specs);
        DriverCapability capability = AiDriverScenarios.CapabilityOf(id, in specs);
        OptimalLapResult lap = OptimalLapSearch.Run(sebring, in specs, capability,
            new OptimalLapOptions { LineBlends = [.6f], MaxIterations = 2, Clock = new VirtualClock() });
        Console.WriteLine($"  {name} : Sebring, tour {lap.LapSeconds:F1} s (régulier {lap.RegularSeconds:F1} s, quasi-statique {lap.QuasiStaticSeconds:F1} s), " +
            $"cible estimée {Sebring.TargetMin:F0} à {Sebring.TargetMax:F0} s ({Gap((float)lap.LapSeconds, Sebring.TargetMin, Sebring.TargetMax)}), garde quasi-statique {Sebring.GuardMin:F0} à {Sebring.GuardMax:F0} s");
        Require(report || (lap.Valid && lap.QuasiStaticSeconds >= Sebring.GuardMin && lap.QuasiStaticSeconds <= Sebring.GuardMax),
            $"Sebring : tour valide {lap.Valid}, référence quasi-statique {lap.QuasiStaticSeconds:F1} s hors de la garde {Sebring.GuardMin:F0} à {Sebring.GuardMax:F0} s");
        Conclude(name, "tour de Sebring");
    }

    private static string Gap(float value, float min, float max) =>
        value < min ? $"{min - value:F2} sous la bande" : value > max ? $"{value - max:F2} au-dessus de la bande" : "dans la bande";

    /// <summary>Highest lateral acceleration held for 2 s on a circle at <paramref name="speed"/>: the radius shrinks by 8 % until the car cannot hold it.</summary>
    private static float SteadyLateralG(VehicleSpecs specs, float speed, out float radius)
    {
        float best = 0f;
        radius = 0f;
        float r = speed * speed / (1.0f * G);
        for (int step = 0; step < 24; step++, r *= .92f)
        {
            (float g, _, _, _, bool held) = CalibrationScenarios.SteadyCorner(specs, r, speed);
            if (!held) break;
            if (g > best) { best = g; radius = r; }
        }
        return best;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
