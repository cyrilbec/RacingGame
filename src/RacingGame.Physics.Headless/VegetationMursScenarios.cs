using System.Numerics;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Aucune couronne d'arbre ne traverse un mur (<c>obstacles.json</c>) : sur une piste en ville, tout l'espace roulant est entre les murs.
/// Correction des données : <c>tools/content/trackside/clear_canopies.py</c>.
/// </summary>
internal static class VegetationMursScenarios
{
    private const float ToleranceMeters = 0.05f;

    private readonly record struct Wall(Vector2 Center, Vector2 Right, Vector2 Front, float HalfThickness, float HalfLength);

    public static void Verify(string stageId)
    {
        IContentStore store = new DirectoryContentStore(GameHostScenarios.FindClientRoot());
        using JsonDocument obstacles = SceneJson.Open(store, stageId, "obstacles.json")!;
        Wall[] walls = [.. obstacles.RootElement.EnumerateArray().Select(o =>
            new Wall(Flat(o, "center"), Flat(o, "right"), Flat(o, "front"), Half(o, "x"), Half(o, "z")))];

        Dictionary<(string, int), float> crowns = [];
        int crossing = 0;
        float worst = 0f;
        foreach (PlantInstance plant in VegetationLayout.Read(store, stageId))
        {
            if (!crowns.TryGetValue((plant.Species, plant.Variant), out float crown))
                crowns[(plant.Species, plant.Variant)] = crown =
                    GlbInfo.Read(store, $"vegetation/{plant.Species}/{plant.Species}_v{plant.Variant}.glb")!.Extra("LOD0", "crownRadiusM");
            float radius = crown * plant.Scale;
            Vector2 foot = new(plant.PositionMeters.X, plant.PositionMeters.Y);
            float nearest = float.MaxValue;
            foreach (Wall wall in walls)
            {
                Vector2 delta = foot - wall.Center;
                float across = MathF.Max(MathF.Abs(Vector2.Dot(delta, wall.Right)) - wall.HalfThickness, 0f);
                float along = MathF.Max(MathF.Abs(Vector2.Dot(delta, wall.Front)) - wall.HalfLength, 0f);
                nearest = MathF.Min(nearest, MathF.Sqrt(across * across + along * along));
            }
            float overflow = radius - nearest;
            if (plant.Scale > 0f && overflow > ToleranceMeters)
            {
                crossing++;
                worst = MathF.Max(worst, overflow);
            }
        }
        if (crossing > 0)
            throw new InvalidOperationException($"{stageId} : {crossing} couronnes traversent un mur (jusqu'à {worst:0.00} m)");
    }

    private static Vector2 Flat(JsonElement box, string key) =>
        new(box.GetProperty(key).GetProperty("x").GetSingle(), box.GetProperty(key).GetProperty("y").GetSingle());

    private static float Half(JsonElement box, string axis) => box.GetProperty("halfSize").GetProperty(axis).GetSingle();
}
