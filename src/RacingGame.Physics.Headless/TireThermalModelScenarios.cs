using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>Checks of the three-node tyre thermal model against the numerical cases of contrat-thermique.md.</summary>
internal static class TireThermalModelScenarios
{
    private const int Wheel = 0;

    private static TireModelSettings Reference() => TireModelSettings.Generic with
    {
        HeatCapacityJPerC = 9600f,
        NominalPressureBar = 1.4f,
        Thermal = new TireThermalSettings
        {
            SurfaceHeatCapacityJPerC = 1200f, GasHeatCapacityJPerC = 40f, HysteresisLossFraction = .25f,
            SurfaceToBulkWPerC = 480f, BulkToGasWPerC = 24f, GasToAirWPerC = 4f,
            SurfaceAirWPerC = 24f, SurfaceAirWPerCPerMps = 0f, BulkAirWPerC = 12f, BulkAirWPerCPerMps = 0f,
            RoadWPerC = 60f, ColdPressureBar = 1.4f,
        },
    };

    public static void Hysteresis()
    {
        float power = TireThermalModel.HysteresisPowerW(.25f, 40f, .2f, 4000f, 1000f, 3000f, 250000f, 400000f, 200000f);
        Console.WriteLine($"  hystérésis de référence {power:F3} W");
        Require(MathF.Abs(power - 2787.5f) <= .01f, $"hystérésis de référence 2787,5 W attendue, obtenu {power:F3} W");
    }

    public static void ThreeNodeStep()
    {
        TireSpatialState tire = new();
        TireModelSettings settings = Reference();
        tire.SetTemperatures(Wheel, 50f, 40f, 30f);
        tire.Step(Wheel, .01f, 20f, 0f, 0f, 0f, 0f, 0f, 4000f, 1f, 0f, settings, 0f, 1000f);
        (string Name, float Got, float Want)[] checks =
        [
            ("cellule hors contact", tire.Temperature(Wheel, 0, 4), 49.954f),
            ("secteur 0 épaule", tire.Temperature(Wheel, 0, 0), 49.848549f),
            ("secteur 0 centre", tire.Temperature(Wheel, 1, 0), 49.887979f),
            ("secteur 1 épaule", tire.Temperature(Wheel, 0, 1), 49.938182f),
            ("masse", tire.CarcassTemperature(Wheel), 40.006333f),
            ("air intérieur", tire.GasTemperature(Wheel), 30.05f),
            ("pression", tire.PressureBar(Wheel), 1.482733f),
        ];
        string failures = "";
        foreach ((string name, float got, float want) in checks)
        {
            Console.WriteLine($"  {name} {got:F6} (attendu {want:F6})");
            if (MathF.Abs(got - want) > 1e-4f) failures += $" {name} {got:F6} au lieu de {want:F6};";
        }
        Require(failures.Length == 0, "pas à trois nœuds hors contrat :" + failures);
    }

    public static void Blankets()
    {
        TireModelSettings settings = Reference();
        TireSpatialState tire = new();
        tire.Reset(20f, settings, settings, 80f, 80f);
        for (int wheel = 0; wheel < 4; wheel++)
        {
            Require(MathF.Abs(tire.MeanTemperature(wheel) - 80f) < 1e-3f && MathF.Abs(tire.CarcassTemperature(wheel) - 80f) < 1e-3f &&
                    MathF.Abs(tire.GasTemperature(wheel) - 80f) < 1e-3f,
                $"couverture 80 °C : surface, masse et air à 80 (roue {wheel} : {tire.MeanTemperature(wheel):F2} / {tire.CarcassTemperature(wheel):F2} / {tire.GasTemperature(wheel):F2})");
            Require(MathF.Abs(tire.PressureBar(wheel) - 1.893928f) < 1e-4f,
                $"couverture 80 °C : pression 1,893928 bar attendue, obtenu {tire.PressureBar(wheel):F6}");
        }
        tire.Reset(20f, settings, settings);
        Require(MathF.Abs(tire.PressureBar(0) - 1.4f) < 1e-4f && MathF.Abs(tire.GasTemperature(0) - 20f) < 1e-3f,
            $"sans couverture à 20 °C : pression 1,4 bar attendue, obtenu {tire.PressureBar(0):F6}");
    }

    public static void NoBlockIdentical()
    {
        TireModelSettings settings = TireModelSettings.Generic;
        Require(settings.Thermal is null, "les réglages de ce contrôle ne doivent pas porter de bloc thermal");
        TireSpatialState a = new(), b = new();
        for (int tick = 0; tick < 1000; tick++)
        {
            float slip = .05f + .1f * MathF.Sin(tick * .01f);
            a.Step(Wheel, .0025f, 20f, 30f, 90f, slip, .08f, 30000f, 4200f, 1f, 0f, settings, .01f, 0f);
            b.Step(Wheel, .0025f, 20f, 30f, 90f, slip, .08f, 30000f, 4200f, 1f, 0f, settings, .01f, 5000f);
        }
        for (int lane = 0; lane < TireSpatialState.Lanes; lane++)
        for (int sector = 0; sector < TireSpatialState.Sectors; sector++)
            Require(BitConverter.SingleToInt32Bits(a.Temperature(Wheel, lane, sector)) == BitConverter.SingleToInt32Bits(b.Temperature(Wheel, lane, sector)),
                $"sans bloc thermal, la cellule {lane}/{sector} ne doit pas dépendre de l'hystérésis");
        Require(BitConverter.SingleToInt32Bits(a.CarcassTemperature(Wheel)) == BitConverter.SingleToInt32Bits(b.CarcassTemperature(Wheel)) &&
                BitConverter.SingleToInt32Bits(a.PressureBar(Wheel)) == BitConverter.SingleToInt32Bits(b.PressureBar(Wheel)),
            "sans bloc thermal, masse et pression ne doivent pas dépendre de l'hystérésis");
        Require(a.MeanTemperature(Wheel) > 21f, "le glissement doit avoir échauffé la bande");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
