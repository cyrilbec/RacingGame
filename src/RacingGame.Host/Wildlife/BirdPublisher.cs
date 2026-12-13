using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Wildlife;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Host.Wildlife;

/// <summary>
/// Écrit <see cref="HostBuffers.BirdWriteArea"/> et <see cref="FrameView.BirdCount"/> (plan 64, <c>contrat-frontiere.md</c>, « Publication »).
/// Chaque échantillon de trafic n'est consommé qu'une fois le temps simulé présenté atteint : les envols tombent aux mêmes ticks quelle que
/// soit la cadence d'image. Choisit le <c>Lod</c> ; tampons préalloués, aucune allocation par image.
/// </summary>
internal sealed class BirdPublisher : IHostFeature, IResettableFeature
{
    public string Name => "birds";

    /// <summary>Distances de l'hôte (m) : <c>Lod</c> 0 en deçà de <see cref="Lod0Meters"/>, 1 jusqu'à <see cref="Lod1Meters"/> (rapaces : <see cref="SoarMeters"/>).</summary>
    public const float Lod0Meters = 40f, Lod1Meters = 250f, SoarMeters = 1500f;

    private readonly BirdWorld _world;
    internal BirdWorld World => _world;
    private readonly WildlifeTrafficQueue _queue;
    private readonly HostBuffers _buffers;
    private readonly Func<WeatherSources> _sources;
    private readonly Func<Vector3?>? _viewer;
    private readonly bool[] _soarSpecies;
    private readonly BirdPose[] _poses = new BirdPose[HostBufferLimits.BirdCapacity];
    private WildlifeTrafficSample _held;
    private bool _hasHeld;
    private WindModel? _wind;
    private WeatherTimeline? _windTimeline;
    private WindSettings _windSettings;

    /// <param name="viewer">Position ISO de la caméra réellement affichée par le moteur (pose d'écouteur), ou null tant qu'il n'en a pas fourni ;
    /// sans fournisseur ou sans pose, la caméra de jeu de la vue. Sert aux portées et aux niveaux de détail.</param>
    public BirdPublisher(BirdWorld world, BirdWorldDefinition definition, WildlifeTrafficQueue queue, HostBuffers buffers, Func<WeatherSources> sources,
        Func<Vector3?>? viewer = null)
    {
        _viewer = viewer;
        _world = world;
        _queue = queue;
        _buffers = buffers;
        _sources = sources;
        _soarSpecies = [.. definition.Species.Select(s => s.Kind == BirdKind.Soar)];
    }

    public void Reset()
    {
        _hasHeld = false;
        _world.Reset(RainPercent(_sources().Timeline, 0d));
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        PublishedStep latest = context.Latest;
        double time = context.Previous.Attempt == latest.Attempt
            ? context.Previous.SimulationTimeSeconds + (latest.SimulationTimeSeconds - context.Previous.SimulationTimeSeconds) * context.Blend
            : latest.SimulationTimeSeconds;
        WeatherSources sources = _sources();
        while (true)
        {
            if (!_hasHeld)
            {
                if (!_queue.TryDequeue(out _held)) break;
                _hasHeld = true;
            }
            if (_held.Attempt < latest.Attempt) { _hasHeld = false; continue; }
            if (_held.Attempt > latest.Attempt || _held.TimeSeconds > time) break;
            _world.Step(in _held, RainPercent(sources.Timeline, _held.TimeSeconds), Wind(in sources, _held.TimeSeconds));
            _hasHeld = false;
        }

        EngineCoordinates coordinates = context.Coordinates;
        Vector3 viewer = _viewer?.Invoke() ?? coordinates.ToIsoPosition(view.Camera.Pose.Position);
        int count = _world.Evaluate(time, viewer, _poses);
        Span<BirdInstanceView> area = _buffers.BirdWriteArea;
        int written = 0;
        for (int i = 0; i < count && written < area.Length; i++)
        {
            ref readonly BirdPose pose = ref _poses[i];
            bool soar = pose.Species < _soarSpecies.Length && _soarSpecies[pose.Species];
            float distance = Vector3.Distance(viewer, pose.PositionMeters);
            if (distance > (soar ? SoarMeters : Lod1Meters)) continue;
            // Repère physique (X avant, Y gauche, Z haut) : lacet, puis tangage (positif vers le haut), puis roulis.
            Quaternion iso = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, pose.YawRad)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -pose.PitchRad)
                * Quaternion.CreateFromAxisAngle(Vector3.UnitX, pose.RollRad);
            area[written++] = new BirdInstanceView
            {
                Position = coordinates.Position(pose.PositionMeters),
                Orientation = coordinates.Rotation(iso),
                Scale = pose.Scale,
                FlapPhase01 = pose.FlapPhase01,
                FlapAmplitude01 = pose.FlapAmplitude01,
                Head01 = pose.Head01,
                Species = pose.Species,
                Mesh = pose.Mesh,
                Lod = distance < Lod0Meters ? (byte)0 : (byte)1,
            };
        }
        _buffers.CommitBirds(written);
        view.BirdCount = (uint)written;
    }

    private static float RainPercent(WeatherTimeline? timeline, double t) => timeline?.Evaluate(t).Intensity ?? 0f;

    /// <summary>Vent ISO (m/s) au temps de l'échantillon : même modèle que <see cref="WeatherPublisher"/>.</summary>
    private Vector3 Wind(in WeatherSources sources, double t)
    {
        if (sources.Timeline is not { } timeline || sources.Wind is not { } settings || settings.Mode == WindMode.Calm)
        {
            _wind = null;
            return Vector3.Zero;
        }
        if (_wind is null || !ReferenceEquals(_windTimeline, timeline) || _windSettings != settings)
        {
            _wind = new WindModel(timeline, settings);
            _windTimeline = timeline;
            _windSettings = settings;
        }
        return _wind.Evaluate(t).VelocityMps;
    }
}
