using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Physics.Components.Aero;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 110, prompt 07 : essai A5 (docs/plans/110-aero-sillage/contrat-calibrage-aero.md). Une voiture suit un meneur identique à 10 et 20 m
/// (écart nez-queue, distance de centre à centre = écart + 4,7 m) :
/// perte d'appui totale et gain de traînée mesurés au solveur, comparés aux bornes sourcées de la catégorie.
/// </summary>
internal static class AeroWakeCalibration
{
    private const float Dt = 1f / 400f;
    /// <summary>Longueur de voiture retenue (m) : GT3 4,6 à 4,8, IndyCar 4,9.</summary>
    private const float BodyLengthMeters = 4.7f;

    internal readonly record struct Band(float Min10, float Max10, float Min20, float Max20, string Source);

    /// <summary>Perte d'appui (fraction) à 10 et 20 m, et gain de traînée (fraction), pour une voiture suivant une voiture identique.</summary>
    internal static (float Loss10, float Loss20, float DragGain10, float DragGain20, float ScxM2) Measure(VehicleSpecs specs, float speedMps)
    {
        VehicleSimulator car = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        (float down, float drag, float scx) Run(AeroWake wake)
        {
            AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new Vector3(speedMps, 0, 0));
            VehicleStepResult result = ((IVehicleStepSource)car).Advance(Dt, default, wake);
            AeroTelemetry aero = car.ReadTelemetry().Aero!.Value;
            return (aero.FrontDownforceNewtons + aero.RearDownforceNewtons, aero.DragNewtons, result.DragAreaM2);
        }
        var clean = Run(AeroWake.CleanAir);
        AeroWakeSettings settings = new();
        float area = specs.Aerodynamics!.Body!.AreaM2;
        float Loss(float gap, out float dragGain)
        {
            float centerGap = gap + BodyLengthMeters; // écart nez-queue + une longueur de voiture = distance de centre à centre
            float Deficit(float x) => AeroWakeField.Deficit(new Vector3(-x, 0, 0), default, new Vector3(speedMps, 0, 0), area, clean.scx, settings);
            var wake = Run(new AeroWake(1f, 1f, Deficit(centerGap - specs.FrontAxleOffsetMeters), Deficit(centerGap),
                Deficit(centerGap - specs.RearAxleOffsetMeters)));
            dragGain = 1f - wake.drag / clean.drag;
            return 1f - wake.down / clean.down;
        }
        float l10 = Loss(10f, out float g10), l20 = Loss(20f, out float g20);
        return (l10, l20, g10, g20, clean.scx);
    }

    /// <summary>Bornes de perte d'appui (fraction) par voiture ; confiance estimate sauf mention. Voir docs/aerodynamics.md, « Calibrage du sillage ».</summary>
    private static readonly Dictionary<string, (float Speed, Band Band)> Bands = new()
    {
        // Monoplace : FIA, voitures F1 2019-2021 (35 % à 20 m, 44 à 47 % à 10 m), transposées à l'IndyCar (kit conventionnel), estimate.
        ["indycar_2026_road"] = (69f, new(.35f, .50f, .25f, .38f, "FIA/Racecar Engineering/Red Bull 2021, transposé")),
        // GT3 et Cup : aucune donnée publiée, estimation de catégorie (voitures à appui modéré, aileron arrière et splitter).
        ["2024_porsche_992_gt3_r"] = (55.6f, new(.10f, .25f, .06f, .16f, "estimation de catégorie GT3")),
        ["mercedes_amg_gt3"] = (55.6f, new(.10f, .25f, .06f, .16f, "estimation de catégorie GT3")),
        ["porsche_992_gt3_cup"] = (50f, new(.08f, .22f, .05f, .14f, "estimation de catégorie Cup")),
    };

    /// <summary>Mesure et borne la perte d'appui et le gain de traînée d'une voiture de <see cref="Bands"/>.</summary>
    internal static void Check(string id, VehicleSpecs specs)
    {
        (float speed, Band band) = Bands[id];
        var m = Measure(specs, speed);
        Console.WriteLine($"  ~ {id} : S·Cx {m.ScxM2:F3} m², perte d'appui {m.Loss10 * 100:F1} % à 10 m et {m.Loss20 * 100:F1} % à 20 m, gain de traînée {m.DragGain10 * 100:F1} % et {m.DragGain20 * 100:F1} %");
        if (m.Loss10 < band.Min10 || m.Loss10 > band.Max10 || m.Loss20 < band.Min20 || m.Loss20 > band.Max20)
            throw new InvalidOperationException($"{id} : perte d'appui {m.Loss10:P1} / {m.Loss20:P1} hors de [{band.Min10:P0}-{band.Max10:P0}] / [{band.Min20:P0}-{band.Max20:P0}] ({band.Source})");
    }
}
