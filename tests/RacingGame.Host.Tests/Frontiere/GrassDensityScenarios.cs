using RacingGame.Physics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Host.Tests;

// Contrôle « densité de l'herbe » : le cœur est seul à porter la loi (paliers de distance) ; le contrat et le JSON de description la publient
// en table (GrassInfo.DensityByDistance) que les clients ne font qu'interpoler.
internal static class GrassDensityScenarios
{
    // Loi de référence, écrite ici indépendamment du cœur : palier lointain (9 m à 25 m, de 1 à 0,15) puis palier de bordure (28 m à 45 m, facteur de 1 à 0,06 / 0,15), rayon 50 m.
    private static double Smooth(double from, double to, double x)
    {
        double t = Math.Clamp((x - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static double Law(double meters) => (1 - 0.85 * Smooth(9, 25, meters)) * (1 - (1 - 0.06 / 0.15) * Smooth(28, 45, meters));

    public static void Verify(string stagesDirectory)
    {
        string root = Path.GetDirectoryName(Path.GetFullPath(stagesDirectory))!;
        DirectoryContentStore store = new(root);
        StageSceneInfo? scene = null;
        string stageId = "";
        foreach (string stage in Directory.GetDirectories(stagesDirectory).Select(Path.GetFileName).Where(n => n is not null)!)
        {
            scene = SessionInfoBuilder.StageScene(store, stage!);
            stageId = stage!;
            if (scene is not null) break;
        }
        Require(scene is not null, "aucune spéciale décrite");
        GrassInfo grass = scene!.Grass;
        IReadOnlyList<float> table = grass.DensityByDistance;
        Require(PresentationConstants.GrassDensityBoost == 1.08, "PresentationConstants.GrassDensityBoost attendu 1,08");
        Require(table.Count == SceneConstants.GrassDensitySamples && table.Count >= 2, $"{stageId} : {table.Count} échantillon(s) (attendu {SceneConstants.GrassDensitySamples})");
        Require(Math.Abs(grass.RadiusMeters - 50f) < 1e-6f, $"{stageId} : rayon {grass.RadiusMeters} (attendu 50)");

        // Échantillons : exactement la loi à leur distance (bornes 0 et rayon comprises).
        double worstSample = 0;
        for (int i = 0; i < table.Count; i++)
            worstSample = Math.Max(worstSample, Math.Abs(table[i] - Law(grass.RadiusMeters * i / (table.Count - 1.0))));
        Require(worstSample < 1e-5, $"{stageId} : un échantillon s'écarte de la loi de {worstSample:0.#####}");
        Require(Math.Abs(table[0] - 1) < 1e-6 && Math.Abs(table[^1] - Law(50)) < 1e-6, $"{stageId} : bornes {table[0]} et {table[^1]}");

        // Lecture client : interpolation linéaire de la table, tous les 0,25 m et aux paliers (0, 9, 25, 28, 45, 50 m), à 0,01 près de la loi.
        double worst = 0;
        List<double> probes = [0, 9, 25, 28, 45, 50, 8.99, 9.01, 24.99, 25.01, 27.99, 28.01, 44.99, 45.01];
        for (double d = 0; d <= 50; d += 0.25) probes.Add(d);
        foreach (double d in probes)
            worst = Math.Max(worst, Math.Abs(Interpolate(table, grass.RadiusMeters, d) - Law(d)));
        Require(worst < 0.01, $"{stageId} : la table interpolée s'écarte de la loi de {worst:0.#####} (> 0,01)");

        using JsonDocument doc = JsonDocument.Parse(SceneDescriptionJson.Stage(scene, HostSceneDescriptions.FamilyName));
        JsonElement json = doc.RootElement.GetProperty("grass").GetProperty("densityByDistance");
        Require(json.GetArrayLength() == table.Count, $"{stageId} : JSON, {json.GetArrayLength()} échantillon(s)");
        for (int i = 0; i < table.Count; i++) Require(json[i].GetSingle() == table[i], $"{stageId} : JSON, échantillon {i}");
        Require(!doc.RootElement.GetProperty("grass").TryGetProperty("farDensity", out _) && !doc.RootElement.GetProperty("grass").TryGetProperty("edgeEndMeters", out _),
            "JSON : paramètres de paliers encore publiés");
        Console.WriteLine($"    densité de l'herbe : {table.Count} échantillons sur {grass.RadiusMeters} m, écart max {worst:0.#####} à la loi (interpolée), {stageId}");
    }

    /// <summary>
    /// Variantes des zones d'herbe : table côté² publiée par l'hôte (quarts de tour 0 à 3, tous présents ; lacet dans [0, 2π[ ; décalage de tirage dans [0, 1[),
    /// stable d'une description à l'autre, recopiée telle quelle dans le JSON de description.
    /// </summary>
    public static void VerifyZoneVariants(string stagesDirectory)
    {
        string root = Path.GetDirectoryName(Path.GetFullPath(stagesDirectory))!;
        DirectoryContentStore store = new(root);
        string stage = Directory.GetDirectories(stagesDirectory).Select(Path.GetFileName)
            .First(n => n is not null && SessionInfoBuilder.StageScene(store, n) is not null)!;
        IReadOnlyList<GrassZoneVariant> variants = SessionInfoBuilder.StageScene(store, stage)!.Grass.ZoneVariants;
        int side = SceneConstants.GrassZoneVariantSide;
        Require(variants.Count == side * side, $"{stage} : {variants.Count} variantes (attendu {side * side})");
        Require(variants.All(v => v.QuarterTurns is >= 0 and <= 3) && variants.Select(v => v.QuarterTurns).Distinct().Count() == 4, $"{stage} : quarts de tour hors de 0 à 3 ou incomplets");
        Require(variants.All(v => v.YawRad >= 0f && v.YawRad < MathF.Tau && v.DrawOffset >= 0f && v.DrawOffset < 1f), $"{stage} : lacet ou décalage hors bornes");
        Require(variants.Distinct().Count() > side * side / 2, $"{stage} : variantes trop répétées");
        Require(variants.SequenceEqual(SessionInfoBuilder.StageScene(store, stage)!.Grass.ZoneVariants), $"{stage} : variantes instables");

        StageSceneInfo scene = SessionInfoBuilder.StageScene(store, stage)!;
        using JsonDocument doc = JsonDocument.Parse(SceneDescriptionJson.Stage(scene, HostSceneDescriptions.FamilyName));
        JsonElement json = doc.RootElement.GetProperty("grass").GetProperty("zoneVariants");
        Require(json.GetArrayLength() == variants.Count, $"{stage} : JSON, {json.GetArrayLength()} variante(s)");
        for (int i = 0; i < variants.Count; i++)
            Require(json[i].GetArrayLength() == 3 && json[i][0].GetSingle() == variants[i].QuarterTurns && json[i][1].GetSingle() == variants[i].YawRad
                && json[i][2].GetSingle() == variants[i].DrawOffset, $"{stage} : JSON, variante {i}");
        Console.WriteLine($"    zones d'herbe : {variants.Count} variantes ({side} × {side}), {stage}");
    }

    private static double Interpolate(IReadOnlyList<float> table, float radius, double meters)
    {
        double at = Math.Clamp(meters / radius, 0, 1) * (table.Count - 1);
        int low = Math.Min((int)at, table.Count - 1), high = Math.Min(low + 1, table.Count - 1);
        return table[low] + (table[high] - table[low]) * (at - low);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
