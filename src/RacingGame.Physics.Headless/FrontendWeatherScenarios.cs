using System.Numerics;
using RacingGame.Frontend.Track;
using RacingGame.Frontend.Weather;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

// Météo et gomme sans moteur : extrêmes sec et pluie maximale, lissage monotone, bande droite de 100 m.
internal static class FrontendWeatherScenarios
{
    public static void Verify()
    {
        VerifyExtremes();
        VerifySmoothing();
        VerifyStraightStrip();
    }

    private static bool Near(float a, float b) => MathF.Abs(a - b) < 1e-5f;

    private static void VerifyExtremes()
    {
        WeatherLookState sec = WeatherLookModel.Compute(new WeatherInputs(0f, 0f, 0f));
        Require(Near(sec.SunFactor, 1f) && Near(sec.AmbientEnergyFactor, 1f) && Near(sec.BackgroundFactor, 1f), "météo : sec, facteurs d'énergie à 1");
        Require(Near(sec.AmbientColorWeight, 0f) && Near(sec.CloudWeight, 0f), "météo : sec, poids des couleurs nuls");
        Require(Near(sec.FogDensity, 1.06f / 2000f) && !sec.AdjustmentEnabled && Near(sec.AdjustmentSaturation, 1f) && Near(sec.OffRoadWetness, 0f),
            "météo : sec, visibilité 2000 m, sans ajustement");

        WeatherLookState wet = WeatherLookModel.Compute(new WeatherInputs(1f, 1f, 1f));
        Require(Near(wet.SunFactor, 0.2f) && Near(wet.AmbientEnergyFactor, 0.88f) && Near(wet.BackgroundFactor, 0.55f), "météo : pluie maximale, facteurs d'énergie");
        Require(Near(wet.FogDensity, 1.06f / 300f) && Near(wet.AdjustmentSaturation, 0.65f) && wet.AdjustmentEnabled && Near(wet.OffRoadWetness, 1f),
            "météo : pluie maximale, visibilité 300 m, saturation 0,65, sol mouillé");
        Require(Near(wet.AmbientColorWeight, 0.55f) && Near(wet.CloudWeight, 1f), "météo : pluie maximale, poids des couleurs");

        // Cas de référence du contrat : nuages lissés g = 0,5.
        WeatherLookState half = WeatherLookModel.Compute(new WeatherInputs(0.5f, 0f, 0f));
        Require(Near(half.SunFactor, 0.6f) && Near(half.AmbientEnergyFactor, 0.94f) && Near(half.BackgroundFactor, 0.775f) && Near(half.AmbientColorWeight, 0.275f)
            && Near(half.CloudWeight, 0.5f) && Near(half.AdjustmentSaturation, 0.825f), "météo : g = 0,5, facteurs du contrat");

        WeatherInputs none = WeatherLookModel.Target(false, 1f, 100f, 1f);
        WeatherInputs full = WeatherLookModel.Target(true, 1f, 100f, 1f);
        Require(none == default && full == new WeatherInputs(1f, 1f, 1f), "météo : cible sans instantané nulle, pluie maximale saturée");
        Require(Near(WeatherLookModel.Target(true, 0.2f, 0f, 0f).Clouds, 0f), "météo : couverture du préréglage sec = 0");
    }

    private static void VerifySmoothing()
    {
        WeatherInputs current = default, target = new(1f, 0.8f, 1f);
        float previous = 0f;
        for (int i = 0; i < 600; i++)
        {
            current = WeatherLookModel.Smooth(current, target, 1.0 / 60.0);
            Require(current.Clouds >= previous && current.Clouds <= target.Clouds, $"lissage : non monotone à l'image {i}");
            previous = current.Clouds;
        }
        Require(Near(current.Clouds, 1f) && Near(current.Rain, 0.8f), "lissage : convergence vers la cible");
    }

    private static void VerifyStraightStrip()
    {
        RoadAlignment road = new([new RoadFrame(0f, Vector3.Zero, new Vector2(1f, 0f), 0f, 0f),
            new RoadFrame(100f, new Vector3(100f, 0f, 0f), new Vector2(1f, 0f), 0f, 0f)], []);
        const int quads = 10;
        List<TrackTriangle> triangles = [];
        for (int i = 0; i < quads; i++)
        {
            Vector3 a = new(i * 10f, -4f, 0f), b = new((i + 1) * 10f, -4f, 0f), c = new((i + 1) * 10f, 4f, 0f), d = new(i * 10f, 4f, 0f);
            triangles.Add(new(a, b, c, SurfaceMaterialId.Asphalt, 1f));
            triangles.Add(new(a, c, d, SurfaceMaterialId.Asphalt, 1f));
        }
        RubberOverlayMesh mesh = RubberOverlayGeometry.Build(triangles, road);
        Require(mesh.Indices.Length == quads * 6, $"gomme : {mesh.Indices.Length} indices (attendu {quads * 6})");
        Require(mesh.Positions.Length == (quads + 1) * 2, $"gomme : {mesh.Positions.Length} sommets (attendu {(quads + 1) * 2})");
        Require(mesh.Normals.Length == mesh.Positions.Length && mesh.Uvs.Length == mesh.Positions.Length, "gomme : tableaux de tailles différentes");
        Require(mesh.Positions.Distinct().Count() == mesh.Positions.Length, "gomme : sommet en double");
        Require(mesh.Indices.All(i => i >= 0 && i < mesh.Positions.Length), "gomme : indice hors tableau");
        Require(mesh.Uvs.Max(u => u.X) <= 100f + 1e-3f && mesh.Uvs.Min(u => u.X) >= -1e-3f, "gomme : station hors de la bande");

        (int w, int h) = RubberOverlayGeometry.FoldedSize(20000, 3);
        Require(w == 16384 && h == 6, $"gomme : repliement {w}x{h} (attendu 16384x6)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
