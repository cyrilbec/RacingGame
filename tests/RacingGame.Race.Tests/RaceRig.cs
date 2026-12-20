using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using RacingGame.Session;
using Xunit;

namespace RacingGame.Race.Tests;

/// <summary>Directeur de course seul, alimenté pose par pose, avec un client qui relève événements et classements.</summary>
internal sealed class RaceRig : IRaceMessageSink
{
    internal sealed record Snapshot(long Step, RacePhase Phase, long ChequeredStep, byte LightsOn, StandingsEntry[] Entries, byte Flags = 0);

    private const int Points = 200;

    public readonly List<(RaceEventKind Kind, long Step, int Subject, int Value)> Events = [];
    public readonly List<Snapshot> Standings = [];
    public readonly RaceDirector Director;
    public readonly InMemoryRaceLink Link = new(new RaceLinkOptions());
    public readonly double Length;
    public readonly double Origin;
    public bool Record = true;
    private readonly IRaceConnection _client;
    private readonly RoadAlignment _road;
    private int _standingsSeen;

    public RaceRig(int laps, int hz, float startStation = 100f)
    {
        List<RoadFrame> frames = [];
        const float radius = 160f;
        float station = 0f;
        Vector3 previous = default;
        for (int i = 0; i < Points; i++)
        {
            float angle = MathF.Tau * i / Points;
            Vector3 center = new(radius * MathF.Cos(angle), radius * MathF.Sin(angle), 0f);
            if (i > 0) station += Vector3.Distance(previous, center);
            previous = center;
            frames.Add(new RoadFrame(station, center, new Vector2(-MathF.Sin(angle), MathF.Cos(angle)), 0f, 1f / radius));
        }
        _road = new RoadAlignment(frames, []);
        Assert.True(_road.IsLoop);
        ConstructorInfo ctor = typeof(StageCourse).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic)[0];
        StageCourse course = (StageCourse)ctor.Invoke([_road, 0f, startStation, _road.Length, Array.Empty<float>(), 6f, 3f]);
        Length = _road.Length;
        Origin = startStation;
        Director = new RaceDirector(new RaceFormat(laps), course, new SimulationRate(hz));
        _client = Link.Client(ParticipantId.Local);
    }

    /// <summary>Position sur le circuit à la progression <paramref name="progress"/> mètres après la ligne de départ.</summary>
    public Vector2 At(double progress)
    {
        double s = (Origin + progress) % Length;
        if (s < 0) s += Length;
        return _road.At((float)s).XY;
    }

    /// <summary>Un pas : les poses (participant, progression), puis le directeur, puis la livraison au client.</summary>
    public void Step(long step, params (int Car, double Progress)[] poses)
    {
        foreach ((int car, double progress) in poses) Director.Observe(car, At(progress));
        Director.OnStep(Link.Server, step);
        _client.Drain(step + 1, this);
    }

    /// <summary>Comme <see cref="Step"/>, avec la vitesse (m/s) et la part hors piste de chaque voiture.</summary>
    public void StepFull(long step, params (int Car, double Progress, float Speed, float Off)[] poses)
    {
        foreach ((int car, double progress, float speed, float off) in poses) Director.Observe(car, At(progress), speed, off);
        Director.OnStep(Link.Server, step);
        _client.Drain(step + 1, this);
    }

    /// <summary>Comme <see cref="Step"/>, sans allocation : la voiture i est à <paramref name="positions"/>[i].</summary>
    public void StepRaw(long step, Vector2[] positions)
    {
        for (int i = 0; i < positions.Length; i++) Director.Observe(i, positions[i]);
        Director.OnStep(Link.Server, step);
        _client.Drain(step + 1, this);
    }

    public void OnCarDescription(in CarDescriptionMessage m) { }
    public void OnCarState(in CarStateMessage m) { }
    public void OnContact(in ContactMessage m) { }
    public void OnTrackEffects(in TrackEffectsMessage m) { }
    public void OnRaceEvent(in RaceEventMessage m)
    {
        if (Record) Events.Add((m.Kind, m.Header.EmitStep, m.Subject.Value, m.Value));
    }

    public void OnStandings(in StandingsMessage m)
    {
        _standingsSeen++;
        StandingsPool pool = Director.Standings!;
        if (Record)
        {
            StandingsTable table = pool[m.Slot];
            StandingsEntry[] entries = new StandingsEntry[table.Count];
            for (int i = 0; i < entries.Length; i++) entries[i] = table.Entries[i];
            Standings.Add(new Snapshot(table.Step, table.Phase, table.ChequeredStep, table.LightsOn, entries, table.LocalFlags));
        }
        pool.Return(m.Slot);
    }

    public int StandingsSeen => _standingsSeen;
}
