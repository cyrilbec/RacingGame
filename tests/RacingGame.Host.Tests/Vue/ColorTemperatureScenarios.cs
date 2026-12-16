using RacingGame.Physics;
using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Host.Tests;

// Contrôle « température de couleur » : le cœur est seul à convertir K en couleur ; le contrat et le JSON de description publient cette couleur (RVB linéaire 0 à 1).
internal static class ColorTemperatureScenarios
{
    public static void Verify(string stagesDirectory)
    {
        foreach (float kelvin in new[] { 1900f, 4000f, 5600f, 6500f })
        {
            Vector3 linear = ColorTemperature.ToLinear(kelvin);
            Vector3 srgb = ColorTemperature.ToSrgb(kelvin);
            Require(Near(linear, new(Decode(srgb.X), Decode(srgb.Y), Decode(srgb.Z))), $"{kelvin} K : linéaire = sRGB décodé");
            Require(new NightFixture("g", Vector3.Zero, 1, 1, 1, kelvin).Color == linear
                && new NightEmissiveMaterial("m", 1, kelvin, 1, []).Color == linear
                && new NightLightSource("g", "Point", Vector3.Zero, Vector3.UnitZ, 1, 60, kelvin, 60, false).Color == linear
                && new HeadlightsLook([], 1, 8, 28, 1, kelvin, []).Color == linear, $"{kelvin} K : le cœur publie la couleur de la fonction");
        }
        Vector3 white = ColorTemperature.ToLinear(6500f);
        Require(white.X >= 0.95f && white.Y >= 0.95f && white.Z >= 0.9f, $"6500 K ≈ blanc (obtenu {white})");
        Vector3 warm = ColorTemperature.ToLinear(1900f);
        Require(warm.X > warm.Y && warm.Y > warm.Z && warm.Z < 0.05f, $"1900 K orange (obtenu {warm})");

        // Contrat et JSON de description, sur les contenus réels : Color = ToLinear(ColorK), partout.
        string root = Path.GetDirectoryName(Path.GetFullPath(stagesDirectory))!;
        DirectoryContentStore store = new(root);
        int checkedCount = 0;
        foreach (string stage in Directory.GetDirectories(stagesDirectory).Select(Path.GetFileName).Where(n => n is not null && File.Exists(Path.Combine(stagesDirectory, n, "night_lights.json")))!)
        {
            StageSceneInfo scene = SessionInfoBuilder.StageScene(store, stage!) ?? throw new InvalidOperationException($"{stage} : description illisible");
            NightLightsInfo night = scene.NightLights;
            Require(night.Lights.All(n => n.Color == ColorTemperature.ToLinear(n.ColorK)) && night.Fixtures.All(n => n.Color == ColorTemperature.ToLinear(n.ColorK))
                && night.EmissiveMaterials.All(n => n.Color == ColorTemperature.ToLinear(n.ColorK)), $"{stage} : contrat, Color = couleur du cœur");
            using JsonDocument doc = JsonDocument.Parse(SceneDescriptionJson.Stage(scene, HostSceneDescriptions.FamilyName));
            JsonElement nl = doc.RootElement.GetProperty("nightLights");
            foreach ((string array, int count, Func<int, float> kelvin) in new (string, int, Func<int, float>)[]
                { ("lights", night.Lights.Count, i => night.Lights[i].ColorK), ("fixtures", night.Fixtures.Count, i => night.Fixtures[i].ColorK),
                  ("emissiveMaterials", night.EmissiveMaterials.Count, i => night.EmissiveMaterials[i].ColorK) })
            {
                JsonElement items = nl.GetProperty(array);
                Require(items.GetArrayLength() == count, $"{stage} : nightLights.{array}");
                for (int i = 0; i < count; i++) { Require(Near(Read(items[i]), ColorTemperature.ToLinear(kelvin(i))), $"{stage} : nightLights.{array}[{i}].color"); checkedCount++; }
            }
        }
        Require(checkedCount > 0, "aucune source de nuit contrôlée");
        int vehicles = 0;
        foreach (string? id in Directory.GetDirectories(Path.Combine(root, "vehicles")).Select(Path.GetFileName))
        {
            VehicleSceneInfo? scene = id is null ? null : SessionInfoBuilder.VehicleScene(store, id);
            if (scene?.Lamps?.Headlights is not { } head) continue;
            Require(head.Color == ColorTemperature.ToLinear(head.ColorK), $"{id} : phares, Color = couleur du cœur");
            using JsonDocument doc = JsonDocument.Parse(SceneDescriptionJson.Vehicle(scene));
            Require(Near(Read(doc.RootElement.GetProperty("lamps").GetProperty("headlights")), head.Color), $"{id} : lamps.headlights.color");
            vehicles++;
        }
        Require(vehicles > 0, "aucun véhicule à phares contrôlé");
    }

    private static Vector3 Read(JsonElement e) { JsonElement c = e.GetProperty("color"); return new(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()); }

    private static bool Near(Vector3 a, Vector3 b) => (a - b).Length() < 1e-5f;

    private static float Decode(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
