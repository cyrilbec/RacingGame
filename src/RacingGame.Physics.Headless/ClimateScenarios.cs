using RacingGame.Frontend.Sky;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : climat » : cas de référence de docs/plans/91-saisons-road-atlanta/contrat-climat.md. Échoue tant que ClimateModel n'est pas écrit.
internal static class ClimateScenarios
{
    public static void Verify()
    {
        // Température : tMax 30, tMin 20, hr 6.
        double[] tMax = Enumerable.Repeat(30.0, 12).ToArray(), tMin = Enumerable.Repeat(20.0, 12).ToArray();
        Abs(ClimateModel.Temperature(30, 20, 15, 6), 30, 1e-4, "h = 15");
        Abs(ClimateModel.Temperature(30, 20, 6, 6), 20, 1e-4, "h = 6");
        Abs(ClimateModel.Temperature(30, 20, 10.5, 6), 25, 1e-4, "h = 10,5");
        Abs(ClimateModel.Monthly(tMax, 100), 30, 1e-9, "tMax constant interpolé");
        Abs(ClimateModel.Monthly(tMin, 360), 20, 1e-9, "tMin constant interpolé (décembre vers janvier)");

        // Interpolation mensuelle, 15 janvier (jour 15) vers 15 février (jour 46) : 31 jours.
        double[] jf = { 10, 20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        Abs(ClimateModel.Monthly(jf, 15), 10, 1e-9, "15 janvier = valeur de janvier");
        Abs(ClimateModel.Monthly(jf, 46), 20, 1e-9, "15 février = valeur de février");
        // NB contrat : « 13,33 » ne correspond pas à (30 − 15)/(46 − 15) = 0,484 ; on vérifie la définition (linéaire entre les deux 15), soit 14,84.
        Abs(ClimateModel.Monthly(jf, 30), 10 + 10.0 * 15 / 31, 0.05, "30 janvier");
        double[] circular = { 10, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 20 };
        Abs(ClimateModel.Monthly(circular, 365), 20 + (10 - 20) * 16.0 / 31, 0.05, "31 décembre, circulaire vers janvier");

        // Préréglage : pRain 0 donne Dry quel que soit le tirage.
        for (int i = 0; i < 100; i++)
            Require(ClimateModel.ProposePreset(0, i / 100.0) == WeatherPreset.Dry, $"pRain 0 : Dry (u1 = {i / 100.0})");
        // Seuils : 0,25 pRain, 0,6 pRain, pRain.
        Require(ClimateModel.ProposePreset(0.4, 0.05) == WeatherPreset.Constant, "pRain 0,4, u1 0,05 : Constant");
        Require(ClimateModel.ProposePreset(0.4, 0.15) == WeatherPreset.SettlingRain, "pRain 0,4, u1 0,15 : SettlingRain");
        Require(ClimateModel.ProposePreset(0.4, 0.30) == WeatherPreset.PassingShower, "pRain 0,4, u1 0,30 : PassingShower");
        Require(ClimateModel.ProposePreset(0.4, 0.50) == WeatherPreset.Dry, "pRain 0,4, u1 0,50 : Dry");

        // Déterminisme du tirage.
        (double a1, double a2) = ClimateModel.Draw("road_atlanta", 172, 7);
        (double b1, double b2) = ClimateModel.Draw("road_atlanta", 172, 7);
        Require(a1 == b1 && a2 == b2, "même graine, même jour, même circuit : même tirage");
        Require(a1 is >= 0 and < 1 && a2 is >= 0 and < 1, "tirage dans [0, 1[");
        Require(ClimateModel.ProposePreset(0.5, "road_atlanta", 172, 7) == ClimateModel.ProposePreset(0.5, "road_atlanta", 172, 7),
            "même graine, même jour, même circuit : même proposition");
        (double c1, double c2) = ClimateModel.Draw("road_atlanta", 173, 7);
        Require(c1 != a1 || c2 != a2, "un autre jour donne un autre tirage");

        // Brume matinale, hr 6.
        Abs(ClimateModel.MorningFogFactor(6, 6), 1, 1e-9, "brume, h = hr");
        Abs(ClimateModel.MorningFogFactor(8, 6), 0.5, 1e-9, "brume, h = hr + 2");
        Abs(ClimateModel.MorningFogFactor(10, 6), 0, 1e-9, "brume, h = hr + 4");
        Abs(ClimateModel.MorningFogFactor(5, 6), 1, 1e-9, "brume, h = hr − 1");
        Abs(ClimateModel.MorningFogFactor(7, 6), 1, 1e-9, "brume, h = hr + 1");
        Abs(ClimateModel.MorningFogFactor(4, 6), 0, 1e-9, "brume, h = hr − 2");

        // Air chaud.
        Abs(ClimateModel.HeatHaze01(35, 1, 60), 1, 1e-9, "T = 35, soleil 60°");
        Abs(ClimateModel.HeatHaze01(35, 0, -5), 0, 1e-9, "T = 35, soleil −5° (disque éteint)");
        Abs(ClimateModel.HeatHaze01(35, 1, -5), 0, 1e-9, "T = 35, soleil −5° (sin e négatif)");
        Abs(ClimateModel.HeatHaze01(18, 1, 60), 0, 1e-9, "T = 18 : 0");

        // Brume et limpidité (prompt 10) : densité × sqrt(β/0,08) · (1 + 9F) ; mode 0 (échelle 1) inchangé au bit près.
        var weather = new RacingGame.Frontend.Weather.WeatherInputs(0.3f, 0.2f, 0f);
        float baseFog = RacingGame.Frontend.Weather.WeatherLookModel.Compute(weather).FogDensity;
        Require(RacingGame.Frontend.Weather.WeatherLookModel.Compute(weather, 1f).FogDensity == baseFog, "mode 0 : densité inchangée");
        Abs(ClimateModel.FogScale(0.08, 1), 10, 1e-9, "brume à hr, β 0,08 : × 10");
        Abs(ClimateModel.FogScale(0.08, 0), 1, 1e-9, "sans brume, β 0,08 : × 1");
        Abs(ClimateModel.FogScale(0.32, 0), 2, 1e-9, "β 0,32 : × 2");
        float foggy = RacingGame.Frontend.Weather.WeatherLookModel.Compute(weather, (float)ClimateModel.FogScale(0.08, 1)).FogDensity;
        Abs(foggy / baseFog, 10, 1e-4, "densité × 10 un jour de brume à hr");
        Require(ClimateModel.IsFogDay(31, 31, 0.99) && !ClimateModel.IsFogDay(0, 31, 0), "jour de brume : u2 < fogDays / jours du mois");
    }

    private static void Abs(double actual, double expected, double tolerance, string what) =>
        Require(Math.Abs(actual - expected) <= tolerance, $"{what} : {actual} au lieu de {expected} (± {tolerance})");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("climat : " + message);
    }
}
