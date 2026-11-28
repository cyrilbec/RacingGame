using System.Text.Json;
using System.Text.Json.Serialization;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Surfaces;

/// <summary>Catalogue global des propriétés des sols. Les valeurs initiales sont des estimations.</summary>
public sealed class SurfaceCatalog
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private readonly OffTrackSurfaceSpec[] _surfaces;
    private readonly CurbSurfaceSpec _curb;
    private readonly TireContaminationSpec _contamination;

    // Estimations initiales : sable et limon sableux d'après Wong, Theory of Ground Vehicles ;
    // gravier, herbe, texture et constantes temporelles estimés, à calibrer au prompt 06.
    private static SurfaceCatalog Fallback() => new(
        new(.50f, .60f, 4f, .12f, 9f, .50f, .03f, .7f, 5000f, 1500000f, 15f, .1f, .2f, .3f, 1500f, .35f, .82f, .05f, .5f),
        new(.60f, .90f, 4f, .25f, 18f, .95f, .25f, 1f, 0f, 600000f, 25f, .1f, .2f, 70f, 1700f, .60f, .78f, .08f, .4f, .15f),
        new(.53f, .95f, 4f, .30f, 20f, 1.05f, .30f, 1.1f, 1000f, 1528000f, 100f, .1f, .2f, 30f, 1600f, .55f, .5f, .05f, .4f, .4f),
        new(.70f, .75f, 4f, .15f, 12f, .55f, .04f, .8f, 5000f, 1515000f, 20f, .1f, .2f, .6f, 1600f, .45f, .78f, .06f, .5f),
        new(.90f, .70f, .85f), new(0.000001f, .05f, .25f, 300f, 1f));

    private SurfaceCatalog(OffTrackSurfaceSpec grass, OffTrackSurfaceSpec gravel, OffTrackSurfaceSpec sand,
        OffTrackSurfaceSpec dirt, CurbSurfaceSpec curb, TireContaminationSpec contamination)
    {
        _surfaces = [default, default, grass, gravel, sand, dirt, default];
        _curb = curb;
        _contamination = contamination;
    }

    public static SurfaceCatalog Default { get; } = LoadDefault();
    public ref readonly OffTrackSurfaceSpec Get(SurfaceType type) => ref _surfaces[(int)type];
    public ref readonly CurbSurfaceSpec Curb => ref _curb;
    public ref readonly TireContaminationSpec Contamination => ref _contamination;

    private static SurfaceCatalog LoadDefault()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "surfaces", "surfaces.json");
        if (!File.Exists(path)) path = Path.Combine("src", "RacingGame.Client", "surfaces", "surfaces.json");
        return File.Exists(path) ? Load(path) : Fallback();
    }

    public static SurfaceCatalog Load(string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            Data data = JsonSerializer.Deserialize<Data>(stream, Options) ?? throw new InvalidDataException("Catalogue de surfaces vide.");
            if (!Valid(data.Grass) || !Valid(data.Gravel) || !Valid(data.Sand) || !Valid(data.Dirt) ||
                !Between(data.Curb.DryGripFactor, 0, 1.5f) || !Between(data.Curb.WetGripFactor, 0, 1.5f) ||
                !Between(data.Curb.SlidingFrictionFraction, 0, 1) ||
                !Between(data.Contamination.PickupPerJoule, 0, 1) || !Between(data.Contamination.PickupPerMeter, 0, 1) ||
                !Between(data.Contamination.MaxGripLoss, 0, 1) || !Between(data.Contamination.CleanDistanceMeters, .001f, 100000) ||
                !Between(data.Contamination.SlideCleaningGain, 0, 100))
                throw new InvalidDataException("Valeur hors bornes dans le catalogue de surfaces.");
            return new(data.Grass, data.Gravel, data.Sand, data.Dirt, data.Curb, data.Contamination);
        }
        catch (JsonException ex) { throw new InvalidDataException("Catalogue de surfaces invalide.", ex); }
    }

    private static bool Between(float x, float min, float max) => float.IsFinite(x) && x >= min && x <= max;
    private static bool Valid(OffTrackSurfaceSpec s) =>
        Between(s.PeakFriction, .001f, 3) && Between(s.SlidingFrictionFraction, .001f, 1) &&
        Between(s.SlidingVelocityScaleMps, .001f, 100) && Between(s.PeakSlipRatio, .001f, 2) &&
        Between(s.PeakSlipAngleDegrees, .001f, 90) && Between(s.WetFrictionFactor, 0, 1.5f) &&
        Between(s.LayerDepthMeters, 0, 2) && Between(s.SinkageExponent, .01f, 3) &&
        Between(s.CohesiveModulus, 0, 100000000) && Between(s.FrictionalModulus, 0, 100000000) &&
        Between(s.SpeedReliefMps, .001f, 100) && Between(s.SlipSinkageGain, 0, 10) &&
        Between(s.SinkTimeConstantSeconds, .001f, 100) && Between(s.BulldozingCoefficient, 0, 300) &&
        Between(s.SoilDensityKgM3, 1, 5000) && Between(s.ChassisFriction, 0, 3) &&
        Between(s.Roughness, 0, 1) && Between(s.RoughnessLoadAmplitude, 0, .25f) &&
        Between(s.RoughnessWavelengthMeters, .001f, 100) && Between(s.SoilInertiaCoefficient, 0, 5);

    private sealed class Data
    {
        public required OffTrackSurfaceSpec Grass { get; init; }
        public required OffTrackSurfaceSpec Gravel { get; init; }
        public required OffTrackSurfaceSpec Sand { get; init; }
        public required OffTrackSurfaceSpec Dirt { get; init; }
        public required CurbSurfaceSpec Curb { get; init; }
        public required TireContaminationSpec Contamination { get; init; }
    }
}
