using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Reads a stage package independently of the host filesystem and renderer.</summary>
public sealed class StagePackage
{
    public int SchemaVersion { get; init; }
    public required string DisplayName { get; init; }
    public required string Route { get; init; }
    public required string Terrain { get; init; }
    public required string Visual { get; init; }
    public string? Scenery { get; init; }
    public string? Obstacles { get; init; }
    public required TimingDefinition Timing { get; init; }
    public bool PreferEarlierTerrainTriangles { get; init; }
    public bool TirePatchFollowsSlope { get; init; }
    /// <summary>Pit-lane speed limit of this stage in km/h; replaces the vehicle's value when set.</summary>
    public float? PitLimitKph { get; init; }
    public RubberDefinition? Rubber { get; init; }
    public WaterDefinition? Water { get; init; }
    public SurfaceBlend[] SurfaceBlends { get; set; } = [];

    public static bool IsId(string name) => name.Length > 0 &&
        name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-');

    public static StagePackage Read(Func<string, Stream> open)
    {
        StagePackage package = ReadJson(open, "stage.json", SessionJsonContext.Stage.StagePackage);
        if (package.SchemaVersion != 1)
            throw new InvalidDataException($"Unsupported stage schema version {package.SchemaVersion}. Expected 1.");
        if (string.IsNullOrWhiteSpace(package.DisplayName) || package.Timing is null ||
            package.SurfaceBlends is null)
            throw new InvalidDataException("stage.json requires a displayName, timing and non-null surfaceBlends.");

        ValidateDataPath(package.Route, ".json");
        ValidateDataPath(package.Terrain, ".bin");
        if (package.Rubber is { Map: { } map }) ValidateDataPath(map, ".bin");
        if (package.Rubber is { } rubber && !Positive(rubber.HalfWidthMeters)) throw new InvalidDataException("stage.json: largeur de gomme invalide.");
        if (package.Water is { Map: { } waterMap }) ValidateDataPath(waterMap, ".bin");
        if (package.Water is { } water && !Positive(water.HalfWidthMeters)) throw new InvalidDataException("stage.json: largeur de la carte de drainage invalide.");
        if (package.Scenery is { } scenery) ValidateDataPath(scenery, ".json");
        if (package.Obstacles is { } obstacles) ValidateDataPath(obstacles, ".json");
        if (package.Visual?.StartsWith("shared:", StringComparison.Ordinal) == true)
            ValidateRelativePath(package.Visual["shared:".Length..]);
        else
            ValidateRelativePath(package.Visual);
        if (Path.GetExtension(package.Visual) is not (".glb" or ".tscn" or ".scn"))
            throw new InvalidDataException("visual must refer to a .glb, .tscn or .scn scene.");
        return package;
    }

    /// <param name="tracksidePhysics">Faux : le chargement ignore <c>trackside_physics.json</c> (obstacles d'origine, aucun mobile ni barrière).</param>
    /// <param name="tireBarriers">Faux : les objets de famille <c>tireBarrier</c> du manifeste sont ignorés (pneus rigides d'origine).</param>
    public StageSetup Load(Func<string, Stream> open, bool tracksidePhysics = true, bool tireBarriers = true)
    {
        RouteDefinition route = ReadJson(open, Route, SessionJsonContext.Stage.RouteDefinition);
        if (route.Frames is null || route.Bends is null)
            throw new InvalidDataException($"{Route}: route frames and bends must be arrays.");
        RoadAlignment road = new(route.Frames, route.Bends);
        StageCourse course = Timing.Build(road);
        StageProp[] props = Scenery is { } scenery ? ReadJson(open, scenery, SessionJsonContext.Stage.StagePropArray) : [];
        StageSolid[] obstacles = Obstacles is { } file ? ReadJson(open, file, SessionJsonContext.Stage.StageSolidArray) : [];

        foreach (StageProp prop in props)
        {
            if (prop.Solids is null) throw new InvalidDataException($"{Scenery}: missing prop solids.");
            foreach (StageSolid solid in prop.Solids) ValidateSolid(solid, Scenery!);
        }
        foreach (StageSolid solid in obstacles) ValidateSolid(solid, Obstacles!);
        foreach (SurfaceBlend blend in SurfaceBlends)
            if (!Positive(blend.OffsetMeters) || !Positive(blend.HalfWidthMeters) || blend.Inside == blend.Outside)
                throw new InvalidDataException("stage.json: invalid surface blend.");

        KerbTeethField? kerbTeeth = null;
        KerbTeethDefinition? kerbDefinition = null;
        try { kerbDefinition = ReadJson(open, "kerbs.json", SessionJsonContext.Stage.KerbTeethDefinition); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or KeyNotFoundException) { }
        if (kerbDefinition is not null)
        {
            if (kerbDefinition.SchemaVersion != 1 || kerbDefinition.Strips is null)
                throw new InvalidDataException("kerbs.json: version de schéma 1 et bandes requises.");
            try { kerbTeeth = new KerbTeethField(kerbDefinition.Strips); }
            catch (InvalidDataException ex) { throw new InvalidDataException($"kerbs.json: {ex.Message}", ex); }
        }

        SlabJointField? slabJoints = null;
        SlabsDefinition? slabsDefinition = null;
        try { slabsDefinition = ReadJson(open, "slabs.json", SessionJsonContext.Stage.SlabsDefinition); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or KeyNotFoundException) { }
        if (slabsDefinition is not null)
        {
            if (slabsDefinition.SchemaVersion != 1 || slabsDefinition.Joints is null)
                throw new InvalidDataException("slabs.json: version de schéma 1 et joints requis.");
            try { slabJoints = new SlabJointField(slabsDefinition); }
            catch (InvalidDataException ex) { throw new InvalidDataException($"slabs.json: {ex.Message}", ex); }
        }

        RoadProfileField? roadProfile = null;
        RoadProfileDefinition? roadProfileDefinition = null;
        try { roadProfileDefinition = ReadJson(open, "road_profile.json", SessionJsonContext.Stage.RoadProfileDefinition); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or KeyNotFoundException) { }
        if (roadProfileDefinition is not null)
        {
            if (roadProfileDefinition.SchemaVersion != 1 || roadProfileDefinition.Sections is null)
                throw new InvalidDataException("road_profile.json: version de schéma 1 et tronçons requis.");
            try { roadProfile = new RoadProfileField(roadProfileDefinition, road.IsLoop ? road.Length : 0f); }
            catch (InvalidDataException ex) { throw new InvalidDataException($"road_profile.json: {ex.Message}", ex); }
        }

        TireBarrierManifest.Result trackside = tracksidePhysics ? TireBarrierManifest.Load(open, obstacles, tireBarriers) : new(obstacles, [], [], []);
        foreach (string diagnostic in trackside.Diagnostics) Console.Error.WriteLine(diagnostic);
        using Stream stream = open(Terrain);
        ImportedTrack track;
        try
        {
            track = ImportedTrack.Read(stream, road, props, trackside.Obstacles, SurfaceBlends, PreferEarlierTerrainTriangles, TirePatchFollowsSlope, kerbTeeth, slabJoints, roadProfile);
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException)
        {
            throw new InvalidDataException($"{Terrain}: {ex.Message}", ex);
        }
        float[] stations = [course.SpawnStation, course.StartStation, .. course.CheckpointStations, course.FinishStation];
        foreach (float station in stations)
        {
            Vector3 point = road.At(station).Center;
            if (!track.TryQuery(in point, out TrackSurfaceSample surface) ||
                MathF.Abs(surface.HeightMeters - point.Z) > course.GateHalfHeight)
                throw new InvalidDataException($"{Terrain}: no contact surface near the route at station {station}.");
        }
        RubberGrid? baseline = null;
        if (Rubber is { } rubber)
        {
            if (rubber.Map is { } map)
            {
                try { using Stream rubberStream = open(map); baseline = RubberGrid.Read(rubberStream); }
                catch (FileNotFoundException) { }
            }
            baseline ??= new RubberGrid(road.Length, rubber.HalfWidthMeters);
            if (MathF.Abs(baseline.LengthMeters - road.Length) > .01f || MathF.Abs(baseline.HalfWidthMeters - rubber.HalfWidthMeters) > .001f)
                throw new InvalidDataException("stage.json: dimensions de la carte de gomme incompatibles avec la route.");
        }
        TrackDrainageMap? drainage = null;
        if (Water is { } water)
        {
            if (water.Map is { } map)
            {
                try { using Stream waterStream = open(map); drainage = TrackDrainageMap.Read(waterStream); }
                catch (FileNotFoundException) { }
            }
            drainage ??= TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(road.Length, water.HalfWidthMeters));
            if (MathF.Abs(drainage.Layout.LengthMeters - road.Length) > .01f || MathF.Abs(drainage.Layout.HalfWidthMeters - water.HalfWidthMeters) > .001f)
                throw new InvalidDataException("stage.json: dimensions de la carte de drainage incompatibles avec la route.");
        }
        return new StageSetup(course, track, PitLimitKph, baseline, Rubber?.ToSettings(), drainage)
        { TireBarriers = trackside.Barriers, MobileObjects = trackside.Mobiles, TracksideDiagnostics = trackside.Diagnostics };
    }

    public static void ValidateRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.IndexOfAny(['\\', ':', '?', '#', '*', '"', '<', '>', '|']) >= 0 ||
            path.Any(char.IsControl) || path.Split('/').Any(part =>
                part is "." or ".." || string.IsNullOrWhiteSpace(part) || part.EndsWith('.') || part != part.Trim()))
            throw new InvalidDataException($"Invalid relative stage resource path '{path}'.");
    }

    private static void ValidateDataPath(string path, string extension)
    {
        ValidateRelativePath(path);
        if (Path.GetExtension(path) != extension)
            throw new InvalidDataException($"Stage file '{path}' must have extension '{extension}'.");
    }

    private static T ReadJson<T>(Func<string, Stream> open, string path, JsonTypeInfo<T> typeInfo) where T : class
    {
        using Stream stream = open(path);
        try
        {
            return JsonSerializer.Deserialize(stream, typeInfo)
                ?? throw new InvalidDataException($"{path}: empty JSON.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{path}: {ex.Message}", ex);
        }
    }

    private static bool Positive(float value) => float.IsFinite(value) && value > 0;

    private static void ValidateSolid(StageSolid solid, string file)
    {
        if (!Finite(solid.Center) || !Positive(solid.HalfSize.X) || !Positive(solid.HalfSize.Y) ||
            !Positive(solid.HalfSize.Z) ||
            !Unit(solid.Right) || !Unit(solid.Up) || !Unit(solid.Front) ||
            MathF.Abs(Vector3.Dot(solid.Right, solid.Up)) > .001f ||
            MathF.Abs(Vector3.Dot(solid.Right, solid.Front)) > .001f ||
            MathF.Abs(Vector3.Dot(solid.Front, solid.Up)) > .001f)
            throw new InvalidDataException($"{file}: invalid oriented collision box.");
    }

    private static bool Finite(Vector3 vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z);

    private static bool Unit(Vector3 vector) => MathF.Abs(vector.LengthSquared() - 1) < .001f;

    public sealed class RubberDefinition
    {
        public string? Map { get; init; }
        public float HalfWidthMeters { get; init; }
        public RubberSurfaceCoefficients? Asphalt { get; init; }
        public RubberSurfaceCoefficients? Curb { get; init; }
        public float DepositPerJoule { get; init; }
        public float MarblesPerJoule { get; init; }
        public RubberSettings ToSettings()
        {
            RubberSettings defaults = new();
            return defaults with { Asphalt = Asphalt ?? defaults.Asphalt, Curb = Curb ?? defaults.Curb,
                DepositPerJoule = DepositPerJoule, MarblesPerJoule = MarblesPerJoule };
        }
    }
    public sealed class WaterDefinition
    {
        public string? Map { get; init; }
        public float HalfWidthMeters { get; init; }
    }

    internal sealed class RouteDefinition
    {
        public required RoadFrame[] Frames { get; init; }
        public RoadBend[] Bends { get; set; } = [];
    }

    public sealed class TimingDefinition
    {
        public required float SpawnStationMeters { get; init; }
        public required float StartStationMeters { get; init; }
        public required float FinishStationMeters { get; init; }
        public required float[] CheckpointsMeters { get; init; }
        public required float GateHalfWidthMeters { get; init; }
        public required float GateHalfHeightMeters { get; init; }

        internal StageCourse Build(RoadAlignment road)
        {
            if (!float.IsFinite(SpawnStationMeters) || SpawnStationMeters < 0 ||
                !float.IsFinite(FinishStationMeters) || FinishStationMeters > road.Length ||
                !Positive(GateHalfWidthMeters) || !Positive(GateHalfHeightMeters) || CheckpointsMeters is null)
                throw new InvalidDataException("stage.json: invalid timing limits.");
            float previous = SpawnStationMeters;
            float[] stations = [StartStationMeters, .. CheckpointsMeters, FinishStationMeters];
            foreach (float station in stations)
            {
                if (!float.IsFinite(station) || station <= previous)
                    throw new InvalidDataException("stage.json: spawn, start, checkpoints and finish must be in order.");
                previous = station;
            }
            return new StageCourse(road, SpawnStationMeters, StartStationMeters, FinishStationMeters,
                (float[])CheckpointsMeters.Clone(), GateHalfWidthMeters, GateHalfHeightMeters);
        }
    }
}
