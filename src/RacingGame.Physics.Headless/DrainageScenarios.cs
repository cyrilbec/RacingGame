using RacingGame.Harness;
using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

internal static class DrainageScenarios
{
    public static void Verify()
    {
        Format();
        SyntheticBasin();
        UniformFallback();
        WaterBlock();
    }

    /// <summary>2 % plane falling to the right (height = 0.02 y) with a flat-floored round pit.</summary>
    private sealed class PitTerrain(float slope, float pitX, float pitY, float radius, float floorDepth) : ITrackQuery
    {
        public bool TryQuery(in Vector3 p, out TrackSurfaceSample sample)
        {
            float dx = p.X - pitX, dy = p.Y - pitY;
            float height = dx * dx + dy * dy < radius * radius ? slope * pitY - floorDepth : slope * p.Y;
            sample = new() { HeightMeters = height, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, GripScale = 1f };
            return true;
        }
    }

    private static RoadAlignment StraightRoad(float length) => new(
        [new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(length, new(length, 0, 0), Vector2.UnitX, 0, 0)], []);

    private static (TrackDrainageMap Map, int Station, int Lateral) BuildBasin(float basinMillimeters)
    {
        const float slope = .02f, radius = 1f, halfWidth = 12f;
        RoadAlignment road = StraightRoad(200f);
        RoadGridLayout layout = TrackDrainageMap.CreateLayout(road.Length, halfWidth);
        float step = 2 * halfWidth / (layout.LateralCells - 1);
        int centerStation = layout.StationCells / 2, centerLateral = 60;
        float pitY = -halfWidth + centerLateral * step;
        // Water leaves through the first downhill node outside the pit: the basin holds floor-to-threshold depth.
        float exitDistance = MathF.Ceiling(radius / step) * step;
        float depth = basinMillimeters / 1000f + slope * exitDistance;
        TrackDrainageMap map = TrackDrainageMap.Build(road, new PitTerrain(slope, centerStation * layout.LengthMeters / layout.StationCells, pitY, radius, depth), halfWidth);
        return (map, centerStation, centerLateral);
    }

    private static void SyntheticBasin()
    {
        (TrackDrainageMap map, int s0, int l0) = BuildBasin(10f);
        int laterals = map.Layout.LateralCells;
        int At(int ds, int dl) => (s0 + ds) * laterals + l0 + dl;
        float centre = map.CapacityMeters[At(0, 0)];
        Require(MathF.Abs(centre - .010f) <= .0005f, $"cuvette de 10 mm : capacité au centre {centre * 1000:F2} mm");
        foreach ((int ds, int dl, string where) in new[] { (0, 8, "à 2 m en amont"), (0, -8, "à 2 m en aval"), (4, 0, "à 2 m le long de la route"), (-4, 0, "à 2 m en arrière"), (0, 30, "à 7 m en amont") })
        {
            float outside = map.CapacityMeters[At(ds, dl)];
            Require(outside < .0001f, $"capacité {where} : {outside * 1000:F3} mm (attendu nulle)");
        }
        float total = 0; foreach (float value in map.CapacityMeters) total += value > .0001f ? 1 : 0;
        Require(total < 80, $"cuvette de 2 m de diamètre : {total} cellules remplies (attendu moins de 80)");
        foreach (int dl in new[] { -40, -20, 20, 33 })
        {
            float lateral = map.SlopeLateral[At(30, dl)], along = map.SlopeStation[At(30, dl)];
            Require(MathF.Abs(lateral - .02f) <= .002f, $"pente latérale hors cuvette ({dl} cellules) : {lateral:F4} (attendu 0,02 ± 0,002)");
            Require(MathF.Abs(along) <= .002f, $"pente longitudinale hors cuvette : {along:F4} (attendu 0)");
        }
        Require(MathF.Abs(map.SlopeLateral[At(0, 0)]) <= .002f && MathF.Abs(map.SlopeStation[At(0, 0)]) <= .002f, "surface remplie plane au centre de la cuvette");
        Require(map.Material[At(0, 0)] == (byte)SurfaceMaterialId.Asphalt, "matériau relevé sous la cellule");
        var again = BuildBasin(10f);
        Require(again.Map.ContentHash().AsSpan().SequenceEqual(map.ContentHash()), "construction déterministe");
        float deep = BuildBasin(30f).Map.CapacityMeters[At(0, 0)];
        Require(deep == TrackDrainageMap.MaxCapacityMeters || MathF.Abs(deep - .030f) <= .0005f, $"cuvette de 30 mm : {deep * 1000:F2} mm");
    }

    private static void Format()
    {
        (TrackDrainageMap map, _, _) = BuildBasin(10f);
        using MemoryStream stream = new();
        map.Write(stream);
        byte[] bytes = stream.ToArray();
        TrackDrainageMap back = TrackDrainageMap.Read(new MemoryStream(bytes));
        Require(back.Layout == map.Layout, "dimensions relues");
        float quantumCapacity = TrackDrainageMap.MaxCapacityMeters / ushort.MaxValue, quantumSlope = 1f / short.MaxValue;
        for (int i = 0; i < map.CapacityMeters.Length; i++)
            Require(MathF.Abs(back.CapacityMeters[i] - map.CapacityMeters[i]) <= quantumCapacity && MathF.Abs(back.SlopeStation[i] - map.SlopeStation[i]) <= quantumSlope &&
                MathF.Abs(back.SlopeLateral[i] - map.SlopeLateral[i]) <= quantumSlope && back.Material[i] == map.Material[i], $"cellule {i} différente après relecture");
        Require(back.ContentHash().AsSpan().SequenceEqual(map.ContentHash()), "empreinte stable après relecture");

        ExpectInvalid(() => TrackDrainageMap.Read(new MemoryStream(bytes[..(bytes.Length / 2)])), "fichier tronqué");
        ExpectInvalid(() => TrackDrainageMap.Read(new MemoryStream(bytes[..10])), "en-tête tronqué");
        ExpectInvalid(() => TrackDrainageMap.Read(new MemoryStream([])), "fichier vide");
        byte[] version = (byte[])bytes.Clone(); version[4] = 2;
        ExpectInvalid(() => TrackDrainageMap.Read(new MemoryStream(version)), "version inconnue");
        byte[] signature = (byte[])bytes.Clone(); signature[0] = (byte)'X';
        ExpectInvalid(() => TrackDrainageMap.Read(new MemoryStream(signature)), "signature invalide");
        byte[] size = (byte[])bytes.Clone(); size[14] ^= 1;
        ExpectInvalid(() => TrackDrainageMap.Read(new MemoryStream(size)), "dimensions incohérentes");
    }

    private static void UniformFallback()
    {
        RoadGridLayout layout = TrackDrainageMap.CreateLayout(100f, 12f);
        TrackDrainageMap uniform = TrackDrainageMap.Uniform(layout);
        int laterals = layout.LateralCells, middle = layout.StationCells / 2 * laterals;
        Require(uniform.CapacityMeters[middle + 10] == 0f && MathF.Abs(uniform.SlopeLateral[middle + 10] - .02f) <= 1e-4f &&
            MathF.Abs(uniform.SlopeLateral[middle + laterals - 10] + .02f) <= 1e-4f && uniform.SlopeStation[middle] == 0f,
            "repli uniforme : pas de cuvette, dévers qui s'écarte de l'axe");
        Require(uniform.ContentHash().Length == 32, "empreinte du repli");
    }

    private static void WaterBlock()
    {
        StagePackage Read(string water) => StagePackage.Read(_ => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "{\"schemaVersion\":1,\"displayName\":\"x\",\"route\":\"route.json\",\"terrain\":\"terrain.bin\",\"visual\":\"v.glb\"," +
            "\"timing\":{\"spawnStationMeters\":1,\"startStationMeters\":5,\"finishStationMeters\":190,\"checkpointsMeters\":[100],\"gateHalfWidthMeters\":7.5,\"gateHalfHeightMeters\":4}" +
            water + "}")));
        StagePackage.WaterDefinition? declared = Read(",\"water\":{\"map\":\"water.bin\",\"halfWidthMeters\":12}").Water;
        Require(declared is { Map: "water.bin", HalfWidthMeters: 12f } && Read("").Water is null, "bloc water lu, absent = null");
        foreach ((string block, string label) in new[] { (",\"water\":{\"map\":\"../water.bin\",\"halfWidthMeters\":12}", "chemin hors du dossier"),
            (",\"water\":{\"map\":\"water.json\",\"halfWidthMeters\":12}", "extension .json"), (",\"water\":{\"map\":\"water.bin\",\"halfWidthMeters\":0}", "largeur nulle")})
        {
            bool refused = false;
            try { Read(block); } catch (InvalidDataException) { refused = true; }
            Require(refused, $"bloc water refusé : {label}");
        }
    }

    public static void Sebring(StageSetup stage)
    {
        TrackDrainageMap map = stage.Drainage;
        float length = stage.Course.Road.Length;
        Require(MathF.Abs(map.Layout.LengthMeters - length) <= .01f && map.Layout.HalfWidthMeters == DrainageMapStats.HalfWidthMeters, "carte de Sebring : dimensions de la route");
        StageSetup dry = new(stage.Course, stage.Terrain);
        Require(dry.Drainage is { } fallback && fallback.Layout.HalfWidthMeters == StageSetup.DefaultDrainageHalfWidthMeters && ReferenceEquals(dry.Drainage, fallback) &&
            fallback.CapacityMeters[0] == 0f, "stage sans bloc water : repli uniforme");
        DrainageMapStats.Stats stats = DrainageMapStats.Measure(map);
        Console.WriteLine($"  drainage Sebring : {map.Layout.StationCells}x{map.Layout.LateralCells}, cuvettes > 2 mm {stats.Pools}, capacité p50/p95/max {stats.CapacityP50 * 1000:F3}/{stats.CapacityP95 * 1000:F2}/{stats.CapacityMax * 1000:F1} mm, dévers médian {stats.MedianCrossSlope * 100:F2} %");
        Require(stats.CapacityMax > 0f, "carte de Sebring absente (repli uniforme)");
        Require(stats.CapacityP50 < .0005f, $"capacité médiane {stats.CapacityP50 * 1000:F3} mm (attendu < 0,5 mm)");
        Require(stats.Pools >= 1 && stats.CapacityMax > DrainageMapStats.PoolThresholdMeters, $"cuvettes > 2 mm : {stats.Pools} (attendu au moins une)");
        Require(stats.MedianCrossSlope is >= .005f and <= .04f, $"dévers médian {stats.MedianCrossSlope * 100:F2} % (attendu entre 0,5 et 4 %)");
    }

    private static void ExpectInvalid(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"Drainage : {label} aurait dû lever InvalidDataException.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Drainage : {message}");
    }
}
