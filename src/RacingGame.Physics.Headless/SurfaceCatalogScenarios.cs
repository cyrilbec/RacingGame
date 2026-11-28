using System.Text;
using System.Text.Json.Nodes;
using System.Numerics;
using System.Reflection;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Surfaces;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

internal static class SurfaceCatalogScenarios
{
    public static void Verify(string vehiclePath)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "surfaces", "surfaces.json");
        SurfaceCatalog catalog = SurfaceCatalog.Load(path);
        Require(catalog.Get(SurfaceType.Grass).PeakFriction == .5f, "chargement du catalogue");
        foreach ((SurfaceMaterialId material, SurfaceType type) in new[]
        {
            (SurfaceMaterialId.Asphalt, SurfaceType.TarmacDry), (SurfaceMaterialId.Curb, SurfaceType.Curb),
            (SurfaceMaterialId.Grass, SurfaceType.Grass), (SurfaceMaterialId.Gravel, SurfaceType.Gravel),
            (SurfaceMaterialId.Sand, SurfaceType.Sand), (SurfaceMaterialId.Dirt, SurfaceType.Dirt),
            (SurfaceMaterialId.Snow, SurfaceType.Dirt), (SurfaceMaterialId.Ice, SurfaceType.Dirt)
        }) Require(FlatBvhTrackQuery.ToSurfaceType(material) == type, $"matériau {material}");

        JsonNode invalid = JsonNode.Parse(File.ReadAllText(path))!;
        invalid["grass"]!["roughnessLoadAmplitude"] = .26f;
        string temporary = Path.GetTempFileName();
        try
        {
            File.WriteAllText(temporary, invalid.ToJsonString());
            try { SurfaceCatalog.Load(temporary); throw new Exception("valeur hors bornes acceptée"); }
            catch (InvalidDataException) { }
        }
        finally { File.Delete(temporary); }

        JsonNode vehicle = JsonNode.Parse(File.ReadAllText(vehiclePath))!;
        vehicle["physics"]!["tires"]!["compounds"]!["list"]![0]!["surfaces"]!["gravel"] = new JsonObject();
        using MemoryStream bytes = new(Encoding.UTF8.GetBytes(vehicle.ToJsonString()));
        try { VehicleConfigLoader.LoadPackage(bytes); throw new Exception("ancien profil gravel accepté"); }
        catch (InvalidDataException ex) when (ex.Message.Contains("surfaces.json")) { }

        VerifyWetCurb(VehicleConfigLoader.LoadPackage(vehiclePath).Physics.ToVehicleSpecs());
    }

    private static void VerifyWetCurb(VehicleSpecs specs)
    {
        RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0),
            new RoadFrame(2, new Vector3(2, 0, 0), Vector2.UnitX, 0, 0)], []);
        RubberGrid grid = new(2, 2);
        grid.Rubber.Fill(1f);
        TrackRubberState rubber = new(road, grid, new());
        VehicleSimulator simulator = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.Curb), Rubber: rubber));
        MethodInfo apply = typeof(VehicleSimulator).GetMethod("ApplyRubber", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new Exception("ApplyRubber introuvable");
        foreach (float depth in new[] { 0f, .001f })
        {
            TrackSurfaceSample sample = new() { Surface = SurfaceType.Curb, MaterialId = SurfaceMaterialId.Curb,
                GripScale = 1f, WaterDepthMeters = depth };
            object[] args = [sample, new RoadProjection(0, 0, 0)];
            apply.Invoke(simulator, args);
            sample = (TrackSurfaceSample)args[0];
            float expected = rubber.GripFactor(SurfaceMaterialId.Curb, depth > 0f ? 1f : 0f, 0, 0);
            Require(MathF.Abs(sample.GripScale - expected) < 1e-6f && sample.Surface == SurfaceType.Curb,
                "l'humidité du vibreur doit atteindre la gomme sans changer sa surface");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
